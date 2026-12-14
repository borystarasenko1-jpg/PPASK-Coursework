using System.Text.Encodings.Web;
using System.Text.Json;
using BuildingControl.Web.Models;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Protocol;

namespace BuildingControl.Web.Services
{
    public interface ICommandPublisher
    {
        Task PublishAsync<T>(string topic, T payload, CancellationToken token = default);
    }

    // Окреме MQTT-підключення для надсилання команд у симулятор
    public sealed class MqttCommandPublisher : ICommandPublisher, IAsyncDisposable
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        private readonly MqttClientFactory _factory = new();
        private readonly IMqttClient _client;
        private readonly MqttSettings _settings;
        private readonly SemaphoreSlim _connectLock = new(1, 1);

        public MqttCommandPublisher(IOptions<MqttSettings> settings)
        {
            _settings = settings.Value;
            _client = _factory.CreateMqttClient();
        }

        public async Task PublishAsync<T>(string topic, T payload, CancellationToken token = default)
        {
            await EnsureConnectedAsync(token);
            MqttApplicationMessage message = new MqttApplicationMessageBuilder()
                .WithTopic(topic)
                .WithPayload(JsonSerializer.Serialize(payload, JsonOptions))
                .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
                .Build();
            MqttClientPublishResult result = await _client.PublishAsync(message, token);
            if (!result.IsSuccess)
            {
                throw new InvalidOperationException("Брокер не прийняв команду: " + result.ReasonCode);
            }
        }

        private async Task EnsureConnectedAsync(CancellationToken token)
        {
            if (_client.IsConnected)
            {
                return;
            }
            await _connectLock.WaitAsync(token);
            try
            {
                if (!_client.IsConnected)
                {
                    MqttClientOptions options = new MqttClientOptionsBuilder()
                        .WithTcpServer(_settings.Host, _settings.Port)
                        .WithClientId("building-web-commands-" + Environment.ProcessId)
                        .WithTimeout(TimeSpan.FromSeconds(5))
                        .Build();
                    await _client.ConnectAsync(options, token);
                }
            }
            finally
            {
                _connectLock.Release();
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_client.IsConnected)
            {
                await _client.DisconnectAsync();
            }
            _client.Dispose();
        }
    }
}
