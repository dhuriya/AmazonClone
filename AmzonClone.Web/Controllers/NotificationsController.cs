using AmazonClone.Shared.Responses;
using AmzonClone.Web.Models.Notifications;
using AmzonClone.Web.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace AmzonClone.Web.Controllers
{
    public class NotificationsController : Controller
    {
        private readonly IApiClient _apiClient;
        public NotificationsController(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if (!HasCustomerSession())
                return RedirectToLogin();
            try
            {
                var response = await _apiClient.GetAsync<ApiResponse<NotificationsViewModel>>("Order/notifications");
                return View(response?.Data ?? new NotificationsViewModel());
            }
            catch (HttpRequestException)
            {
                ViewBag.NotificationError = "Could not load notifications.";
                return View(new NotificationsViewModel());
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Read(int id)
        {
            if (!HasCustomerSession())
                return RedirectToLogin();

            if (id <= 0)
                return BadRequest();
            try
            {
                await _apiClient.PutAsync<Dictionary<string, string>, ApiResponse<object>>($"Order/notifications/{id}/read", new());
            }
            catch (HttpRequestException)
            {
                TempData["NotificationError"] = "Could not mark the notification as read.";
            }
            return RedirectToAction(nameof(Index));
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReadAll()
        {
            if (!HasCustomerSession())
                return RedirectToLogin();

            try
            {
                await _apiClient.PutAsync<Dictionary<string, string>, ApiResponse<object>>("Order/notifications/read-all", new());
            }
            catch (HttpRequestException)
            {
                TempData["NotificationError"] = "Could not mark notifications as read.";
            }
            return RedirectToAction(nameof(Index));
        }
        private bool HasCustomerSession()
        {
            return !string.IsNullOrWhiteSpace(HttpContext.Session.GetString("CustomerAccessToken"));
        }
        private IActionResult RedirectToLogin()
        {
            return RedirectToAction("Login", "Account", new
            {
                returnUrl = Url.Action(nameof(Index), "Notifications")
            });
        }
    }
}
