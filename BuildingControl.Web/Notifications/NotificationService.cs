namespace BuildingControl.Web.Notifications
{
    // Total — усі канали, що прийняли повідомлення; External — лише зовнішні (без внутрішнього логу)
    public sealed record DeliveryResult(int Total, int External);

    public class NotificationService
    {
        private readonly List<INotificationChannel> _channels;

        public NotificationService(IEnumerable<INotificationChannel> channels)
        {
            _channels = new List<INotificationChannel>(channels);
        }

        public IReadOnlyList<INotificationChannel> Channels
        {
            get { return _channels; }
        }

        public async Task<DeliveryResult> SendAsync(string message)
        {
            int delivered = 0;
            int external = 0;

            foreach (INotificationChannel channel in _channels)
            {
                if (!channel.IsConfigured)
                {
                    continue;
                }

                bool ok = await channel.SendAsync(message);
                if (ok)
                {
                    delivered++;
                    if (channel.IsExternal)
                    {
                        external++;
                    }
                }
            }

            return new DeliveryResult(delivered, external);
        }
    }
}
