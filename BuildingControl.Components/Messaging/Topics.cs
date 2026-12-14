namespace BuildingControl.Components.Messaging
{
    // Структура MQTT-тем системи керування будівлею
    public static class Topics
    {
        public const string Root = "building/1";

        // Телеметрія: building/1/sensors/{temperature|humidity|co2|motion}
        public const string Sensors = Root + "/sensors/";
        public static string Sensor(string key) => Sensors + key;

        // Стан механізму (retain): building/1/actuators/{key}/state
        public static string ActuatorState(string key) => Root + "/actuators/" + key + "/state";

        // Команди керування механізмом: building/1/commands/actuators/{key}
        public const string ActuatorCommandsFilter = Root + "/commands/actuators/+";
        public static string ActuatorCommand(string key) => Root + "/commands/actuators/" + key;

        // Команда вибору режиму симуляції (норма / аварійні сценарії)
        public const string ScenarioCommand = Root + "/commands/scenario";

        // Підтвердження виконання команд симулятором
        public const string CommandAck = Root + "/events/command-ack";

        // Стан симулятора (retain): поточний сценарій
        public const string SimulatorStatus = Root + "/simulator/status";
    }
}
