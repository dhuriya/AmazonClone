namespace AmzonClone.Web.Models.Admin
{
    public class CouponPageViewModel
    {
        public CouponFormViewModel Form { get; set; } = new();
        public List<CouponAdminViewModel> Coupons { get; set; } = new();
    }
}
