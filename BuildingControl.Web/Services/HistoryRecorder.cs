using System.Threading.Channels;
using BuildingControl.Web.Data;
using BuildingControl.Web.Models;

namespace BuildingControl.Web.Services
{
    // Фоновий запис усіх показань датчиків у базу даних (пакетами, асинхронно)
    public sealed class HistoryRecorder : BackgroundService
    {
        private readonly Channel<SensorSample> _queue = Channel.CreateBounded<SensorSample>(
            new BoundedChannelOptions(10_000) { FullMode = BoundedChannelFullMode.DropOldest });
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<HistoryRecorder> _logger;

        public HistoryRecorder(IServiceScopeFactory scopes, ILogger<HistoryRecorder> logger)
        {
            _scopes = scopes;
            _logger = logger;
        }

        public void Enqueue(SensorReading reading, double value)
        {
            _queue.Writer.TryWrite(new SensorSample
            {
                Topic = reading.Topic,
                Value = value,
                Unit = reading.Unit,
                MeasuredAtUtc = reading.MeasuredAtUtc,
                SavedBy = "auto"
            });
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var batch = new List<SensorSample>();
            while (await _queue.Reader.WaitToReadAsync(stoppingToken))
            {
                while (batch.Count < 200 && _queue.Reader.TryRead(out SensorSample? sample))
                {
                    batch.Add(sample);
                }
                try
                {
                    using IServiceScope scope = _scopes.CreateScope();
                    ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    db.SensorSamples.AddRange(batch);
                    await db.SaveChangesAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning("Не вдалося зберегти {Count} показань: {Message}", batch.Count, ex.Message);
                }
                batch.Clear();
                await Task.Delay(1000, stoppingToken);
            }
        }
    }
}
