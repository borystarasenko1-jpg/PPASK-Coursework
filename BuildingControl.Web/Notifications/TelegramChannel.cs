using Microsoft.Extensions.Options;

namespace BuildingControl.Web.Notifications
{
    public class TelegramChannel : INotificationChannel
    {
        private readonly IHttpClientFactory _factory;
        private readonly TelegramOptions _options;
        private readonly ILogger<TelegramChannel> _logger;

        public TelegramChannel(IHttpClientFactory factory,
            IOptions<TelegramOptions> options,
            ILogger<TelegramChannel> logger)
        {
            _factory = factory;
            _options = options.Value;
            _logger = logger;
        }

        public string Name
        {
            get { return "Telegram"; }
        }

        public bool IsConfigured
        {
            get
            {
                return _options.Enabled
                    && !string.IsNullOrWhiteSpace(_options.BotToken)
                    && !string.IsNullOrWhiteSpace(_options.ChatId);
            }
        }

        public bool IsExternal
        {
            get { return true; }
        }

        public async Task<bool> SendAsync(string message)
        {
            if (!IsConfigured)
            {
                return false;
            }

            // Токен є частиною адреси, тому url ніколи не виводиться в лог
            string url = "https://api.telegram.org/bot"
                + _options.BotToken + "/sendMessage";

            Dictionary<string, string> fields = new Dictionary<string, string>();
            fields["chat_id"] = _options.ChatId;
            fields["text"] = message;
            FormUrlEncodedContent content = new FormUrlEncodedContent(fields);

            try
            {
                HttpClient client = _factory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(10);
                HttpResponseMessage response = await client.PostAsync(url, content);

                if (response.IsSuccessStatusCode)
                {
                    return true;
                }

                string body = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Telegram відхилив повідомлення: {Status} {Body}",
                    (int)response.StatusCode, body);
                return false;
            }
            catch (Exception ex)
            {
                // Повідомлення винятку HttpClient може містити адресу з токеном, тому виводимо лише тип
                _logger.LogWarning("Telegram недоступний: {Type}", ex.GetType().Name);
                return false;
            }
        }
    }
}
