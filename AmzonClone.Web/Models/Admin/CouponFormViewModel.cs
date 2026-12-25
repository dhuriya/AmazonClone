using System.ComponentModel.DataAnnotations;

namespace AmzonClone.Web.Models.Admin
{
    public class CouponFormViewModel
    {
        public int? Id { get; set; }
        [Required]
        [StringLength(40, MinimumLength = 3)]
        public string Code { get; set; } = string.Empty;
        [Range(typeof(decimal), "0.01", "100")]
        public decimal DiscountPercentage { get; set; }
        [Range(typeof(decimal),"0","999999999")]
        public decimal MinimumOrderAmount { get; set; }
        [Required]
        public DateTime? StartsOn { get; set; }
        [Required]
        public DateTime? EndsOn { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
