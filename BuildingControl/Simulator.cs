using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using BuildingControl.Components.Controls;
using BuildingControl.Components.Messaging;
using BuildingControl.Components.Sensors;
using BuildingControl.Components.Simulation;
using MQTTnet;
using MQTTnet.Protocol;

namespace BuildingControl
{
    // Симулятор технологічного об'єкта «Система керування будівлею»:
    // генерує показання датчиків, керує механізмами і виконує команди з вебзастосунку
    public sealed class Simulator
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        private static readonly CultureInfo Uk = CultureInfo.GetCultureInfo("uk-UA");

        private readonly BuildingModel _model = new();
        private readonly TemperatureSensor _temperature = new();
        private readonly HumiditySensor _humidity = new();
        private readonly Co2Sensor _co2 = new();
        private readonly MotionSensor _motion = new();
        private readonly List<HysteresisController> _controllers;
        private readonly Dictionary<HysteresisController, Func<double>> _inputs;
        private readonly HysteresisController _ventilation;
        private readonly HysteresisDemand _co2Demand = new(HysteresisDemand.Co2OnLevel, HysteresisDemand.Co2OffLevel);
        private readonly object _sync = new();
        private readonly IMqttClient _client;
        private readonly MqttClientOptions _options;
        private readonly MqttClientFactory _factory = new();

        public Simulator(string host, int port)
        {
            var heating = new HysteresisController("heating", new Device("Опалення"), "Температура", "°C",
                onLevel: 19, offLevel: 22, onWhenAbove: false, minSetpoint: 10, maxSetpoint: 30);
            var ventilation = new HysteresisController("ventilation", new Device("Вентиляція"), "Вологість", "%",
                onLevel: 62, offLevel: 50, onWhenAbove: true, minSetpoint: 20, maxSetpoint: 90);
            var lighting = new HysteresisController("lighting", new Device("Освітлення"), "Рух", "",
                onLevel: 1, offLevel: 0, onWhenAbove: true, supportsSetpoints: false)
            {
                OnReason = "Виявлено рух",
                OffReason = "Руху немає"
            };
            _ventilation = ventilation;
            _controllers = new List<HysteresisController> { heating, ventilation, lighting };
            _inputs = new Dictionary<HysteresisController, Func<double>>
            {
                [heating] = () => _temperature.ReadValue(),
                [ventilation] = () => _humidity.ReadValue(),
                [lighting] = () => _motion.ReadValue() ? 1 : 0
            };

            _client = _factory.CreateMqttClient();
            _client.ApplicationMessageReceivedAsync += OnCommandAsync;
            _options = new MqttClientOptionsBuilder()
                .WithTcpServer(host, port)
                .WithClientId("building-simulator")
                .Build();
        }

        public async Task RunAsync(CancellationToken token)
        {
            await ConnectAsync(token);
            await PublishStatusAsync();

            for (int i = 1; !token.IsCancellationRequested; i++)
            {
                try
                {
                    if (!_client.IsConnected)
                    {
                        await ConnectAsync(token);
                    }

                    List<(HysteresisController, string)> changes = new();
                    lock (_sync)
                    {
                        HysteresisController heating = _controllers[0];
                        HysteresisController ventilation = _controllers[1];
                        _model.Step(heating.Actuator.IsOn, ventilation.Actuator.IsOn);
                        _temperature.Value = _model.Temperature;
                        _humidity.Value = _model.Humidity;
                        _co2.Value = _model.Co2;
                        _motion.Value = _model.Motion;
                        _co2Demand.Update(_co2.ReadValue());

                        foreach (HysteresisController c in _controllers)
                        {
                            string? reason = Evaluate(c);
                            if (reason != null || c.PublishedState == null)
                            {
                                changes.Add((c, reason ?? "початковий стан"));
                            }
                        }
                    }

                    DateTimeOffset now = DateTimeOffset.UtcNow;
                    await PublishTelemetryAsync("temperature", _temperature.ReadValue(), "°C", now);
                    await PublishTelemetryAsync("humidity", _humidity.ReadValue(), "%", now);
                    await PublishTelemetryAsync("co2", _co2.ReadValue(), "ppm", now);
                    await PublishTelemetryAsync("motion", _motion.ReadValue(), "bool", now);

                    Console.WriteLine(string.Format(Uk,
                        "[{0:HH:mm:ss}] #{1} {2}: T={3:0.0} °C, RH={4:0} %, CO2={5:0} ppm, рух {6} | {7}",
                        DateTime.Now, i, _model.Scenario, _temperature.Value, _humidity.Value, _co2.Value,
                        _motion.Value ? "є" : "немає", DescribeActuators()));

                    foreach ((HysteresisController c, string reason) in changes)
                    {
                        await PublishStateAsync(c, reason);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Console.WriteLine("Помилка обміну з брокером: " + ex.Message);
                }

                await Task.Delay(TimeSpan.FromSeconds(2), token);
            }
        }

        // Вентиляція працює за вологістю, а також за концентрацією CO₂
        private string? Evaluate(HysteresisController c)
        {
            if (c != _ventilation)
            {
                return c.Evaluate(_inputs[c]());
            }
            return c.Evaluate(_inputs[c](), _co2Demand.IsActive, string.Format(CultureInfo.InvariantCulture,
                "CO₂ = {0:0} ppm, вентиляція за якістю повітря (до {1} ppm)", _co2.ReadValue(), _co2Demand.OffLevel));
        }

        private string DescribeActuators()
        {
            return string.Join(", ", _controllers.Select(c =>
                c.Actuator.Name + (c.Actuator.IsOn ? " УВІМК" : " вимк") + (c.Mode == ControlMode.Manual ? " (ручн.)" : "")));
        }

        private async Task ConnectAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await _client.ConnectAsync(_options, token);
                    await _client.SubscribeAsync(_factory.CreateSubscribeOptionsBuilder()
                        .WithTopicFilter(Topics.ActuatorCommandsFilter, MqttQualityOfServiceLevel.AtLeastOnce)
                        .WithTopicFilter(Topics.ScenarioCommand, MqttQualityOfServiceLevel.AtLeastOnce)
                        .Build(), token);
                    Console.WriteLine("Підключено до MQTT-брокера, очікування команд у {0}", Topics.ActuatorCommandsFilter);
                    return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Console.WriteLine("Брокер недоступний ({0}). Повтор через 5 с", ex.Message);
                    await Task.Delay(5000, token);
                }
            }
        }

        // Обробка команд від вебзастосунку
        private async Task OnCommandAsync(MqttApplicationMessageReceivedEventArgs e)
        {
            string topic = e.ApplicationMessage.Topic;
            string json = e.ApplicationMessage.ConvertPayloadToString();
            Guid commandId = Guid.Empty;
            try
            {
                if (topic == Topics.ScenarioCommand)
                {
                    ScenarioCommandMessage cmd = JsonSerializer.Deserialize<ScenarioCommandMessage>(json, JsonOptions)
                        ?? throw new JsonException("порожня команда");
                    commandId = cmd.CommandId;
                    if (!Enum.TryParse(cmd.Scenario, ignoreCase: true, out Scenario scenario)
                        || !Enum.IsDefined(scenario))
                    {
                        await AckAsync(commandId, false, "Невідомий сценарій: " + cmd.Scenario);
                        return;
                    }
                    lock (_sync)
                    {
                        _model.Scenario = scenario;
                    }
                    Console.WriteLine(">>> Сценарій {0} (команда від {1})", scenario, cmd.User);
                    await PublishStatusAsync();
                    await AckAsync(commandId, true, "Сценарій «" + ScenarioName(scenario) + "» увімкнено");
                    return;
                }

                string key = topic[(topic.LastIndexOf('/') + 1)..];
                HysteresisController? controller = _controllers.FirstOrDefault(c => c.Key == key);
                ActuatorCommandMessage command = JsonSerializer.Deserialize<ActuatorCommandMessage>(json, JsonOptions)
                    ?? throw new JsonException("порожня команда");
                commandId = command.CommandId;
                if (controller == null)
                {
                    await AckAsync(commandId, false, "Невідомий механізм: " + key);
                    return;
                }

                string? error = null;
                string? reason = null;
                bool publish = false;
                lock (_sync)
                {
                    switch (command.Command)
                    {
                        case "auto":
                            controller.SetMode(ControlMode.Auto);
                            // Регулятор одразу оцінює поточне значення
                            reason = Evaluate(controller) ?? "Режим: автоматичний";
                            publish = true;
                            break;
                        case "manual":
                            controller.SetMode(ControlMode.Manual);
                            reason = "Режим: ручний";
                            publish = true;
                            break;
                        case "on":
                        case "off":
                            reason = controller.SetManualState(command.Command == "on", out error);
                            publish = error == null;
                            reason ??= "Ручне керування: стан не змінився";
                            break;
                        case "setpoints":
                            if (command.OnLevel == null || command.OffLevel == null)
                            {
                                error = "Не задано уставки";
                            }
                            else
                            {
                                error = controller.SetSetpoints(command.OnLevel.Value, command.OffLevel.Value);
                                if (error == null)
                                {
                                    reason = Evaluate(controller)
                                        ?? string.Format(CultureInfo.InvariantCulture, "Уставки: увімкнення {0}, вимкнення {1}",
                                            controller.OnLevel, controller.OffLevel);
                                    publish = true;
                                }
                            }
                            break;
                        default:
                            error = "Невідома команда: " + command.Command;
                            break;
                    }
                }

                if (error != null)
                {
                    Console.WriteLine(">>> Відхилено команду {0} для {1}: {2}", command.Command, key, error);
                    await AckAsync(commandId, false, error);
                    return;
                }

                Console.WriteLine(">>> Команда {0} для {1} від {2} виконана", command.Command, key, command.User);
                if (publish)
                {
                    await PublishStateAsync(controller, reason + " (" + command.User + ")");
                }
                await AckAsync(commandId, true, "Виконано: " + Describe(command.Command));
            }
            catch (JsonException ex)
            {
                Console.WriteLine("Некоректна команда у {0}: {1}", topic, ex.Message);
                await AckAsync(commandId, false, "Некоректний формат команди");
            }
        }

        private static string ScenarioName(Scenario scenario) => scenario switch
        {
            Scenario.Normal => "нормальна робота",
            Scenario.Overheat => "перегрів",
            Scenario.Cold => "переохолодження",
            Scenario.HighHumidity => "висока вологість",
            Scenario.HighCo2 => "високий CO2",
            _ => scenario.ToString()
        };

        private static string Describe(string command) => command switch
        {
            "auto" => "автоматичний режим",
            "manual" => "ручний режим",
            "on" => "увімкнено",
            "off" => "вимкнено",
            "setpoints" => "уставки змінено",
            _ => command
        };

        private async Task PublishTelemetryAsync<T>(string sensor, T value, string unit, DateTimeOffset measuredAtUtc)
        {
            var payload = new TelemetryMessage<T> { Value = value, Unit = unit, MeasuredAtUtc = measuredAtUtc };
            await PublishAsync(Topics.Sensor(sensor), payload, retain: false);
        }

        private async Task PublishStateAsync(HysteresisController c, string reason)
        {
            DateTime now = DateTime.UtcNow;
            var payload = new ActuatorStateMessage
            {
                IsOn = c.Actuator.IsOn,
                Mode = c.Mode.ToString(),
                OnLevel = c.OnLevel,
                OffLevel = c.OffLevel,
                SupportsSetpoints = c.SupportsSetpoints,
                Reason = reason,
                ChangedAtUtc = new DateTimeOffset(now.Ticks - now.Ticks % TimeSpan.TicksPerSecond, TimeSpan.Zero)
            };
            // Retain: брокер зберігає останній стан, і вебзастосунок бачить його одразу після підключення
            await PublishAsync(Topics.ActuatorState(c.Key), payload, retain: true);
            c.PublishedState = c.Actuator.IsOn;
            Console.WriteLine("    {0}: {1} [{2}] — {3}", c.Actuator.Name, c.Actuator.IsOn ? "УВІМК" : "ВИМК", c.Mode, reason);
        }

        private Task PublishStatusAsync()
        {
            var status = new SimulatorStatusMessage { Scenario = _model.Scenario.ToString(), ChangedAtUtc = DateTimeOffset.UtcNow };
            return PublishAsync(Topics.SimulatorStatus, status, retain: true);
        }

        private Task AckAsync(Guid commandId, bool accepted, string message)
        {
            var ack = new CommandAckMessage
            {
                CommandId = commandId,
                Accepted = accepted,
                Message = message,
                ProcessedAtUtc = DateTimeOffset.UtcNow
            };
            return PublishAsync(Topics.CommandAck, ack, retain: false);
        }

        private async Task PublishAsync<T>(string topic, T payload, bool retain)
        {
            MqttApplicationMessage message = new MqttApplicationMessageBuilder()
                .WithTopic(topic)
                .WithPayload(JsonSerializer.Serialize(payload, JsonOptions))
                .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
                .WithRetainFlag(retain)
                .Build();
            await _client.PublishAsync(message);
        }
    }
}
