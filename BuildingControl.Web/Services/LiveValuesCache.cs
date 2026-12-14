using System.Collections.Concurrent;
using BuildingControl.Web.Models;

namespace BuildingControl.Web.Services
{
    // Останні показання датчиків, отримані з MQTT
    public sealed class LiveValuesCache
    {
        private readonly ConcurrentDictionary<string, SensorReading> _values = new();

        public void Update(SensorReading reading) => _values[reading.Topic] = reading;

        public List<SensorReading> GetAll() => _values.Values.OrderBy(r => r.Topic).ToList();

        public DateTimeOffset? LastMeasurementUtc =>
            _values.IsEmpty ? null : _values.Values.Max(v => v.MeasuredAtUtc);
    }
}
