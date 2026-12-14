using BuildingControl.Components.Controls;
using BuildingControl.Components.Messaging;
using BuildingControl.Components.Simulation;
using BuildingControl.Web.Data;
using BuildingControl.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace BuildingControl.Web.Services
{
    public sealed record CommandResult(bool Ok, string Message, Guid CommandId);

    // Перевіряє команди оператора, записує їх у журнал і публікує в MQTT
    public sealed class CommandService
    {
        private static readonly string[] ActuatorCommands = { "on", "off", "auto", "manual", "setpoints" };

        private readonly SchemeConfigService _scheme;
        private readonly ActuatorStateCache _states;
        private readonly ICommandPublisher _publisher;
        private readonly ApplicationDbContext _db;
        private readonly ILogger<CommandService> _logger;

        public CommandService(SchemeConfigService scheme, ActuatorStateCache states, ICommandPublisher publisher,
            ApplicationDbContext db, ILogger<CommandService> logger)
        {
            _scheme = scheme;
            _states = states;
            _publisher = publisher;
            _db = db;
            _logger = logger;
        }

        public async Task<CommandResult> SendActuatorCommandAsync(string key, string command, double? onLevel,
            double? offLevel, string user)
        {
            ActuatorView? actuator = _scheme.FindActuator(key);
            if (actuator == null)
            {
                return new CommandResult(false, "Невідомий механізм", Guid.Empty);
            }
            command = (command ?? string.Empty).Trim().ToLowerInvariant();
            if (!ActuatorCommands.Contains(command))
            {
                return new CommandResult(false, "Невідома команда", Guid.Empty);
            }

            string details = string.Empty;
            if (command == "setpoints")
            {
                if (!actuator.SupportsSetpoints)
                {
                    return new CommandResult(false, "Для механізму «" + actuator.Name + "» уставки не задаються", Guid.Empty);
                }
                if (onLevel == null || offLevel == null)
                {
                    return new CommandResult(false, "Введіть обидві уставки", Guid.Empty);
                }
                string? error = HysteresisController.ValidateSetpoints(actuator.OnWhenAbove, actuator.MinSetpoint,
                    actuator.MaxSetpoint, actuator.Unit, onLevel.Value, offLevel.Value);
                if (error != null)
                {
                    return new CommandResult(false, error, Guid.Empty);
                }
                details = $"увімкнення {onLevel} {actuator.Unit}, вимкнення {offLevel} {actuator.Unit}";
            }
            else if (command is "on" or "off")
            {
                ActuatorState? state = _states.Get(actuator.Topic);
                if (state != null && state.Mode != "Manual")
                {
                    return new CommandResult(false, "Спочатку переведіть механізм у ручний режим", Guid.Empty);
                }
            }

            var message = new ActuatorCommandMessage
            {
                CommandId = Guid.NewGuid(),
                Command = command,
                OnLevel = onLevel,
                OffLevel = offLevel,
                User = user,
                IssuedAtUtc = DateTimeOffset.UtcNow
            };
            return await PublishAndLogAsync(Topics.ActuatorCommand(actuator.Key), message, message.CommandId,
                user, actuator.Key, command, details);
        }

        public async Task<CommandResult> SendScenarioAsync(string scenario, string user)
        {
            if (!Enum.TryParse(scenario, out Scenario parsed) || !Enum.IsDefined(parsed))
            {
                return new CommandResult(false, "Невідомий сценарій", Guid.Empty);
            }
            var message = new ScenarioCommandMessage
            {
                CommandId = Guid.NewGuid(),
                Scenario = parsed.ToString(),
                User = user,
                IssuedAtUtc = DateTimeOffset.UtcNow
            };
            return await PublishAndLogAsync(Topics.ScenarioCommand, message, message.CommandId,
                user, "scenario", parsed.ToString(), string.Empty);
        }

        // Дії, що не надсилаються в MQTT (зміна меж, збереження показань), теж потрапляють у журнал
        public async Task LogActionAsync(string user, string target, string command, string details)
        {
            _db.CommandLogs.Add(new CommandLog
            {
                CommandId = Guid.NewGuid(),
                UserName = user,
                Target = target,
                Command = command,
                Details = details,
                IssuedAtUtc = DateTimeOffset.UtcNow,
                Status = "Saved",
                StatusMessage = "Збережено"
            });
            await _db.SaveChangesAsync();
        }

        private async Task<CommandResult> PublishAndLogAsync<T>(string topic, T payload, Guid commandId,
            string user, string target, string command, string details)
        {
            var log = new CommandLog
            {
                CommandId = commandId,
                UserName = user,
                Target = target,
                Command = command,
                Details = details,
                IssuedAtUtc = DateTimeOffset.UtcNow,
                Status = "Sent",
                StatusMessage = "Очікування підтвердження"
            };
            _db.CommandLogs.Add(log);
            await _db.SaveChangesAsync();

            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await _publisher.PublishAsync(topic, payload, timeout.Token);
                return new CommandResult(true, "Команду надіслано", commandId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Не вдалося надіслати команду {Command} у {Topic}: {Message}", command, topic, ex.Message);
                log.Status = "Error";
                log.StatusMessage = "MQTT-брокер недоступний";
                await _db.SaveChangesAsync();
                return new CommandResult(false, "Не вдалося надіслати команду: MQTT-брокер недоступний", commandId);
            }
        }

        // Статус команди для інтерфейсу (після підтвердження симулятором)
        public Task<CommandLog?> FindAsync(Guid commandId) =>
            _db.CommandLogs.AsNoTracking().FirstOrDefaultAsync(c => c.CommandId == commandId);
    }
}
