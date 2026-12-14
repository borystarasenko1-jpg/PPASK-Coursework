using BuildingControl.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BuildingControl.Web.Controllers
{
    // Команди керування з вебінтерфейсу. Відповідь — JSON для мнемосхеми
    [Authorize(Policy = "CanControl")]
    public class ControlController : Controller
    {
        private readonly CommandService _commands;

        public ControlController(CommandService commands)
        {
            _commands = commands;
        }

        // command: auto, manual, on, off, setpoints
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Actuator(string key, string command, string? onLevel, string? offLevel)
        {
            if (!NumberParser.TryParse(onLevel, out double? on) || !NumberParser.TryParse(offLevel, out double? off))
            {
                return Json(new { ok = false, message = "Уставки мають бути числами" });
            }
            CommandResult result = await _commands.SendActuatorCommandAsync(key, command, on, off,
                User.Identity?.Name ?? "unknown");
            return Json(new { ok = result.Ok, message = result.Message, commandId = result.CommandId });
        }

        // Вибір сценарію симуляції — лише технічний спеціаліст і адміністратор
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "CanConfigure")]
        public async Task<IActionResult> Scenario(string scenario)
        {
            CommandResult result = await _commands.SendScenarioAsync(scenario, User.Identity?.Name ?? "unknown");
            return Json(new { ok = result.Ok, message = result.Message, commandId = result.CommandId });
        }

        // Статус команди після підтвердження симулятором
        [HttpGet]
        public async Task<IActionResult> CommandStatus(Guid id)
        {
            var log = await _commands.FindAsync(id);
            if (log == null)
            {
                return NotFound();
            }
            return Json(new { status = log.Status, message = log.StatusMessage });
        }
    }
}
