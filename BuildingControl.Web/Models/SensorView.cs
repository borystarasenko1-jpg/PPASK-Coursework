namespace BuildingControl.Web.Models
{
    // Опис датчика на мнемосхемі та його допустимі межі
    public sealed class SensorView
    {
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;        // позначення на схемі, напр. TE-1
        public string Topic { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public bool IsBinary { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public double? Min { get; set; }
        public double? Max { get; set; }
        public double RangeLow { get; set; }                   // діапазон, у якому можна задавати межі
        public double RangeHigh { get; set; }
        public string? LimitsUpdatedBy { get; set; }
        public DateTimeOffset? LimitsUpdatedAtUtc { get; set; }
    }
}
