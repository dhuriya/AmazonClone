namespace AmzonClone.Web.Models.Admin
{
    public class CouponAdminViewModel
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public decimal DiscountPercentage { get; set; }
        public decimal MinimumOrderAmount { get; set; }
        public DateTimeOffset StartsOn { get; set; }
        public DateTimeOffset EndsOn { get; set; }
        public bool IsActive { get; set; }
    }
}
