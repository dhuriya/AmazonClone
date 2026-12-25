using AmazonClone.Shared.Responses;
using AmzonClone.Web.Models.Address;
using AmzonClone.Web.Models.Cart;
using AmzonClone.Web.Models.Checkout;
using AmzonClone.Web.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace AmzonClone.Web.Controllers
{
    public class CheckoutController : Controller
    {
        private readonly IApiClient _apiClient;
        private const string CouponKey = "CheckoutCouponCode";

        public CheckoutController(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        [HttpGet]
        public async Task<IActionResult> Index(int? selectedAddressId)
        {
            if (!HasCustomerSession())
                return RedirectToLogin();
            try
            {
                var cartResponse = await _apiClient.GetAsync<ApiResponse<CartViewModel>>("Cart");
                var addressResponse = await _apiClient.GetAsync<ApiResponse<List<AddressViewModel>>>("Address");
                var cart = cartResponse?.Data ?? new CartViewModel();
                if (!cart.Items.Any())
                    return RedirectToAction("Index", "Cart");
                var addresses = addressResponse?.Data ?? new();
                var model = new CheckoutViewModel
                {
                    Cart = cart,
                    Addresses = addresses,
                    SelectedAddressId = addresses.FirstOrDefault(a => a.Id == selectedAddressId)?.Id ?? addresses.FirstOrDefault(a => a.IsDefault)?.Id
                        ?? addresses.FirstOrDefault()?.Id ?? 0
                };
                var code = HttpContext.Session.GetString(CouponKey);
                if (!string.IsNullOrWhiteSpace(code))
                {
                    try
                    {
                        model.AppliedCoupon = await GetCouponPreviewAsync(code);
                    }
                    catch (HttpRequestException)
                    {
                        HttpContext.Session.Remove(CouponKey);
                        TempData["CouponError"] = "The coupon is no longer available. Please apply it again.";
                    }
                }

                return View(model);
            }
            catch (HttpRequestException)
            {
                ViewBag.CheckoutError = "Could not load checkout details.";
                return View(new CheckoutViewModel());
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApplyCoupon(string? couponCode, int? selectedAddressId)
        {
            if (!HasCustomerSession())
                return RedirectToLogin();
            if (string.IsNullOrWhiteSpace(couponCode))
            {
                TempData["CouponError"] = "Enter a coupon code.";
                return RedirectToAction(nameof(Index), new { selectedAddressId });
            }
            try
            {
                var preview = await GetCouponPreviewAsync(couponCode);
                if (preview is null)
                {
                    TempData["CouponError"] = "Could not apply the coupon.";
                }
                else
                {
                    HttpContext.Session.SetString(CouponKey, preview.Code);
                    TempData["CouponSuccess"] = "Coupon applied successfully.";
                }
            }
            catch (HttpRequestException)
            {
                TempData["CouponError"] = "Coupon could not be applied. Check its validity and minimum order amount.";
            }
            return RedirectToAction(nameof(Index), new { selectedAddressId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RemoveCoupon(int? selectedAddressId)
        {
            if (!HasCustomerSession())
                return RedirectToLogin();
            HttpContext.Session.Remove(CouponKey);
            TempData["CouponSuccess"] = "Coupon removed.";
            return RedirectToAction(nameof(Index), new { selectedAddressId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder(CheckoutViewModel model)
        {
            if (!HasCustomerSession())
                return RedirectToLogin();

            if (model.SelectedAddressId <= 0)
            {
                TempData["CheckoutError"] = "Select a delivery address.";
                return RedirectToAction(nameof(Index));
            }
            try
            {
                var request = new PlaceOrderRequest
                {
                    AddressId = model.SelectedAddressId,
                    PaymentMethod = "COD",
                    CouponCode = HttpContext.Session.GetString(CouponKey)
                };

                var response = await _apiClient.PostAsync<PlaceOrderRequest, ApiResponse<OrderConfirmationViewModel>>("Order/checkout", request);
                if (response?.Success == true && response.Data is not null)
                {
                    HttpContext.Session.Remove(CouponKey);
                    return RedirectToAction(nameof(Confirmation), new { id = response.Data.Id });
                }
                TempData["CheckoutError"] = response?.Message ?? "Could not place your order.";
            }
            catch (HttpRequestException)
            {
                TempData["CheckoutError"] = "Could not place the order. Review your cart and coupon details.";
            }
            return RedirectToAction(nameof(Index), new { selectedAddressId = model.SelectedAddressId });
        }
        [HttpGet]
        public async Task<IActionResult> Confirmation(int id)
        {
            if (!HasCustomerSession())
            {
                return RedirectToAction("Login", "Account", new
                {
                    returnUrl = Url.Action(nameof(Confirmation), new { id })
                });
            }
            if (id <= 0)
                return BadRequest();

            try
            {
                var response = await _apiClient.GetAsync<ApiResponse<OrderConfirmationViewModel>>($"Order/{id}");
                return response?.Data is null ? NotFound() : View(response.Data);
            }
            catch (HttpRequestException)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,"Order confirmation is temporarily unavailable.");
            }
        }

        private async Task<CouponPreviewViewModel?> GetCouponPreviewAsync(string code)
        {
            var encodedCode = Uri.EscapeDataString(code.Trim());
            var response = await _apiClient.GetAsync<ApiResponse<CouponPreviewViewModel>>($"Order/coupon-preview?code={encodedCode}");
            return response?.Data;
        }
        private bool HasCustomerSession()
        {
            return !string.IsNullOrWhiteSpace(HttpContext.Session.GetString("CustomerAccessToken"));
        }
        private IActionResult RedirectToLogin()
        {
            return RedirectToAction("Login", "Account", new
            {
                returnUrl = Url.Action(nameof(Index), "Checkout")
            });
        }
    }
}