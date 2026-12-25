namespace AmzonClone.Web.Models.Admin
{
    public class DashboardViewModel
    {
        public int Days { get; set; } = 30;
        public decimal DeliveredSales { get; set; }
        public int TotalOrders { get; set; }
        public int ActiveProducts { get; set; }
        public int PurchasingCustomers { get; set; }

        public List<DashboardDayViewModel> SalesHistory { get; set; } = new();
        public List<DashboardOrderViewModel> RecentOrders { get; set; } = new();
    }
}
