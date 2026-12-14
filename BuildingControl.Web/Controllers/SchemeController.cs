using BuildingControl.Web.Data;
using BuildingControl.Web.Models;
using BuildingControl.Web.Notifications;
using BuildingControl.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BuildingControl.Web.Controllers
{
    // Мнемосхема і дані для її оновлення без перезавантаження сторінки
    [Authorize]
    public class SchemeController : Controller
    {
        private readonly SchemeConfigService _scheme;
        private readonly LiveValuesCache _cache;
        private readonly ActuatorStateCache _actuatorCache;
        private readonly SimulatorStatusCache _simulator;
        private readonly AlarmMonitor _alarms;
        private readonly MqttListener _listener;
        private readonly ApplicationDbContext _db;
        private readonly CommandService _commands;

        public SchemeController(SchemeConfigService scheme, LiveValuesCache cache, ActuatorStateCache actuatorCache,
            SimulatorStatusCache simulator, AlarmMonitor alarms, MqttListener listener, ApplicationDbContext db,
            CommandService commands)
        {
            _scheme = scheme;
            _cache = cache;
            _actuatorCache = actuatorCache;
            _simulator = simulator;
            _alarms = alarms;
            _listener = listener;
            _db = db;
            _commands = commands;
        }

        public IActionResult Index()
        {
            ViewBag.Actuators = _scheme.GetActuators();
            return View(_scheme.GetSensors());
        }

        // Поточні показання з результатом серверної перевірки меж
        [HttpGet]
        public IActionResult Current()
        {
            List<ReadingView> list = _cache.GetAll().Select(r => new ReadingView
            {
                Topic = r.Topic,
                Value = r.IsBinary ? r.NumericValue > 0 : r.NumericValue,
                Unit = r.Unit,
                MeasuredAtUtc = r.MeasuredAtUtc,
                State = _alarms.GetState(r.Topic).ToString()
            }).ToList();
            return Json(list);
        }

        [HttpGet]
        public IActionResult Actuators() => Json(_actuatorCache.GetAll());

        [HttpGet]
        public IActionResult Alarms() => Json(_alarms.GetActiveAlarms());

        // Стан зв'язку: брокер, остання телеметрія, сценарій симулятора
        [HttpGet]
        public IActionResult Status()
        {
            DateTimeOffset? last = _cache.LastMeasurementUtc;
            return Json(new
            {
                brokerConnected = _listener.IsConnected,
                lastMeasurementUtc = last,
                simulatorOnline = last != null && DateTimeOffset.UtcNow - last < TimeSpan.FromSeconds(10),
                scenario = _simulator.Scenario,
                scenarioChangedAtUtc = _simulator.ChangedAtUtc
            });
        }

        // Ручне збереження «знімка» показань з позначкою користувача
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "CanSaveReadings")]
        public async Task<IActionResult> Save()
        {
            string userName = User.Identity?.Name ?? "unknown";
            int count = 0;
            foreach (SensorReading r in _cache.GetAll())
            {
                _db.SensorSamples.Add(new SensorSample
                {
                    Topic = r.Topic,
                    Value = r.NumericValue,
                    Unit = r.Unit,
                    MeasuredAtUtc = r.MeasuredAtUtc,
                    SavedBy = userName
                });
                count++;
            }
            await _db.SaveChangesAsync();
            await _commands.LogActionAsync(userName, "history", "save", "Збережено показань: " + count);
            return RedirectToAction("Index", "History", new { savedBy = userName });
        }
    }
}
