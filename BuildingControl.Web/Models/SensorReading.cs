using System.Text.Json;

namespace BuildingControl.Web.Models
{
    public sealed class SensorReading
    {
        public string Topic { get; set; } = string.Empty;
        public JsonElement Value { get; set; }
        public string Unit { get; set; } = string.Empty;
        public DateTimeOffset MeasuredAtUtc { get; set; }

        // Value має тип JsonElement: число (температура, вологість, CO2) або true/false (рух)
        public double NumericValue => Value.ValueKind switch
        {
            JsonValueKind.Number => Value.GetDouble(),
            JsonValueKind.True => 1,
            _ => 0
        };

        public bool IsBinary => Value.ValueKind is JsonValueKind.True or JsonValueKind.False;
    }
}
