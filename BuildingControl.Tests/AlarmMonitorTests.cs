using System.Text.Json;
using BuildingControl.Web.Models;
using BuildingControl.Web.Notifications;
using BuildingControl.Web.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace BuildingControl.Tests;

public class AlarmMonitorTests
{
    private sealed class FakeChannel : INotificationChannel
    {
        public List<string> Sent { get; } = new();
        public string Name => "fake";
        public bool IsConfigured => true;
        public bool IsExternal => true;

        public Task<bool> SendAsync(string message)
        {
            Sent.Add(message);
            return Task.FromResult(true);
        }
    }

    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static SensorReading Temp(double value) => new()
    {
        Topic = "building/1/sensors/temperature",
        Value = JsonSerializer.SerializeToElement(value),
        Unit = "°C",
        MeasuredAtUtc = DateTimeOffset.UtcNow
    };

    private static (AlarmMonitor monitor, FakeChannel channel, ManualTime time) Create()
    {
        var channel = new FakeChannel();
        var time = new ManualTime();
        var monitor = new AlarmMonitor(new SchemeConfigService(), new NotificationService(new[] { channel }), null, time);
        return (monitor, channel, time);
    }

    [Fact]
    public async Task SendsOnlyOnStateChange()
    {
        var (monitor, channel, time) = Create();
        await monitor.CheckAsync(Temp(22));      // норма — нічого
        await monitor.CheckAsync(Temp(28));      // аварія
        time.Now = time.Now.AddSeconds(2);
        await monitor.CheckAsync(Temp(29));      // аварія триває — повтору немає
        time.Now = time.Now.AddSeconds(2);
        await monitor.CheckAsync(Temp(24));      // повернення до норми

        Assert.Equal(2, channel.Sent.Count);
        Assert.Contains("АВАРІЯ", channel.Sent[0]);
        Assert.Contains("НОРМА", channel.Sent[1]);
    }

    [Fact]
    public async Task DetectsLowLimit()
    {
        var (monitor, channel, _) = Create();
        await monitor.CheckAsync(Temp(14));
        Assert.Single(channel.Sent);
        Assert.Contains("нижче за мінімум", channel.Sent[0]);
        Assert.Single(monitor.GetActiveAlarms());
    }

    [Fact]
    public async Task Cooldown_SuppressesRepeatedAlarmNearLimit()
    {
        var (monitor, channel, time) = Create();
        await monitor.CheckAsync(Temp(28));
        time.Now = time.Now.AddSeconds(5);
        await monitor.CheckAsync(Temp(26));      // норма
        time.Now = time.Now.AddSeconds(5);
        await monitor.CheckAsync(Temp(28));      // знову аварія через 10 с — без повідомлення
        Assert.Equal(2, channel.Sent.Count);
        Assert.NotEmpty(monitor.GetActiveAlarms());
    }

    [Fact]
    public async Task DelayedAlarm_IsSentAfterCooldown_IfStillActive()
    {
        var (monitor, channel, time) = Create();
        await monitor.CheckAsync(Temp(28));
        time.Now = time.Now.AddSeconds(5);
        await monitor.CheckAsync(Temp(26));      // норма
        time.Now = time.Now.AddSeconds(5);
        await monitor.CheckAsync(Temp(28));      // повторна аварія — повідомлення відкладено
        Assert.Equal(2, channel.Sent.Count);
        time.Now = time.Now.AddSeconds(60);
        await monitor.CheckAsync(Temp(28.5));    // пауза минула, аварія триває — надсилаємо один раз
        await monitor.CheckAsync(Temp(28.6));
        Assert.Equal(3, channel.Sent.Count);
        Assert.Contains("АВАРІЯ", channel.Sent[2]);
        await monitor.CheckAsync(Temp(24));
        Assert.Contains("НОРМА", channel.Sent[3]);
    }

    [Fact]
    public async Task LogChannel_IsNotCountedAsExternalDelivery()
    {
        var log = new LogChannel(NullLogger<LogChannel>.Instance);
        DeliveryResult onlyLog = await new NotificationService(new INotificationChannel[] { log }).SendAsync("тест");
        Assert.Equal(new DeliveryResult(1, 0), onlyLog);
        DeliveryResult both = await new NotificationService(new INotificationChannel[] { log, new FakeChannel() }).SendAsync("тест");
        Assert.Equal(new DeliveryResult(2, 1), both);
    }

    [Fact]
    public async Task UpdatedLimits_AreUsedImmediately()
    {
        var (monitor, channel, _) = Create();
        var scheme = new SchemeConfigService();
        Assert.Null(scheme.UpdateLimits("building/1/sensors/temperature", 16, 23, "tech", DateTimeOffset.UtcNow));
        var m2 = new AlarmMonitor(scheme, new NotificationService(new[] { channel }));
        await m2.CheckAsync(Temp(24));
        Assert.Single(channel.Sent);
    }

    [Fact]
    public void Scheme_RejectsInvalidLimits()
    {
        var scheme = new SchemeConfigService();
        Assert.NotNull(scheme.UpdateLimits("building/1/sensors/temperature", 30, 20, "tech", DateTimeOffset.UtcNow));
        Assert.NotNull(scheme.UpdateLimits("building/1/sensors/motion", 0, 1, "tech", DateTimeOffset.UtcNow));
    }
}
