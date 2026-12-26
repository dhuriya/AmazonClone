namespace AmzonClone.Web.Models.Notifications
{
    public class NotificationViewModel
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedOn { get; set; }
        public bool IsRead { get; set; }

    }
}
