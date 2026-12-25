using AmazonClone.Application.Features.Coupons.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AmazonClone.Application.Features.Coupons.Interfaces
{
    public interface ICouponService
    {
        Task<List<CouponDto>> GetAllAsync();
        Task<CouponDto> GetByIdAsync(int id);
        Task<CouponDto> CreateAsync(SaveCouponDto dto);
        Task<CouponDto> UpdateAsync(int id, SaveCouponDto dto);
        Task<bool> DeactivateAsync(int id);
    }
}
