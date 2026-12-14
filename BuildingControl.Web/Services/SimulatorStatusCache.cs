namespace BuildingControl.Web.Services
{
    // Поточний сценарій симулятора (нормальний або аварійний режим)
    public sealed class SimulatorStatusCache
    {
        public string Scenario { get; private set; } = "Unknown";
        public DateTimeOffset? ChangedAtUtc { get; private set; }

        public void Update(string scenario, DateTimeOffset changedAtUtc)
        {
            Scenario = scenario;
            ChangedAtUtc = changedAtUtc;
        }
    }
}
