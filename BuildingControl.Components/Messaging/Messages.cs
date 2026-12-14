namespace BuildingControl.Components.Messaging
{
    // Показання датчика: значення, одиниця вимірювання і час вимірювання
    public sealed class TelemetryMessage<T>
    {
        public T Value { get; set; } = default!;
        public string Unit { get; set; } = string.Empty;
        public DateTimeOffset MeasuredAtUtc { get; set; }
    }

    // Стан виконавчого механізму разом із режимом і уставками
    public sealed class ActuatorStateMessage
    {
        public bool IsOn { get; set; }
        public string Mode { get; set; } = "Auto";
        public double OnLevel { get; set; }
        public double OffLevel { get; set; }
        public bool SupportsSetpoints { get; set; }
        public string Reason { get; set; } = string.Empty;
        public DateTimeOffset ChangedAtUtc { get; set; }
    }

    // Команда механізму. Command: on, off, auto, manual, setpoints
    public sealed class ActuatorCommandMessage
    {
        public Guid CommandId { get; set; }
        public string Command { get; set; } = string.Empty;
        public double? OnLevel { get; set; }
        public double? OffLevel { get; set; }
        public string User { get; set; } = string.Empty;
        public DateTimeOffset IssuedAtUtc { get; set; }
    }

    // Команда вибору сценарію симуляції
    public sealed class ScenarioCommandMessage
    {
        public Guid CommandId { get; set; }
        public string Scenario { get; set; } = string.Empty;
        public string User { get; set; } = string.Empty;
        public DateTimeOffset IssuedAtUtc { get; set; }
    }

    // Відповідь симулятора на команду
    public sealed class CommandAckMessage
    {
        public Guid CommandId { get; set; }
        public bool Accepted { get; set; }
        public string Message { get; set; } = string.Empty;
        public DateTimeOffset ProcessedAtUtc { get; set; }
    }

    // Стан симулятора
    public sealed class SimulatorStatusMessage
    {
        public string Scenario { get; set; } = "Normal";
        public DateTimeOffset ChangedAtUtc { get; set; }
    }
}
