namespace BuildingControl.Web.Notifications
{
    public interface INotificationChannel
    {
        string Name { get; }

        bool IsConfigured { get; }

        // true — повідомлення отримує людина (Telegram); false — лише внутрішній запис у лог
        bool IsExternal { get; }

        Task<bool> SendAsync(string message);
    }
}
