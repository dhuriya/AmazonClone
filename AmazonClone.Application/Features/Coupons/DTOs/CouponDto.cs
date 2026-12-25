using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AmazonClone.Application.Features.Coupons.DTOs
{
    public class CouponDto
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
