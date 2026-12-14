using System.Globalization;
using BuildingControl.Web.Data;
using BuildingControl.Web.Models;
using BuildingControl.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BuildingControl.Web.Controllers
{
    // Налаштування допустимих меж параметрів (технічний спеціаліст, адміністратор)
    [Authorize(Policy = "CanConfigure")]
    public class SettingsController : Controller
    {
        private readonly SchemeConfigService _scheme;
        private readonly ApplicationDbContext _db;
        private readonly CommandService _commands;

        public SettingsController(SchemeConfigService scheme, ApplicationDbContext db, CommandService commands)
        {
            _scheme = scheme;
            _db = db;
            _commands = commands;
        }

        public IActionResult Index()
        {
            return View(_scheme.GetSensors().Where(s => !s.IsBinary).ToList());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateLimits(string topic, string? min, string? max)
        {
            if (!NumberParser.TryParse(min, out double? minValue) || !NumberParser.TryParse(max, out double? maxValue))
            {
                TempData["Error"] = "Межі мають бути числами (або порожні — без обмеження)";
                return RedirectToAction("Index");
            }

            string user = User.Identity?.Name ?? "unknown";
            DateTimeOffset now = DateTimeOffset.UtcNow;
            string? error = _scheme.UpdateLimits(topic, minValue, maxValue, user, now);
            SensorView? sensor = _scheme.FindSensor(topic);
            if (error != null || sensor == null)
            {
                TempData["Error"] = (sensor?.Name ?? topic) + ": " + (error ?? "невідомий датчик");
                return RedirectToAction("Index");
            }

            AlarmLimit? limit = await _db.AlarmLimits.FirstOrDefaultAsync(l => l.Topic == topic);
            if (limit == null)
            {
                limit = new AlarmLimit { Topic = topic };
                _db.AlarmLimits.Add(limit);
            }
            limit.Min = minValue;
            limit.Max = maxValue;
            limit.UpdatedBy = user;
            limit.UpdatedAtUtc = now;
            await _db.SaveChangesAsync();

            string details = $"{sensor.Name}: мін {minValue?.ToString(CultureInfo.InvariantCulture) ?? "—"}, " +
                             $"макс {maxValue?.ToString(CultureInfo.InvariantCulture) ?? "—"} {sensor.Unit}";
            await _commands.LogActionAsync(user, "limits", "update", details);
            TempData["Message"] = "Межі збережено. " + details;
            return RedirectToAction("Index");
        }
    }
}
