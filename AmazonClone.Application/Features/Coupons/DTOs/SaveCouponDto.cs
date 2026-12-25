using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AmazonClone.Application.Features.Coupons.DTOs
{
    public class SaveCouponDto
    {
        [Required]
        [StringLength(40, MinimumLength = 3)]
        public string Code { get; set; } = string.Empty;

        [Range(typeof(decimal), "0.01", "100")]
        public decimal DiscountPercentage { get; set; }

        [Range(typeof(decimal), "0", "999999999")]
        public decimal MinimumOrderAmount { get; set; }

        public DateTimeOffset StartsOn { get; set; }
        public DateTimeOffset EndsOn { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
