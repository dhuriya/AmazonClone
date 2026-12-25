using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AmazonClone.Application.Features.Orders.DTOs
{
    public class DashboardDto
    {
        public int Days { get; set; }
        public decimal DeliveredSales { get; set; }
        public int TotalOrders { get; set; }
        public int ActiveProducts { get; set; }
        public int PurchasingCustomers { get; set; }

        public List<DashboardDayDto> SalesHistory { get; set; } = new();
        public List<DashboardOrderDto> RecentOrders { get; set; } = new();
    }
}
