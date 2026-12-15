using System.Globalization;
using BuildingControl.Components.Monitoring;
using BuildingControl.Web.Data;
using BuildingControl.Web.Models;
using BuildingControl.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace BuildingControl.Web.Notifications
{
    // Серверна перевірка показань на допустимі межі.
    // Сповіщення надсилаються лише при зміні стану: норма → аварія та аварія → норма.
    public class AlarmMonitor
    {
        private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(1);
        private static readonly CultureInfo Culture = new("uk-UA");

        private readonly SchemeConfigService _scheme;
        private readonly NotificationService _notifications;
        private readonly IServiceScopeFactory? _scopes;
        private readonly TimeProvider _time;
        private readonly ILogger<AlarmMonitor>? _logger;
        private readonly Dictionary<string, AlarmState> _states = new();
        private readonly object _lock = new();

        public AlarmMonitor(SchemeConfigService scheme, NotificationService notifications,
            IServiceScopeFactory? scopes = null, TimeProvider? time = null, ILogger<AlarmMonitor>? logger = null)
        {
            _scheme = scheme;
            _notifications = notifications;
            _scopes = scopes;
            _time = time ?? TimeProvider.System;
            _logger = logger;
        }

        public LimitState GetState(string topic)
        {
            lock (_lock)
            {
                return _states.TryGetValue(topic, out AlarmState? s) ? s.Current : LimitState.Normal;
            }
        }

        public List<ActiveAlarm> GetActiveAlarms()
        {
            lock (_lock)
            {
                return _states.Values.Where(s => s.Current != LimitState.Normal)
                    .Select(s => new ActiveAlarm
                    {
                        Topic = s.Topic,
                        SensorName = s.SensorName,
                        State = s.Current.ToString(),
                        Value = s.LastValue,
                        Unit = s.Unit,
                        Min = s.Min,
                        Max = s.Max,
                        SinceUtc = s.SinceUtc
                    })
                    .OrderBy(a => a.SinceUtc)
                    .ToList();
            }
        }

        public async Task CheckAsync(SensorReading reading)
        {
            SensorView? sensor = _scheme.FindSensor(reading.Topic);
            if (sensor == null || sensor.IsBinary)
            {
                return;
            }

            (double? min, double? max) = _scheme.GetLimits(sensor);
            double value = reading.NumericValue;
            LimitState newState = LimitChecker.Check(value, min, max);
            DateTimeOffset now = _time.GetUtcNow();
            string? message = null;
            AlarmEvent? evt = null;
            bool delayed = false;

            lock (_lock)
            {
                if (!_states.TryGetValue(reading.Topic, out AlarmState? state))
                {
                    state = new AlarmState { Topic = reading.Topic };
                    _states[reading.Topic] = state;
                }
                state.SensorName = sensor.Name + " " + sensor.Tag;
                state.Unit = reading.Unit;
                state.LastValue = value;
                state.Min = min;
                state.Max = max;

                string time = now.ToLocalTime().ToString("HH:mm:ss", Culture);
                LimitState previous = state.Current;

                if (newState == previous)
                {
                    // Стан не змінився — повідомлення не надсилаємо. Виняток: про цю аварію ще не повідомлено
                    // через захист від «дрижання», а вона триває і після завершення паузи
                    if (newState == LimitState.Normal || state.AlarmSent || now - state.LastAlarmSentUtc < Cooldown)
                    {
                        return;
                    }
                    state.AlarmSent = true;
                    state.LastAlarmSentUtc = now;
                    delayed = true;
                    message = "🔴 АВАРІЯ " + time + "\n" + Describe(sensor, value, reading.Unit, newState, min, max);
                }
                else if (newState != LimitState.Normal)
                {
                    state.Current = newState;
                    state.SinceUtc = now;
                    evt = NewEvent(sensor, reading, value, min, max, "Alarm", newState, now);
                    // Захист від «дрижання» біля межі: повторна аварія не частіше ніж раз на Cooldown
                    if (now - state.LastAlarmSentUtc >= Cooldown || previous != LimitState.Normal)
                    {
                        state.AlarmSent = true;
                        state.LastAlarmSentUtc = now;
                        message = "🔴 АВАРІЯ " + time + "\n" + Describe(sensor, value, reading.Unit, newState, min, max);
                    }
                }
                else
                {
                    state.Current = newState;
                    state.SinceUtc = now;
                    evt = NewEvent(sensor, reading, value, min, max, "Normal", newState, now);
                    if (state.AlarmSent)
                    {
                        state.AlarmSent = false;
                        message = "🟢 НОРМА " + time + "\n" + Describe(sensor, value, reading.Unit, newState, min, max);
                    }
                }
            }

            // Надсилання поза lock: у lock не можна писати await
            if (message != null)
            {
                DeliveryResult result = await _notifications.SendAsync(message);
                // У журналі позначається лише доставка зовнішнім каналом (Telegram), а не запис у лог
                bool notified = result.External > 0;
                if (evt != null)
                {
                    evt.Notified = notified;
                }
                else if (delayed && notified)
                {
                    await MarkNotifiedAsync(reading.Topic);
                }
            }
            if (evt != null)
            {
                await SaveEventAsync(evt);
            }
        }

        private static AlarmEvent NewEvent(SensorView sensor, SensorReading reading, double value,
            double? min, double? max, string kind, LimitState state, DateTimeOffset now) => new()
        {
            Topic = reading.Topic,
            SensorName = sensor.Name + " " + sensor.Tag,
            Kind = kind,
            State = state.ToString(),
            Value = value,
            Unit = reading.Unit,
            Min = min,
            Max = max,
            TimeUtc = now
        };

        // Відкладене повідомлення: відмітка ставиться в уже записаній події аварії
        private async Task MarkNotifiedAsync(string topic)
        {
            if (_scopes == null)
            {
                return;
            }
            try
            {
                using IServiceScope scope = _scopes.CreateScope();
                ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                AlarmEvent? last = await db.AlarmEvents.Where(a => a.Topic == topic && a.Kind == "Alarm")
                    .OrderByDescending(a => a.TimeUtc).FirstOrDefaultAsync();
                if (last != null)
                {
                    last.Notified = true;
                    await db.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning("Не вдалося оновити подію аварії: {Message}", ex.Message);
            }
        }

        private async Task SaveEventAsync(AlarmEvent evt)
        {
            if (_scopes == null)
            {
                return;
            }
            try
            {
                using IServiceScope scope = _scopes.CreateScope();
                ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                db.AlarmEvents.Add(evt);
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger?.LogWarning("Не вдалося записати подію аварії: {Message}", ex.Message);
            }
        }

        public static string Describe(SensorView sensor, double value, string unit, LimitState state, double? min, double? max)
        {
            string shown = value.ToString("0.#", Culture) + " " + unit;
            string limits = "межі " + (min?.ToString("0.#", Culture) ?? "—") + " … " + (max?.ToString("0.#", Culture) ?? "—") + " " + unit;
            string what = state switch
            {
                LimitState.High => "вище за максимум",
                LimitState.Low => "нижче за мінімум",
                _ => "повернулося до норми"
            };
            return $"{sensor.Name} {sensor.Tag}: {shown} — {what} ({limits})";
        }

        private sealed class AlarmState
        {
            public string Topic { get; set; } = string.Empty;
            public string SensorName { get; set; } = string.Empty;
            public string Unit { get; set; } = string.Empty;
            public LimitState Current { get; set; } = LimitState.Normal;
            public double LastValue { get; set; }
            public double? Min { get; set; }
            public double? Max { get; set; }
            public DateTimeOffset SinceUtc { get; set; }
            public bool AlarmSent { get; set; }
            public DateTimeOffset LastAlarmSentUtc { get; set; } = DateTimeOffset.MinValue;
        }
    }
}
