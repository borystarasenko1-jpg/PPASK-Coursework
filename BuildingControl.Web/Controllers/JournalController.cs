using BuildingControl.Web.Data;
using BuildingControl.Web.Security;
using BuildingControl.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BuildingControl.Web.Controllers
{
    // Журнали: аварій (усі користувачі), команд і дій (техн. спеціаліст, адміністратор), входів (адміністратор)
    [Authorize]
    public class JournalController : Controller
    {
        private readonly ApplicationDbContext _db;

        public JournalController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Alarms(string? kind, DateTime? from, DateTime? to, bool csv = false)
        {
            IQueryable<AlarmEvent> q = _db.AlarmEvents.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(kind))
            {
                q = q.Where(a => a.Kind == kind);
            }
            if (from.HasValue)
            {
                DateTimeOffset f = new(from.Value, TimeZoneInfo.Local.GetUtcOffset(from.Value));
                q = q.Where(a => a.TimeUtc >= f);
            }
            if (to.HasValue)
            {
                DateTimeOffset t = new(to.Value, TimeZoneInfo.Local.GetUtcOffset(to.Value));
                q = q.Where(a => a.TimeUtc <= t);
            }
            if (csv)
            {
                List<AlarmEvent> all = await q.OrderBy(a => a.TimeUtc).ToListAsync();
                return File(CsvWriter.Build(
                    new[] { "Час", "Датчик", "Подія", "Стан", "Значення", "Одиниця", "Мін", "Макс", "Сповіщено" },
                    all.Select(a => new object?[] { a.TimeUtc, a.SensorName, a.Kind == "Alarm" ? "Аварія" : "Норма",
                        a.State, a.Value, a.Unit, a.Min, a.Max, a.Notified })),
                    "text/csv", $"alarms_{DateTime.Now:yyyyMMdd_HHmm}.csv");
            }
            ViewBag.Kind = kind;
            ViewBag.From = from;
            ViewBag.To = to;
            return View(await q.OrderByDescending(a => a.TimeUtc).Take(300).ToListAsync());
        }

        [Authorize(Policy = "CanConfigure")]
        public async Task<IActionResult> Commands(string? user, string? target, bool csv = false)
        {
            IQueryable<CommandLog> q = _db.CommandLogs.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(user))
            {
                q = q.Where(c => c.UserName.Contains(user));
            }
            if (!string.IsNullOrWhiteSpace(target))
            {
                q = q.Where(c => c.Target == target);
            }
            if (csv)
            {
                List<CommandLog> all = await q.OrderBy(c => c.IssuedAtUtc).ToListAsync();
                return File(CsvWriter.Build(
                    new[] { "Час", "Користувач", "Об'єкт", "Команда", "Параметри", "Статус", "Відповідь", "Підтверджено" },
                    all.Select(c => new object?[] { c.IssuedAtUtc, c.UserName, c.Target, c.Command, c.Details,
                        c.Status, c.StatusMessage, c.AckAtUtc })),
                    "text/csv", $"commands_{DateTime.Now:yyyyMMdd_HHmm}.csv");
            }
            ViewBag.User = user;
            ViewBag.Target = target;
            return View(await q.OrderByDescending(c => c.IssuedAtUtc).Take(300).ToListAsync());
        }

        [Authorize(Roles = AppRoles.Admin)]
        public async Task<IActionResult> Logins()
        {
            return View(await _db.LoginEvents.AsNoTracking().OrderByDescending(e => e.Id).Take(200).ToListAsync());
        }
    }
}
