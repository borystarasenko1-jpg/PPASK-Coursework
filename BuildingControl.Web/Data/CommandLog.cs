namespace BuildingControl.Web.Data
{
    // Журнал дій користувачів і команд керування
    public class CommandLog
    {
        public int Id { get; set; }
        public Guid CommandId { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string Target { get; set; } = string.Empty;     // heating, ventilation, lighting, scenario, limits
        public string Command { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
        public DateTimeOffset IssuedAtUtc { get; set; }
        public string Status { get; set; } = string.Empty;     // Sent, Done, Rejected, Error, Saved
        public string StatusMessage { get; set; } = string.Empty;
        public DateTimeOffset? AckAtUtc { get; set; }
    }
}
