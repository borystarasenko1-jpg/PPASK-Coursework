using BuildingControl.Web.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BuildingControl.Web.Controllers
{
    [Authorize(Policy = "CanConfigure")]
    public class NotificationsController : Controller
    {
        private readonly NotificationService _notifications;

        public NotificationsController(NotificationService notifications)
        {
            _notifications = notifications;
        }

        public IActionResult Index()
        {
            return View(_notifications.Channels);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Test()
        {
            string text = "Тестове повідомлення SCADA будівлі. Надіслав: "
                + User.Identity?.Name;

            int configured = 0;
            foreach (INotificationChannel channel in _notifications.Channels)
            {
                if (channel.IsConfigured)
                {
                    configured++;
                }
            }

            int delivered = (await _notifications.SendAsync(text)).Total;

            TempData["Message"] = "Доставлено через " + delivered + " з " +
                configured + " налаштованих каналів.";
            return RedirectToAction("Index");
        }
    }
}
