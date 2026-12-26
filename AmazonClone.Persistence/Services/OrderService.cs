using AmazonClone.Application.Common.Exceptions;
using AmazonClone.Application.Features.Orders.DTOs;
using AmazonClone.Application.Features.Orders.Interfaces;
using AmazonClone.Domain.Entities;
using AmazonClone.Domain.Enums;
using AmazonClone.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AmazonClone.Persistence.Services
{
    public class OrderService : IOrderService
    {
        private readonly ApplicationDbContext _context;
        public OrderService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<OrderDto> CheckoutAsync(string userId, CreateOrderDto dto)
        {
            if (dto.AddressId <= 0)
            {
                throw new BadRequestException("Select a valid delivery address.");
            }
            if(!string.Equals(dto.PaymentMethod?.Trim(),"COD", StringComparison.OrdinalIgnoreCase))
            {
                throw new BadRequestException("Only Cash on Delivery (COD) is supported for now.");
            }
            var address = await _context.Addresses.AsNoTracking().FirstOrDefaultAsync(a =>
                a.Id == dto.AddressId && a.UserId == userId && !a.IsDeleted);
            if (address is null)
            {
                throw new BadRequestException("Selected address is invalid.");
            }
            var cart = await _context.Carts.Include(c => c.CartItem)
                .ThenInclude(ci => ci.Product).FirstOrDefaultAsync(c =>
                    c.UserId == userId && !c.IsDeleted);

            if (cart == null ||
                !cart.CartItem.Any(ci => !ci.IsDeleted))
            {
                throw new BadRequestException("Cart is empty.");
            }
            var addressParts = new[]
            {
                address.FullName,
                address.PhoneNumber,
                address.AddressLine1,
                address.AddressLine2,
                $"{address.City}, {address.State} {address.PostalCode}",
                address.Country
            };
            var shippingAddress = string.Join(", ",addressParts.Where(part => !string.IsNullOrWhiteSpace(part)));

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var validCartItems = cart.CartItem.Where(ci => !ci.IsDeleted).ToList();
                decimal subTotal = 0;
                var order = new Order
                {
                    UserId = userId,
                    OrderNumber = GenerateOrderNumber(),
                    ShippingAddress = shippingAddress,
                    PaymentMethod = "COD",
                    PaymentStatus = "Pending",
                    Status = OrderStatus.Pending
                };
                order.TrackingHistory.Add(
                new OrderTracking
                {
                    Status = OrderStatus.Pending,
                    Remarks = "Order placed successfully",
                    UpdatedBy = userId
                });
                foreach (var cartItem in validCartItems)
                {
                    var product = cartItem.Product;
                    if (product == null || product.IsDeleted || !product.IsActive)
                    {
                        throw new BadRequestException(
                            $"Product '{cartItem.ProductId}' is no longer available.");
                    }
                    if (cartItem.Quantity <= 0)
                    {
                        throw new BadRequestException(
                            $"Invalid quantity for product '{product.Name}'.");
                    }
                    if (cartItem.Quantity > product.Stock)
                    {
                        throw new BadRequestException(
                            $"Insufficient stock for product '{product.Name}'. " +
                            $"Available stock: {product.Stock}.");
                    }
                    var itemTotal = product.Price * cartItem.Quantity;
                    var orderItem = new OrderItem
                    {
                        ProductId = product.Id,
                        ProductName = product.Name,
                        UnitPrice = product.Price,
                        Quantity = cartItem.Quantity,
                        TaxAmount = 0,
                        DiscountAmount = 0,
                        TotalAmount = itemTotal
                    };
                    order.OrderItems.Add(orderItem);
                    subTotal += itemTotal;
                    // Deduct stock
                    product.Stock -= cartItem.Quantity;
                }
                order.SubTotal = subTotal;
                // For now tax/shipping/discount are zero.
                // Coupon, GST and shipping module will be added later.
                order.TaxAmount = 0;
                order.ShippingAmount = 0;
                order.CouponCode = string.IsNullOrWhiteSpace(dto.CouponCode) ? null : dto.CouponCode.Trim().ToUpperInvariant();
                order.DiscountAmount = order.CouponCode is null ? 0m : await CalculateCouponDiscountAsync(order.CouponCode, subTotal);

                order.TotalAmount = order.SubTotal + order.TaxAmount + order.ShippingAmount
                    - order.DiscountAmount;
                _context.Orders.Add(order);
                // Clear cart after successful order creation
                _context.CartItems.RemoveRange(validCartItems);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return MapToDto(order);
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
        public async Task<List<OrderDto>> GetMyOrdersAsync(string userId)
        {
            var orders = await _context.Orders.AsNoTracking()
                .Include(o => o.OrderItems)
                .Where(o => o.UserId == userId && !o.IsDeleted)
                .OrderByDescending(o => o.CreatedOn)
                .ToListAsync();
            return orders.Select(MapToDto).ToList();
        }
        public async Task<OrderDto?> GetByIdAsync(string userId, int orderId)
        {
            var order = await _context.Orders.AsNoTracking()
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == orderId &&
                    o.UserId == userId && !o.IsDeleted);
            if (order == null)
            {
                return null;
            }
            return MapToDto(order);
        }
        public async Task<bool> CancelOrderAsync(string userId, int orderId)
        {
            var order = await _context.Orders.Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == orderId &&
                    o.UserId == userId && !o.IsDeleted);
            if (order == null)
            {
                return false;
            }
            // Customer can cancel only pending orders for now.
            if (order.Status != OrderStatus.Pending)
            {
                return false;
            }
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                foreach (var item in order.OrderItems)
                {
                    var product = await _context.Products
                        .FirstOrDefaultAsync(p => p.Id == item.ProductId &&
                            !p.IsDeleted);
                    if (product != null)
                    {
                        product.Stock += item.Quantity;
                    }
                }
                order.Status = OrderStatus.Cancelled;
                order.ModifiedOn = DateTime.UtcNow;
                order.TrackingHistory.Add(new OrderTracking
                {
                    OrderId = order.Id,
                    Status = OrderStatus.Cancelled,
                    Remarks = "Order cancelled by customer.",
                    UpdatedBy = userId
                });
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return true;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
        private static string GenerateOrderNumber()
        {
            return $"AMZ-{DateTime.UtcNow:yyyyMMddHHmmssfff}";
        }
        private static OrderDto MapToDto(Order order)
        {
            return new OrderDto
            {
                Id = order.Id,
                OrderNumber = order.OrderNumber,
                SubTotal = order.SubTotal,
                TaxAmount = order.TaxAmount,
                ShippingAmount = order.ShippingAmount,
                DiscountAmount = order.DiscountAmount,
                TotalAmount = order.TotalAmount,
                Status = order.Status.ToString(),
                PaymentMethod = order.PaymentMethod,
                PaymentStatus = order.PaymentStatus,
                CouponCode = order.CouponCode,
                ShippingAddress = order.ShippingAddress,
                CreatedOn = order.CreatedOn,

                Items = order.OrderItems
                    .Select(item => new OrderItemDto
                    {
                        ProductId = item.ProductId,
                        ProductName = item.ProductName,
                        UnitPrice = item.UnitPrice,
                        Quantity = item.Quantity,
                        TaxAmount = item.TaxAmount,
                        DiscountAmount = item.DiscountAmount,
                        TotalAmount = item.TotalAmount
                    })
                    .ToList()
            };
        }
        public async Task<List<OrderTrackingDto>> GetTrackingAsync(string userId, int orderId)
        {
            var order = await _context.Orders.AsNoTracking().
                FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId && !o.IsDeleted);
            if (order == null)
            {
                return new List<OrderTrackingDto>();
            }
            var tracking = await _context.OrderTrackings.AsNoTracking().
                Where(t => t.OrderId == orderId).
                OrderBy(t => t.CreatedOn).Select(t => new OrderTrackingDto
                {
                    Status = t.Status.ToString(),
                    Remarks = t.Remarks,
                    Location = t.Location,
                    UpdatedBy = t.UpdatedBy
                }).ToListAsync();
            return tracking;
        }
        public async Task<bool> UpdateOrderStatusAsync(string userId, int orderId, OrderStatus status, string? remarks, string? location)
        {
            if (!Enum.IsDefined(typeof(OrderStatus), status))
                return false;

            var order = await _context.Orders.Include(o => o.OrderItems).Include(o => o.TrackingHistory)
                .FirstOrDefaultAsync(o => o.Id == orderId && !o.IsDeleted);

            if (order is null || !IsValidStatusTransition(order.Status, status))
            {
                return false;
            }

            // Agar admin order cancel kare, to item stock wapas add karo.
            if (status == OrderStatus.Cancelled)
            {
                foreach (var item in order.OrderItems)
                {
                    var product = await _context.Products
                        .FirstOrDefaultAsync(p =>
                            p.Id == item.ProductId &&
                            !p.IsDeleted);

                    if (product is not null)
                        product.Stock += item.Quantity;
                }
            }

            order.Status = status;
            order.ModifiedOn = DateTime.UtcNow;

            order.TrackingHistory.Add(new OrderTracking
            {
                OrderId = order.Id,
                Status = status,
                Remarks = string.IsNullOrWhiteSpace(remarks)
                    ? $"Order status updated to {status}."
                    : remarks.Trim(),
                Location = string.IsNullOrWhiteSpace(location)
                    ? null
                    : location.Trim(),
                UpdatedBy = userId,
                CreatedOn = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return true;
        }
        public async Task<bool> RequestReturnAsync(string userId, int orderId, string reason)
        {
            var order = await _context.Orders.Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId && !o.IsDeleted);
            if (order == null)
            {
                return false; // Return can only be requested for delivered orders
            }
            if(!IsValidStatusTransition(order.Status,OrderStatus.ReturnRequested))
            {
                return false;
            }
            order.Status = OrderStatus.ReturnRequested;
            order.TrackingHistory.Add(new OrderTracking
            {
                OrderId = orderId,
                Status = OrderStatus.ReturnRequested,
                Remarks = reason,
                UpdatedBy = userId,
                CreatedOn = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();
            return true;
        }
        private bool IsValidStatusTransition(OrderStatus currentStatus, OrderStatus newStatus)
        {
            if (currentStatus == newStatus)
            {
                return false; // No transition if the status is the same
            }
            return newStatus switch
            {
                OrderStatus.Confirmed => currentStatus == OrderStatus.Pending,
                OrderStatus.Packed => currentStatus == OrderStatus.Confirmed,
                OrderStatus.Shipped => currentStatus == OrderStatus.Packed,
                OrderStatus.InTransit => currentStatus == OrderStatus.Shipped,
                OrderStatus.OutForDelivery => currentStatus == OrderStatus.InTransit,
                OrderStatus.Delivered => currentStatus == OrderStatus.OutForDelivery,
                OrderStatus.Cancelled => currentStatus == OrderStatus.Pending ||
                    currentStatus == OrderStatus.Confirmed,
                OrderStatus.ReturnRequested => currentStatus == OrderStatus.Delivered,
                OrderStatus.Returned => currentStatus == OrderStatus.ReturnRequested,
                OrderStatus.RefundRequested => currentStatus == OrderStatus.Cancelled ||
                    currentStatus == OrderStatus.Returned,
                OrderStatus.Refunded => currentStatus == OrderStatus.RefundRequested,
                OrderStatus.ExchangeRequested => currentStatus == OrderStatus.Delivered,
                OrderStatus.Exchanged => currentStatus == OrderStatus.ExchangeRequested, // Cannot transition from Cancelled to any other status
                _ => false, // Allow all other transitions
            };
        }

        public async Task<List<OrderDto>> GetAllOrdersForAdminAsync()
        {
            var orders = await _context.Orders.AsNoTracking().Include(o => o.OrderItems).Where(o => !o.IsDeleted)
                .OrderByDescending(o => o.CreatedOn).ToListAsync();
            return orders.Select(MapToDto).ToList();
        }

        public async Task<CouponPreviewDto> PreviewCouponAsync(string userId, string code)
        {
            var cart = await _context.Carts.AsNoTracking().Include(c => c.CartItem).ThenInclude(item => item.Product).FirstOrDefaultAsync(c => c.UserId == userId && !c.IsDeleted);

            if (cart is null)
                throw new BadRequestException("Your cart is empty.");
            var items = cart.CartItem.Where(item => !item.IsDeleted).ToList();

            if (items.Count == 0)
                throw new BadRequestException("Your cart is empty.");
            decimal subTotal = 0;

            foreach (var item in items)
            {
                if (item.Product is null || item.Product.IsDeleted || !item.Product.IsActive || item.Quantity <= 0)
                {
                    throw new BadRequestException("A cart product is no longer available.");
                }
                subTotal += item.Product.Price * item.Quantity;
            }
            var discount = await CalculateCouponDiscountAsync(code, subTotal);
            return new CouponPreviewDto
            {
                Code = code.Trim().ToUpperInvariant(),
                SubTotal = subTotal,
                DiscountAmount = discount,
                TotalAmount = subTotal - discount
            };
        }

        private async Task<decimal> CalculateCouponDiscountAsync(string code, decimal subTotal)
        {
            if (string.IsNullOrWhiteSpace(code))
                throw new BadRequestException("Enter a coupon code.");
            var normalizedCode = code.Trim().ToUpperInvariant();
            var now = DateTimeOffset.UtcNow;
            var coupon = await _context.Coupons.AsNoTracking().FirstOrDefaultAsync(c => c.Code == normalizedCode && !c.IsDeleted && c.IsActive);
            if (coupon is null || now < coupon.StartsOn || now >= coupon.EndsOn)
            {
                throw new BadRequestException("This coupon is invalid or expired.");
            }
            if (subTotal < coupon.MinimumOrderAmount)
            {
                throw new BadRequestException($"Minimum order amount is ₹{coupon.MinimumOrderAmount:N2}.");
            }

            var discount = decimal.Round(subTotal * coupon.DiscountPercentage / 100m,2,MidpointRounding.AwayFromZero);
            return Math.Min(discount, subTotal);
        }

        public async Task<DashboardDto> GetDashboardAsync(int days)
        {
            days = days is 7 or 30 or 90 ? days : 30;

            var today = DateTime.UtcNow.Date;
            var start = today.AddDays(1 - days);
            var end = today.AddDays(1);

            var orders = _context.Orders.AsNoTracking().Where(o => !o.IsDeleted && o.CreatedOn >= start && o.CreatedOn < end);
            var totalOrders = await orders.CountAsync();
            var customers = await orders.Select(o => o.UserId).Distinct().CountAsync();
            var activeProducts = await _context.Products.CountAsync(p => p.IsActive && !p.IsDeleted);

            var dailySales = await orders.Where(o => o.Status == OrderStatus.Delivered).GroupBy(o => o.CreatedOn.Date)
                .Select(group => new
                {
                    Date = group.Key,
                    Amount = group.Sum(o => o.TotalAmount)
                })
                .ToListAsync();
            var salesByDate = dailySales.ToDictionary(x => x.Date,x => x.Amount);
            var history = Enumerable.Range(0, days)
                .Select(offset =>
                {
                    var date = start.AddDays(offset);
                    return new DashboardDayDto
                    {
                        Date = date,
                        Amount = salesByDate.GetValueOrDefault(date)
                    };
                })
                .ToList();
            var recentOrders = await orders.OrderByDescending(o => o.CreatedOn).ThenByDescending(o => o.Id).Take(5)
                .Select(o => new DashboardOrderDto
                {
                    Id = o.Id,
                    OrderNumber = o.OrderNumber,
                    Status = o.Status.ToString(),
                    TotalAmount = o.TotalAmount,
                    CreatedOn = o.CreatedOn
                })
                .ToListAsync();
            return new DashboardDto
            {
                Days = days,
                DeliveredSales = dailySales.Sum(x => x.Amount),
                TotalOrders = totalOrders,
                ActiveProducts = activeProducts,
                PurchasingCustomers = customers,
                SalesHistory = history,
                RecentOrders = recentOrders
            };
        }
        public async Task<OrderNotificationsDto> GetNotificationsAsync(string userId)
        {
            var query = _context.OrderTrackings.AsNoTracking().Where(t => !t.IsDeleted && !t.Order.IsDeleted && t.Order.UserId == userId);
            var unreadCount = await query.CountAsync(t => t.CustomerReadOn == null);
            var records = await query.OrderByDescending(t => t.CreatedOn).ThenByDescending(t => t.Id).Take(50)
                .Select(t => new
                {
                    t.Id,
                    t.OrderId,
                    t.Order.OrderNumber,
                    t.Status,
                    t.CreatedOn,
                    t.CustomerReadOn
                }).ToListAsync();
            return new OrderNotificationsDto
            {
                UnreadCount = unreadCount,
                Items = records.Select(t => new OrderNotificationDto
                {
                    Id = t.Id,
                    OrderId = t.OrderId,
                    OrderNumber = t.OrderNumber,
                    Status = t.Status.ToString(),
                    CreatedOn = t.CreatedOn,
                    IsRead = t.CustomerReadOn.HasValue
                }).ToList()
            };
        }
        public async Task<bool> ReadNotificationAsync(string userId, int id)
        {
            var now = DateTime.UtcNow;
            var affected = await _context.OrderTrackings.Where(t => t.Id == id &&
                    !t.IsDeleted && !t.Order.IsDeleted && t.Order.UserId == userId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.CustomerReadOn, t => t.CustomerReadOn ?? now));
            return affected == 1;
        }
        public async Task MarkAllNotificationsReadAsync(string userId)
        {
            var now = DateTime.UtcNow;
            await _context.OrderTrackings.Where(t => !t.IsDeleted && !t.Order.IsDeleted && t.Order.UserId == userId && t.CustomerReadOn == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.CustomerReadOn, (DateTime?)now));
        }
    }
}