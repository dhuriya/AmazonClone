using AmazonClone.Application.Common;
using AmazonClone.Application.Features.Coupons.DTOs;
using AmazonClone.Application.Features.Coupons.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AmazonClone.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CouponController : ControllerBase
    {
        private readonly ICouponService _couponService;
        public CouponController(ICouponService couponService)
        {
            _couponService = couponService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var result = await _couponService.GetAllAsync();
            return Ok(new ApiResponse<List<CouponDto>>
            {
                Success = true,
                Message = "Coupons fetched successfully.",
                Data = result
            });
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var result = await _couponService.GetByIdAsync(id);
            return Ok(new ApiResponse<CouponDto>
            {
                Success = true,
                Message = "Coupon fetched successfully.",
                Data = result
            });
        }

        [HttpPost]
        public async Task<IActionResult> Create(SaveCouponDto dto)
        {
            var result = await _couponService.CreateAsync(dto);
            return Ok(new ApiResponse<CouponDto>
            {
                Success = true,
                Message = "Coupon created successfully.",
                Data = result
            });
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, SaveCouponDto dto)
        {
            var result = await _couponService.UpdateAsync(id, dto);
            return Ok(new ApiResponse<CouponDto>
            {
                Success = true,
                Message = "Coupon updated successfully.",
                Data = result
            });
        }

        [HttpPut("{id:int}/deactivate")]
        public async Task<IActionResult> Deactivate(int id)
        {
            await _couponService.DeactivateAsync(id);
            return Ok(new ApiResponse<object>
            {
                Success = true,
                Message = "Coupon deactivated successfully."
            });
        }
    }
}
