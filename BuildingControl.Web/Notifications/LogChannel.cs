namespace BuildingControl.Web.Notifications
{
    public class LogChannel : INotificationChannel
    {
        private readonly ILogger<LogChannel> _logger;

        public LogChannel(ILogger<LogChannel> logger)
        {
            _logger = logger;
        }

        public string Name
        {
            get { return "Журнал"; }
        }

        public bool IsConfigured
        {
            get { return true; }
        }

        public bool IsExternal
        {
            get { return false; }
        }

        public Task<bool> SendAsync(string message)
        {
            _logger.LogWarning("СПОВІЩЕННЯ: {Message}", message);
            return Task.FromResult(true);
        }
    }
}
