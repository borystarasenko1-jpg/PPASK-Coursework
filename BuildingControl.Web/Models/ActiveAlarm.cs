namespace BuildingControl.Web.Models
{
    // Активна аварія, яку бачить оператор на мнемосхемі
    public sealed class ActiveAlarm
    {
        public string Topic { get; set; } = string.Empty;
        public string SensorName { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;   // High або Low
        public double Value { get; set; }
        public string Unit { get; set; } = string.Empty;
        public double? Min { get; set; }
        public double? Max { get; set; }
        public DateTimeOffset SinceUtc { get; set; }
    }
}
