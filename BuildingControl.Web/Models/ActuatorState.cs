namespace BuildingControl.Web.Models
{
    public sealed class ActuatorState
    {
        public string Key { get; set; } = string.Empty;
        public string Topic { get; set; } = string.Empty;
        public bool IsOn { get; set; }
        public string Mode { get; set; } = "Auto";
        public double OnLevel { get; set; }
        public double OffLevel { get; set; }
        public bool SupportsSetpoints { get; set; }
        public string Reason { get; set; } = string.Empty;
        public DateTimeOffset ChangedAtUtc { get; set; }
    }
}
