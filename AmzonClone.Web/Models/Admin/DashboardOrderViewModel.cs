namespace AmzonClone.Web.Models.Admin
{
    public class DashboardOrderViewModel
    {
        public int Id { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public DateTime CreatedOn { get; set; }
    }
}
