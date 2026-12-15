using System.Globalization;

namespace BuildingControl.Components.Controls
{
    // Двопозиційний регулятор з гістерезисом для одного виконавчого механізму.
    // В автоматичному режимі вмикає механізм на рівні OnLevel і вимикає на рівні OffLevel;
    // у ручному — стан задає оператор, а показання датчика ігноруються.
    public sealed class HysteresisController
    {
        public string Key { get; }                // heating, ventilation, lighting
        public IActuator Actuator { get; }
        public string SensorName { get; }
        public string Unit { get; }
        public bool OnWhenAbove { get; }          // true — вмикати, коли значення ВИЩЕ за OnLevel
        public bool SupportsSetpoints { get; }    // для освітлення (датчик руху) уставки не задаються
        public double MinSetpoint { get; }
        public double MaxSetpoint { get; }

        public double OnLevel { get; private set; }
        public double OffLevel { get; private set; }
        public ControlMode Mode { get; private set; } = ControlMode.Auto;

        // Останній стан, опублікований у MQTT (null — ще не публікувався)
        public bool? PublishedState { get; set; }

        public string? OnReason { get; init; }
        public string? OffReason { get; init; }

        public HysteresisController(string key, IActuator actuator, string sensorName, string unit,
            double onLevel, double offLevel, bool onWhenAbove,
            bool supportsSetpoints = true, double minSetpoint = double.MinValue, double maxSetpoint = double.MaxValue)
        {
            Key = key;
            Actuator = actuator;
            SensorName = sensorName;
            Unit = unit;
            OnWhenAbove = onWhenAbove;
            SupportsSetpoints = supportsSetpoints;
            MinSetpoint = minSetpoint;
            MaxSetpoint = maxSetpoint;

            string? error = ValidateSetpoints(onLevel, offLevel);
            if (error != null)
            {
                throw new ArgumentException(error);
            }
            OnLevel = onLevel;
            OffLevel = offLevel;
        }

        // Перевірка уставок: межі діапазону і правильний напрямок гістерезису
        public string? ValidateSetpoints(double onLevel, double offLevel)
        {
            return ValidateSetpoints(OnWhenAbove, MinSetpoint, MaxSetpoint, Unit, onLevel, offLevel);
        }

        // Ті самі правила використовує вебзастосунок до надсилання команди
        public static string? ValidateSetpoints(bool onWhenAbove, double minSetpoint, double maxSetpoint,
            string unit, double onLevel, double offLevel)
        {
            if (double.IsNaN(onLevel) || double.IsNaN(offLevel) || double.IsInfinity(onLevel) || double.IsInfinity(offLevel))
            {
                return "Уставки мають бути числами";
            }
            if (onLevel < minSetpoint || onLevel > maxSetpoint || offLevel < minSetpoint || offLevel > maxSetpoint)
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "Уставки мають бути в межах {0}…{1} {2}", minSetpoint, maxSetpoint, unit).TrimEnd();
            }
            if (onWhenAbove && onLevel <= offLevel)
            {
                return "Рівень вмикання має бути більшим за рівень вимикання";
            }
            if (!onWhenAbove && onLevel >= offLevel)
            {
                return "Рівень вмикання має бути меншим за рівень вимикання";
            }
            return null;
        }

        // Повертає null, якщо уставки прийнято, інакше — текст помилки
        public string? SetSetpoints(double onLevel, double offLevel)
        {
            if (!SupportsSetpoints)
            {
                return "Для цього механізму уставки не задаються";
            }
            string? error = ValidateSetpoints(onLevel, offLevel);
            if (error != null)
            {
                return error;
            }
            OnLevel = onLevel;
            OffLevel = offLevel;
            return null;
        }

        public void SetMode(ControlMode mode)
        {
            Mode = mode;
        }

        // Ручна команда: дозволена лише в ручному режимі. Повертає причину перемикання або null
        public string? SetManualState(bool isOn, out string? error)
        {
            error = null;
            if (Mode != ControlMode.Manual)
            {
                error = "Ручне керування доступне лише в ручному режимі";
                return null;
            }
            if (Actuator.IsOn == isOn)
            {
                return null;
            }
            if (isOn)
            {
                Actuator.TurnOn();
            }
            else
            {
                Actuator.TurnOff();
            }
            return isOn ? "Ручне керування: увімкнено" : "Ручне керування: вимкнено";
        }

        // Автоматичне регулювання. Повертає причину, якщо стан змінився, інакше null.
        // demand — додаткова вимога роботи за іншим параметром: вмикає механізм і не дає його вимкнути
        public string? Evaluate(double value, bool demand = false, string? demandReason = null)
        {
            if (Mode != ControlMode.Auto)
            {
                return null;
            }

            string shown = value.ToString("0.0", CultureInfo.InvariantCulture);

            if (!Actuator.IsOn && ShouldTurnOn(value))
            {
                Actuator.TurnOn();
                return OnReason ?? string.Format(CultureInfo.InvariantCulture, "{0} = {1} {2}, {3} {4}",
                    SensorName, shown, Unit, OnWhenAbove ? "вище за" : "нижче за", OnLevel);
            }

            if (!Actuator.IsOn && demand)
            {
                Actuator.TurnOn();
                return demandReason ?? "Додаткова вимога";
            }

            if (Actuator.IsOn && !demand && ShouldTurnOff(value))
            {
                Actuator.TurnOff();
                return OffReason ?? string.Format(CultureInfo.InvariantCulture, "{0} = {1} {2}, норма (поріг вимкнення {3})",
                    SensorName, shown, Unit, OffLevel);
            }

            return null;
        }

        private bool ShouldTurnOn(double value)
        {
            return OnWhenAbove ? value >= OnLevel : value <= OnLevel;
        }

        private bool ShouldTurnOff(double value)
        {
            return OnWhenAbove ? value <= OffLevel : value >= OffLevel;
        }
    }
}
