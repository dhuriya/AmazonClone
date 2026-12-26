namespace AmzonClone.Web.Models.Admin
{
    public class InventoryViewModel
    {
        public List<ProductAdminViewModel> Products { get; set; } = new();
        public int LowStockCount { get; set; }
        public int OutOfStockCount { get; set; }
        public int TotalProducts { get; set; }
        public int Threshold { get; set; } = 10;
        public string Filter { get; set; } = "all";
        public string? Search { get; set; }

    }
}
