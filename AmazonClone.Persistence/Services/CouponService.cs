using AmazonClone.Application.Common.Exceptions;
using AmazonClone.Application.Features.Coupons.DTOs;
using AmazonClone.Application.Features.Coupons.Interfaces;
using AmazonClone.Domain.Entities;
using AmazonClone.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AmazonClone.Persistence.Services
{
    public class CouponService :ICouponService
    {
        private readonly ApplicationDbContext _context;
        public CouponService(ApplicationDbContext context)
        {
            _context = context;
        }
        public async Task<List<CouponDto>> GetAllAsync()
        {
            var coupons = await _context.Coupons.AsNoTracking().Where(c => !c.IsDeleted).OrderByDescending(c => c.CreatedOn).ToListAsync();
            return coupons.Select(Map).ToList();
        }
        public async Task<CouponDto> GetByIdAsync(int id)
        {
            var coupon = await FindCouponAsync(id);
            return Map(coupon);
        }
        public async Task<CouponDto> CreateAsync(SaveCouponDto dto)
        {
            var code = await ValidateAsync(dto);
            var coupon = new Coupon
            {
                Code = code,
                DiscountPercentage = dto.DiscountPercentage,
                MinimumOrderAmount = dto.MinimumOrderAmount,
                StartsOn = dto.StartsOn.ToUniversalTime(),
                EndsOn = dto.EndsOn.ToUniversalTime(),
                IsActive = dto.IsActive
            };

            _context.Coupons.Add(coupon);
            await _context.SaveChangesAsync();

            return Map(coupon);
        }

        public async Task<CouponDto> UpdateAsync(int id, SaveCouponDto dto)
        {
            var coupon = await FindCouponAsync(id);
            var code = await ValidateAsync(dto, id);
            coupon.Code = code;
            coupon.DiscountPercentage = dto.DiscountPercentage;
            coupon.MinimumOrderAmount = dto.MinimumOrderAmount;
            coupon.StartsOn = dto.StartsOn.ToUniversalTime();
            coupon.EndsOn = dto.EndsOn.ToUniversalTime();
            coupon.IsActive = dto.IsActive;
            coupon.ModifiedOn = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return Map(coupon);
        }
        public async Task<bool> DeactivateAsync(int id)
        {
            var coupon = await FindCouponAsync(id);
            coupon.IsActive = false;
            coupon.ModifiedOn = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return true;
        }

        private async Task<Coupon> FindCouponAsync(int id)
        {
            return await _context.Coupons.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted) ?? throw new NotFoundException("Coupon not found.");
        }
        private async Task<string> ValidateAsync(SaveCouponDto dto, int? existingId = null)
        {
            var code = dto.Code.Trim().ToUpperInvariant();
            if (code.Length < 3 || code.Length > 40 || code.Any(ch => !char.IsLetterOrDigit(ch)))
            {
                throw new BadRequestException("Coupon code must contain 3 to 40 letters or numbers.");
            }

            if (dto.DiscountPercentage <= 0 || dto.DiscountPercentage > 100 || dto.MinimumOrderAmount < 0)
            {
                throw new BadRequestException("Enter a valid discount and minimum order amount.");
            }
            if (dto.EndsOn <= dto.StartsOn)
            {
                throw new BadRequestException("The end date must be after the start date.");
            }

            var duplicate = await _context.Coupons.AnyAsync(c => c.Code == code && c.Id != existingId);
            if (duplicate)
                throw new BadRequestException("Coupon code already exists.");
            return code;
        }

        private static CouponDto Map(Coupon coupon)
        {
            return new CouponDto
            {
                Id = coupon.Id,
                Code = coupon.Code,
                DiscountPercentage = coupon.DiscountPercentage,
                MinimumOrderAmount = coupon.MinimumOrderAmount,
                StartsOn = coupon.StartsOn,
                EndsOn = coupon.EndsOn,
                IsActive = coupon.IsActive
            };
        }
    }
}
