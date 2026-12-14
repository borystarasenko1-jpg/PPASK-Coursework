namespace BuildingControl.Web.Models
{
    // Опис виконавчого механізму на мнемосхемі
    public sealed class ActuatorView
    {
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;
        public string Topic { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;   // heater, fan або light
        public string SensorKey { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public bool SupportsSetpoints { get; set; }
        public bool OnWhenAbove { get; set; }
        public double MinSetpoint { get; set; }
        public double MaxSetpoint { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
    }
}
