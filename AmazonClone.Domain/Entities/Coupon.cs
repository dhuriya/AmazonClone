using AmazonClone.Domain.Common;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AmazonClone.Domain.Entities
{
    public class Coupon : BaseEntity
    {
        public string Code { get; set; } = string.Empty;
        public decimal DiscountPercentage { get; set; }
        public decimal MinimumOrderAmount { get; set; }
        public DateTimeOffset StartsOn { get; set; }
        public DateTimeOffset EndsOn { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
