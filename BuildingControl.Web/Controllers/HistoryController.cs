using BuildingControl.Web.Data;
using BuildingControl.Web.Models;
using BuildingControl.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BuildingControl.Web.Controllers
{
    // Історія показань з бази даних: таблиця з фільтрами, експорт CSV і тренди
    [Authorize]
    public class HistoryController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly SchemeConfigService _scheme;

        public HistoryController(ApplicationDbContext db, SchemeConfigService scheme)
        {
            _db = db;
            _scheme = scheme;
        }

        public async Task<IActionResult> Index(HistoryFilter filter, string? savedBy)
        {
            filter.Page = Math.Max(1, filter.Page);
            IQueryable<SensorSample> query = Apply(filter);
            if (!string.IsNullOrWhiteSpace(savedBy))
            {
                query = query.Where(s => s.SavedBy == savedBy);
                ViewBag.SavedBy = savedBy;
            }
            var page = new HistoryPage
            {
                Filter = filter,
                Total = await query.CountAsync(),
                Items = await query.OrderByDescending(s => s.MeasuredAtUtc).ThenByDescending(s => s.Id)
                    .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(),
                Sensors = _scheme.GetSensors()
            };
            return View(page);
        }

        public async Task<IActionResult> Export(HistoryFilter filter)
        {
            List<SensorSample> rows = await Apply(filter).OrderBy(s => s.MeasuredAtUtc).Take(100_000).ToListAsync();
            byte[] csv = CsvWriter.Build(
                new[] { "Час", "Датчик", "Топік", "Значення", "Одиниця", "Записав" },
                rows.Select(s => new object?[]
                {
                    s.MeasuredAtUtc, _scheme.FindSensor(s.Topic)?.Name ?? s.Topic, s.Topic, s.Value, s.Unit, s.SavedBy
                }));
            return File(csv, "text/csv", $"history_{DateTime.Now:yyyyMMdd_HHmm}.csv");
        }

        public IActionResult Trends()
        {
            return View(_scheme.GetSensors());
        }

        // Дані для графіка: показання датчика за останні N хвилин (усереднені до ≤ 400 точок)
        [HttpGet]
        public async Task<IActionResult> TrendData(string sensor, int minutes = 30)
        {
            SensorView? view = _scheme.FindSensor(sensor);
            if (view == null)
            {
                return NotFound();
            }
            minutes = Math.Clamp(minutes, 5, 7 * 24 * 60);
            DateTimeOffset from = DateTimeOffset.UtcNow.AddMinutes(-minutes);
            var points = await _db.SensorSamples.AsNoTracking()
                .Where(s => s.Topic == view.Topic && s.MeasuredAtUtc >= from && s.SavedBy == "auto")
                .OrderBy(s => s.MeasuredAtUtc)
                .Select(s => new { t = s.MeasuredAtUtc, v = s.Value })
                .ToListAsync();

            int step = Math.Max(1, points.Count / 400);
            var data = points
                .Select((p, i) => new { p, g = i / step })
                .GroupBy(x => x.g)
                .Select(g => new { t = g.First().p.t, v = Math.Round(g.Average(x => x.p.v), 2) })
                .ToList();

            (double? min, double? max) = _scheme.GetLimits(view);
            return Json(new { name = view.Name + " " + view.Tag, unit = view.Unit, min, max, binary = view.IsBinary, points = data });
        }

        private IQueryable<SensorSample> Apply(HistoryFilter filter)
        {
            IQueryable<SensorSample> query = _db.SensorSamples.AsNoTracking();
            SensorView? sensor = string.IsNullOrWhiteSpace(filter.Sensor) ? null : _scheme.FindSensor(filter.Sensor);
            if (sensor != null)
            {
                query = query.Where(s => s.Topic == sensor.Topic);
            }
            if (filter.From.HasValue)
            {
                DateTimeOffset from = new DateTimeOffset(filter.From.Value, TimeZoneInfo.Local.GetUtcOffset(filter.From.Value));
                query = query.Where(s => s.MeasuredAtUtc >= from);
            }
            if (filter.To.HasValue)
            {
                DateTimeOffset to = new DateTimeOffset(filter.To.Value, TimeZoneInfo.Local.GetUtcOffset(filter.To.Value));
                query = query.Where(s => s.MeasuredAtUtc <= to);
            }
            return query;
        }
    }
}
