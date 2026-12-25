namespace AmzonClone.Web.Models.Checkout
{
    public class CouponPreviewViewModel
    {
        public string Code { get; set; } = string.Empty;
        public decimal SubTotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TotalAmount { get; set; }
    }
}
