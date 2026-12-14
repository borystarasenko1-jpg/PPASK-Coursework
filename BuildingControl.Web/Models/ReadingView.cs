namespace BuildingControl.Web.Models
{
    // Показання для мнемосхеми разом із результатом серверної перевірки меж
    public sealed class ReadingView
    {
        public string Topic { get; set; } = string.Empty;
        public object? Value { get; set; }
        public string Unit { get; set; } = string.Empty;
        public DateTimeOffset MeasuredAtUtc { get; set; }
        public string State { get; set; } = "Normal";
    }
}
