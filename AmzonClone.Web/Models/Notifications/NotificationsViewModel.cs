namespace AmzonClone.Web.Models.Notifications
{
    public class NotificationsViewModel
    {
        public int UnreadCount { get; set; }
        public List<NotificationViewModel> Items { get; set; } = new();
    }
}
