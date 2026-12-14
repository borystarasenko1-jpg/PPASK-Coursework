namespace BuildingControl.Web.Data
{
    // Запис журналу аварій: виникнення аварії або повернення параметра до норми
    public class AlarmEvent
    {
        public int Id { get; set; }
        public string Topic { get; set; } = string.Empty;
        public string SensorName { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;     // Alarm або Normal
        public string State { get; set; } = string.Empty;    // High, Low або Normal
        public double Value { get; set; }
        public string Unit { get; set; } = string.Empty;
        public double? Min { get; set; }
        public double? Max { get; set; }
        public bool Notified { get; set; }
        public DateTimeOffset TimeUtc { get; set; }
    }
}
