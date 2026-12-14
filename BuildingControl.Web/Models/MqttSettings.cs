namespace BuildingControl.Web.Models
{
    public sealed class MqttSettings
    {
        public string Host { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 1883;
        public string TopicFilter { get; set; } = "building/+/sensors/#";
        public string ActuatorTopicFilter { get; set; } = "building/+/actuators/#";
        public string EventsTopicFilter { get; set; } = "building/+/events/#";
        public string SimulatorTopicFilter { get; set; } = "building/+/simulator/#";
    }
}
