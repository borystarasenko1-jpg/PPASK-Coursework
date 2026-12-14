using System.Text.Json;
using BuildingControl.Components.Messaging;
using BuildingControl.Web.Data;
using BuildingControl.Web.Models;
using BuildingControl.Web.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MQTTnet;

namespace BuildingControl.Web.Services
{
    // Приймання телеметрії, станів механізмів, підтверджень команд і стану симулятора
    public sealed class MqttListener : BackgroundService
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        private readonly LiveValuesCache _cache;
        private readonly ActuatorStateCache _actuatorCache;
        private readonly SimulatorStatusCache _simulator;
        private readonly AlarmMonitor _alarms;
        private readonly HistoryRecorder _history;
        private readonly SchemeConfigService _scheme;
        private readonly IServiceScopeFactory _scopes;
        private readonly MqttSettings _settings;
        private readonly ILogger<MqttListener> _logger;

        public MqttListener(LiveValuesCache cache, ActuatorStateCache actuatorCache, SimulatorStatusCache simulator,
            AlarmMonitor alarms, HistoryRecorder history, SchemeConfigService scheme, IServiceScopeFactory scopes,
            IOptions<MqttSettings> settings, ILogger<MqttListener> logger)
        {
            _cache = cache;
            _actuatorCache = actuatorCache;
            _simulator = simulator;
            _alarms = alarms;
            _history = history;
            _scheme = scheme;
            _scopes = scopes;
            _settings = settings.Value;
            _logger = logger;
        }

        public bool IsConnected { get; private set; }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var factory = new MqttClientFactory();
            using IMqttClient client = factory.CreateMqttClient();
            client.ApplicationMessageReceivedAsync += OnMessageReceivedAsync;

            MqttClientOptions options = new MqttClientOptionsBuilder()
                .WithTcpServer(_settings.Host, _settings.Port)
                .WithClientId("building-web-listener-" + Environment.ProcessId)
                .Build();

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    if (!client.IsConnected)
                    {
                        await client.ConnectAsync(options, stoppingToken);
                        await client.SubscribeAsync(factory.CreateSubscribeOptionsBuilder()
                            .WithTopicFilter(_settings.TopicFilter)
                            .WithTopicFilter(_settings.ActuatorTopicFilter)
                            .WithTopicFilter(_settings.EventsTopicFilter)
                            .WithTopicFilter(_settings.SimulatorTopicFilter)
                            .Build(), stoppingToken);
                        _logger.LogInformation("Підключено до MQTT {Host}:{Port}", _settings.Host, _settings.Port);
                    }
                    IsConnected = client.IsConnected;
                    await Task.Delay(5000, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    IsConnected = false;
                    _logger.LogWarning("MQTT-брокер недоступний: {Message}. Повтор через 5 с", ex.Message);
                    await Task.Delay(5000, stoppingToken);
                }
            }
        }

        private async Task OnMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs e)
        {
            string topic = e.ApplicationMessage.Topic;
            string json = e.ApplicationMessage.ConvertPayloadToString();
            try
            {
                if (topic.Contains("/actuators/"))
                {
                    HandleActuatorState(topic, json);
                }
                else if (topic == Topics.CommandAck)
                {
                    await HandleAckAsync(json);
                }
                else if (topic == Topics.SimulatorStatus)
                {
                    SimulatorStatusMessage? s = JsonSerializer.Deserialize<SimulatorStatusMessage>(json, JsonOptions);
                    if (s != null)
                    {
                        _simulator.Update(s.Scenario, s.ChangedAtUtc);
                    }
                }
                else if (topic.Contains("/sensors/"))
                {
                    await HandleTelemetryAsync(topic, json);
                }
            }
            catch (JsonException ex)
            {
                _logger.LogWarning("Некоректне повідомлення у {Topic}: {Message}", topic, ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не вдалося обробити повідомлення у {Topic}", topic);
            }
        }

        private void HandleActuatorState(string topic, string json)
        {
            ActuatorStateMessage? a = JsonSerializer.Deserialize<ActuatorStateMessage>(json, JsonOptions);
            if (a == null)
            {
                return;
            }
            _actuatorCache.Update(new ActuatorState
            {
                Key = _scheme.FindActuator(topic)?.Key ?? string.Empty,
                Topic = topic,
                IsOn = a.IsOn,
                Mode = a.Mode,
                OnLevel = a.OnLevel,
                OffLevel = a.OffLevel,
                SupportsSetpoints = a.SupportsSetpoints,
                Reason = a.Reason,
                ChangedAtUtc = a.ChangedAtUtc
            });
        }

        private async Task HandleTelemetryAsync(string topic, string json)
        {
            TelemetryMessage<JsonElement>? p = JsonSerializer.Deserialize<TelemetryMessage<JsonElement>>(json, JsonOptions);
            if (p == null || p.Value.ValueKind is not (JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False))
            {
                _logger.LogWarning("Повідомлення без значення у {Topic}", topic);
                return;
            }
            var reading = new SensorReading
            {
                Topic = topic,
                Value = p.Value.Clone(),
                Unit = p.Unit,
                MeasuredAtUtc = p.MeasuredAtUtc
            };
            _cache.Update(reading);
            _history.Enqueue(reading, reading.NumericValue);
            // Серверна перевірка меж; збій сповіщення не зупиняє підписку
            await _alarms.CheckAsync(reading);
        }

        private async Task HandleAckAsync(string json)
        {
            CommandAckMessage? ack = JsonSerializer.Deserialize<CommandAckMessage>(json, JsonOptions);
            if (ack == null || ack.CommandId == Guid.Empty)
            {
                return;
            }
            using IServiceScope scope = _scopes.CreateScope();
            ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            CommandLog? log = await db.CommandLogs.FirstOrDefaultAsync(c => c.CommandId == ack.CommandId);
            if (log == null)
            {
                return;
            }
            log.Status = ack.Accepted ? "Done" : "Rejected";
            log.StatusMessage = ack.Message;
            log.AckAtUtc = ack.ProcessedAtUtc;
            await db.SaveChangesAsync();
        }
    }
}
