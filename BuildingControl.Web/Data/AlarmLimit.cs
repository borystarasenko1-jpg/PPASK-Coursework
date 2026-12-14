namespace BuildingControl.Web.Data
{
    // Допустимі межі параметра, задані технічним спеціалістом (зберігаються між перезапусками)
    public class AlarmLimit
    {
        public int Id { get; set; }
        public string Topic { get; set; } = string.Empty;
        public double? Min { get; set; }
        public double? Max { get; set; }
        public string UpdatedBy { get; set; } = string.Empty;
        public DateTimeOffset UpdatedAtUtc { get; set; }
    }
}
