using BuildingControl.Components.Monitoring;
using BuildingControl.Web.Models;

namespace BuildingControl.Web.Services
{
    // Конфігурація мнемосхеми: датчики, механізми та допустимі межі параметрів
    public sealed class SchemeConfigService
    {
        private readonly object _lock = new();

        private readonly List<SensorView> _sensors = new()
        {
            new SensorView { Key = "temperature", Name = "Температура", Tag = "TE-1", Topic = "building/1/sensors/temperature",
                Unit = "°C", X = 40, Y = 110, Min = 16, Max = 27, RangeLow = -20, RangeHigh = 60 },
            new SensorView { Key = "humidity", Name = "Відносна вологість", Tag = "ME-1", Topic = "building/1/sensors/humidity",
                Unit = "%", X = 290, Y = 110, Min = 30, Max = 70, RangeLow = 0, RangeHigh = 100 },
            new SensorView { Key = "co2", Name = "Концентрація CO₂", Tag = "QE-1", Topic = "building/1/sensors/co2",
                Unit = "ppm", X = 540, Y = 110, Min = null, Max = 1200, RangeLow = 300, RangeHigh = 5000 },
            new SensorView { Key = "motion", Name = "Присутність (рух)", Tag = "MS-1", Topic = "building/1/sensors/motion",
                Unit = "", IsBinary = true, X = 790, Y = 110 }
        };

        private readonly List<ActuatorView> _actuators = new()
        {
            new ActuatorView { Key = "heating", Name = "Опалення", Tag = "H-1", Topic = "building/1/actuators/heating/state",
                Kind = "heater", SensorKey = "temperature", Unit = "°C", SupportsSetpoints = true, OnWhenAbove = false,
                MinSetpoint = 10, MaxSetpoint = 30, X = 40, Y = 330 },
            new ActuatorView { Key = "ventilation", Name = "Вентиляція", Tag = "V-1", Topic = "building/1/actuators/ventilation/state",
                Kind = "fan", SensorKey = "humidity", Unit = "%", SupportsSetpoints = true, OnWhenAbove = true,
                MinSetpoint = 20, MaxSetpoint = 90, X = 400, Y = 330 },
            new ActuatorView { Key = "lighting", Name = "Освітлення", Tag = "EL-1", Topic = "building/1/actuators/lighting/state",
                Kind = "light", SensorKey = "motion", Unit = "", SupportsSetpoints = false, OnWhenAbove = true, X = 760, Y = 330 }
        };

        public IReadOnlyList<SensorView> GetSensors() => _sensors;

        public IReadOnlyList<ActuatorView> GetActuators() => _actuators;

        public SensorView? FindSensor(string topicOrKey) =>
            _sensors.FirstOrDefault(s => s.Topic == topicOrKey || s.Key == topicOrKey);

        public ActuatorView? FindActuator(string topicOrKey) =>
            _actuators.FirstOrDefault(a => a.Topic == topicOrKey || a.Key == topicOrKey);

        // Повертає null, якщо межі прийнято, інакше — текст помилки
        public string? UpdateLimits(string topic, double? min, double? max, string user, DateTimeOffset when)
        {
            SensorView? sensor = FindSensor(topic);
            if (sensor == null)
            {
                return "Невідомий датчик";
            }
            if (sensor.IsBinary)
            {
                return "Для двійкового датчика межі не задаються";
            }
            string? error = LimitChecker.ValidateLimits(min, max, sensor.RangeLow, sensor.RangeHigh);
            if (error != null)
            {
                return error;
            }
            lock (_lock)
            {
                sensor.Min = min;
                sensor.Max = max;
                sensor.LimitsUpdatedBy = user;
                sensor.LimitsUpdatedAtUtc = when;
            }
            return null;
        }

        public (double? Min, double? Max) GetLimits(SensorView sensor)
        {
            lock (_lock)
            {
                return (sensor.Min, sensor.Max);
            }
        }
    }
}
