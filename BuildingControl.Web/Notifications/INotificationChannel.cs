namespace BuildingControl.Web.Notifications
{
    public interface INotificationChannel
    {
        string Name { get; }

        bool IsConfigured { get; }

        Task<bool> SendAsync(string message);
    }
}
