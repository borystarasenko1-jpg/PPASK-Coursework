using BuildingControl.Web.Data;

namespace BuildingControl.Web.Models
{
    // Фільтр сторінки історії показань
    public sealed class HistoryFilter
    {
        public string? Sensor { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    public sealed class HistoryPage
    {
        public HistoryFilter Filter { get; set; } = new();
        public List<SensorSample> Items { get; set; } = new();
        public int Total { get; set; }
        public IReadOnlyList<SensorView> Sensors { get; set; } = Array.Empty<SensorView>();
        public int Pages => Math.Max(1, (int)Math.Ceiling(Total / (double)Filter.PageSize));
    }
}
