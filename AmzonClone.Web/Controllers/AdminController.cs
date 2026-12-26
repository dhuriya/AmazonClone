using AmazonClone.Shared.Responses;
using AmzonClone.Web.Models.Admin;
using AmzonClone.Web.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using System.Net.Http.Headers;

namespace AmzonClone.Web.Controllers
{
    public class AdminController : Controller
    {
        private readonly IApiClient _apiClient;
        public AdminController(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }
        [HttpGet]
        public async Task<IActionResult> Index(int days = 30)
        {
            days = days is 7 or 30 or 90 ? days : 30;

            try
            {
                var response = await _apiClient
                    .GetAsync<ApiResponse<DashboardViewModel>>(
                        $"Order/admin/summary?days={days}");

                if (response?.Data is null)
                {
                    ViewBag.DashboardError = "Dashboard data is unavailable.";
                    return View(new DashboardViewModel { Days = days });
                }

                return View(response.Data);
            }
            catch (HttpRequestException)
            {
                ViewBag.DashboardError = "Could not load dashboard data.";
                return View(new DashboardViewModel { Days = days });
            }
        }
        [HttpGet]
        public IActionResult Login()
        {
            return View(new AdminLoginViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(AdminLoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            try
            {
                var response =
                    await _apiClient.PostAsync<AdminLoginRequest, ApiResponse<AdminLoginResponse>>(
                        "Auth/login",
                        new AdminLoginRequest
                        {
                            Email = model.Email,
                            Password = model.Password
                        });

                var login = response?.Data;

                if (login?.IsSuccess != true || string.IsNullOrWhiteSpace(login.Token))
                {
                    ModelState.AddModelError(string.Empty, login?.Message ?? "Login failed.");
                    return View(model);
                }

                if (!login.Roles.Contains("Admin", StringComparer.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError(string.Empty, "This account does not have admin access.");
                    return View(model);
                }

                HttpContext.Session.SetString("AdminAccessToken", login.Token);

                if (!string.IsNullOrWhiteSpace(login.RefreshToken))
                    HttpContext.Session.SetString("AdminRefreshToken", login.RefreshToken);

                return RedirectToAction(nameof(Index));
            }
            catch
            {
                ModelState.AddModelError(string.Empty, "Could not reach the login service.");
                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Logout()
        {
            HttpContext.Session.Remove("AdminAccessToken");
            HttpContext.Session.Remove("AdminRefreshToken");
            return RedirectToAction(nameof(Login));
        }
        public async Task<IActionResult> Categories()
        {
            try
            {
                var response = await _apiClient.GetAsync<ApiResponse<List<CategoryAdminViewModel>>>("Category");
                return View(response?.Data ?? new List<CategoryAdminViewModel>());
            }
            catch(Exception ex)
            {
                ViewBag.ApiError = ex.Message;
                return View(new List<CategoryAdminViewModel>());
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCategory(string name, string? description)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
            {
                TempData["CategoryError"] = "Enter a category name with no more than 100 characters.";
                return RedirectToAction(nameof(Categories));
            }
            try
            {
                var request = new CreateCategoryRequest
                {
                    Name = name.Trim(),
                    Description = description
                };

                var result =
                    await _apiClient.PostAsync<CreateCategoryRequest, ApiResponse<CategoryAdminViewModel>>(
                        "Category", request);

                TempData[result?.Success == true ? "CategorySuccess" : "CategoryError"] =
                    result?.Message ?? "Could not create the category.";
            }
            catch
            {
                TempData["CategoryError"] =
                    "Could not create the category. Please check the API connection.";
            }

            return RedirectToAction(nameof(Categories));
        }
        [HttpGet]
        public async Task<IActionResult> GetCategory(int id)
        {
            try
            {
                var response = await _apiClient.GetAsync<ApiResponse<CategoryAdminViewModel>>($"Category/{id}");
                if(response?.Data == null)
                {
                    return NotFound();
                }
                return Json(response.Data);
            }catch
            {
                return StatusCode(502, new { message = "Could not load the category details." });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCategory(int id,string name,string? description, bool isActive = true)
        {
            if(id <= 0 || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
            {
                TempData["CategoryError"] = "Enter valid category details and try again.";
                return RedirectToAction(nameof(Categories));
            }
            try
            {
                var request = new UpdateCategoryRequest
                {
                    Id = id,
                    Name = name.Trim(),
                    Description = description,
                    IsActive = isActive
                };
                var result = await _apiClient.PutAsync<UpdateCategoryRequest, ApiResponse<CategoryAdminViewModel>>("Category", request);
                TempData[result?.Success == true ? "CategorySuccess" : "CategoryError"] =
                result?.Message ?? "Could not update the category.";
            }
            catch
            {
                TempData["CategoryError"] = "Could not update the category. Please check the API connection.";
            }
            return RedirectToAction(nameof(Categories));
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            if(id<=0)
            {
                TempData["CategoryError"] = "Invalid category.";
                return RedirectToAction(nameof(Categories));
            }
            try
            {
                var deleted = await _apiClient.DeleteAsync($"Category/{id}");
                TempData[deleted ? "CategorySuccess" : "CategoryError"] = deleted ? "Category deleted successfully." : "Could not delete the category.";
            }
            catch
            {
                TempData["CategoryError"] = "Could not delete the category. Please check the API connection.";
            }
            return RedirectToAction(nameof(Categories));
        }
        public async Task<IActionResult> Products()
        {
            try
            {
                var response = await _apiClient.GetAsync<ApiResponse<List<ProductAdminViewModel>>>("Product");
                return View(response?.Data ?? new List<ProductAdminViewModel>());
            }
            catch
            {
                ViewBag.ProductApiError =
                "Could not load products. Please check the API connection.";

                return View(new List<ProductAdminViewModel>());
            }
        }
        [HttpGet]
        public async Task<IActionResult> CreateProduct()
        {
            var model = new ProductCreateViewModel();
            await LoadCategoriesAsync(model);
            return View(model);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateProduct(ProductCreateViewModel model)
        {
            if (model.Image is not null && model.Image.Length > 2 * 1024 * 1024)
            {
                ModelState.AddModelError(nameof(model.Image),"Image size must not exceed 2 MB.");
            }
            if (!ModelState.IsValid)
            {
                await LoadCategoriesAsync(model);
                return View(model);
            }
            try
            {
                using var content = new MultipartFormDataContent();
                content.Add(new StringContent(model.Name.Trim()), "Name");
                content.Add(new StringContent(model.Description.Trim()), "Description");
                content.Add(new StringContent(model.Price.ToString(CultureInfo.InvariantCulture)), "Price");
                content.Add(new StringContent(model.Stock.ToString(CultureInfo.InvariantCulture)), "Stock");
                content.Add(new StringContent(model.CategoryId.ToString(CultureInfo.InvariantCulture)), "CategoryId");
                content.Add(new StringContent(model.IsFeatured.ToString()), "IsFeatured");
                if (model.Image is { Length: > 0 })
                {
                    var imageContent = new StreamContent(model.Image.OpenReadStream());
                    if (MediaTypeHeaderValue.TryParse(model.Image.ContentType, out var contentType))
                    {
                        imageContent.Headers.ContentType = contentType;
                    }
                    content.Add(imageContent,"Image",Path.GetFileName(model.Image.FileName));
                }
                var result = await _apiClient.PostMultipartAsync<ApiResponse<ProductAdminViewModel>>("Product", content);
                if (result?.Success == true)
                {
                    TempData["ProductSuccess"] = "Product created successfully.";
                    return RedirectToAction(nameof(Products));
                }

                ModelState.AddModelError(string.Empty,result?.Message ?? "Could not create the product.");
            }
            catch
            {
                ModelState.AddModelError(string.Empty,"Could not create the product. Check the API connection and image format.");
            }
            await LoadCategoriesAsync(model);
            return View(model);
        }
        private async Task LoadCategoriesAsync(ProductCreateViewModel model)
        {
            var response = await _apiClient.GetAsync<ApiResponse<List<CategoryAdminViewModel>>>("Category");
            model.Categories = response?.Data ?? new List<CategoryAdminViewModel>();
        }
        [HttpGet]
        public async Task<IActionResult> EditProduct(int id)
        {
            var response =
                await _apiClient.GetAsync<ApiResponse<ProductAdminViewModel>>(
                    $"Product/{id}");

            if (response?.Data is null)
                return NotFound();

            var product = response.Data;

            var model = new ProductCreateViewModel
            {
                Id = product.Id,
                Name = product.Name,
                Description = product.Description,
                Price = product.Price,
                Stock = product.Stock,
                CategoryId = product.CategoryId,
                IsFeatured = product.IsFeatured,
                IsActive = product.IsActive,
                ExistingImageUrl = product.ImageUrl
            };

            await LoadCategoriesAsync(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProduct(ProductCreateViewModel model)
        {
            if (model.Id <= 0)
                return NotFound();
            if (model.Image is not null && model.Image.Length > 2 * 1024 * 1024)
            {
                ModelState.AddModelError(nameof(model.Image), "Image size must not exceed 2 MB.");
            }
            if (!ModelState.IsValid)
            {
                await LoadCategoriesAsync(model);
                return View(model);
            }
            try
            {
                using var content = new MultipartFormDataContent();
                content.Add(new StringContent(model.Id.ToString()), "Id");
                content.Add(new StringContent(model.Name.Trim()), "Name");
                content.Add(new StringContent(model.Description.Trim()), "Description");
                content.Add(new StringContent(model.Price.ToString(CultureInfo.InvariantCulture)), "Price");
                content.Add(new StringContent(model.Stock.ToString(CultureInfo.InvariantCulture)), "Stock");
                content.Add(new StringContent(model.CategoryId.ToString(CultureInfo.InvariantCulture)), "CategoryId");
                content.Add(new StringContent(model.IsFeatured.ToString()), "IsFeatured");
                content.Add(new StringContent(model.IsActive.ToString()), "IsActive");

                if (model.Image is { Length: > 0 })
                {
                    var imageContent = new StreamContent(model.Image.OpenReadStream());
                    if (MediaTypeHeaderValue.TryParse(model.Image.ContentType, out var contentType))
                    {
                        imageContent.Headers.ContentType = contentType;
                    }
                    content.Add(imageContent, "Image", Path.GetFileName(model.Image.FileName));
                }
                var result = await _apiClient.PutMultipartAsync<ApiResponse<ProductAdminViewModel>>("Product", content);
                if (result?.Success == true)
                {
                    TempData["ProductSuccess"] = "Product updated successfully.";
                    return RedirectToAction(nameof(Products));
                }
                ModelState.AddModelError(string.Empty, result?.Message ?? "Could not update the product.");
            }
            catch
            {
                ModelState.AddModelError(
                    string.Empty, "Could not update the product. Please try again.");
            }

            await LoadCategoriesAsync(model);
            return View(model);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            if (id <= 0)
            {
                TempData["ProductError"] = "Invalid product.";
                return RedirectToAction(nameof(Products));
            }
            try
            {
                var deleted = await _apiClient.DeleteAsync($"Product/{id}");
                TempData[deleted ? "ProductSuccess" : "ProductError"] = deleted
                        ? "Product deleted successfully."
                        : "Could not delete the product. Check your admin access.";
            }
            catch
            {
                TempData["ProductError"] =
                    "Could not delete the product. Please check the API connection.";
            }
            return RedirectToAction(nameof(Products));
        }
        public async Task<IActionResult> Orders()
        {
            try
            {
                var response = await _apiClient.GetAsync<ApiResponse<List<OrderAdminViewModel>>>("Order/admin");
                return View(response?.Data ?? new List<OrderAdminViewModel>());
            }
            catch
            {
                ViewBag.OrderApiError = "Could not load orders. Please check your admin login and API connection.";
                return View(new List<OrderAdminViewModel>());
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOrderStatus(UpdateOrderStatusRequest model)
        {
            if (!ModelState.IsValid)
            {
                TempData["OrderError"] = "Enter valid order status details.";
                return RedirectToAction(nameof(Orders));
            }

            try
            {
                var response = await _apiClient.PutAsync<
                    UpdateOrderStatusRequest,
                    ApiResponse<object>>(
                    $"Order/{model.OrderId}/status",
                    model);

                TempData[response?.Success == true
                    ? "OrderSuccess"
                    : "OrderError"] =
                    response?.Message ?? "Could not update the order status.";
            }
            catch (HttpRequestException)
            {
                TempData["OrderError"] =
                    "Could not update the order status. Check your admin access and try again.";
            }

            return RedirectToAction(nameof(Orders));
        }
        //--------------------------
        // Coupon
        //---------------------------
        [HttpGet]
        public async Task<IActionResult> Coupons(int? id)
        {
            var model = new CouponPageViewModel
            {
                Form = new CouponFormViewModel
                {
                    StartsOn = DateTime.UtcNow,
                    EndsOn = DateTime.UtcNow.AddDays(30)
                }
            };
            try
            {
                var respons = await _apiClient.GetAsync<ApiResponse<List<CouponAdminViewModel>>>("Coupon");
                model.Coupons = respons?.Data ?? new();
                if (id.HasValue)
                {
                    var coupon = model.Coupons.FirstOrDefault(c => c.Id == id.Value);
                    if (coupon is null)
                        return NotFound();
                    model.Form = new CouponFormViewModel
                    {
                        Id = coupon.Id,
                        Code = coupon.Code,
                        DiscountPercentage = coupon.DiscountPercentage,
                        MinimumOrderAmount = coupon.MinimumOrderAmount,
                        StartsOn = coupon.StartsOn.UtcDateTime,
                        EndsOn = coupon.EndsOn.UtcDateTime,
                        IsActive = coupon.IsActive
                    };
                }
            }
            catch (HttpRequestException)
            {
                ViewBag.CouponLoadError = "Could not load coupons. please try again.";
            }
            return View(model);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveCoupon(CouponFormViewModel form)
        {
            if (!ModelState.IsValid || !form.StartsOn.HasValue || !form.EndsOn.HasValue || form.EndsOn <= form.StartsOn)
            {
                TempData["CouponError"] = "Enter valid coupon details. The end date must follow the start date";
                return RedirectToAction(nameof(Coupons), new { id = form.Id });
            }
            var request = new SaveCouponRequest
            {
                Code = form.Code.Trim().ToUpperInvariant(),
                DiscountPercentage = form.DiscountPercentage,
                MinimumOrderAmount = form.MinimumOrderAmount,
                StartsOn = new DateTimeOffset(DateTime.SpecifyKind(form.StartsOn.Value, DateTimeKind.Utc)),
                EndsOn = new DateTimeOffset(DateTime.SpecifyKind(form.EndsOn.Value, DateTimeKind.Utc)),
                IsActive = form.IsActive
            };
            try
            {
                ApiResponse<CouponAdminViewModel>? response;
                if (form.Id.HasValue && form.Id.Value > 0)
                {
                    response = await _apiClient.PutAsync<SaveCouponRequest, ApiResponse<CouponAdminViewModel>>($"Coupon/{form.Id.Value}", request);
                }
                else
                {
                    response = await _apiClient.PostAsync<SaveCouponRequest, ApiResponse<CouponAdminViewModel>>("Coupon", request);
                }
                TempData[response?.Success == true ? "CouponSuccess" : "CouponError"] = response?.Message ?? "Could not save the coupon.";
            }
            catch (HttpRequestException)
            {
                TempData["CouponError"] = "Could not save the coupon. Check the details and try again.";
            }
            return RedirectToAction(nameof(Coupons));
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeactivateCoupon(int id)
        {
            if (id <= 0)
            {
                TempData["CouponError"] = "Invalid coupon.";
                return RedirectToAction(nameof(Coupons));
            }
            try
            {
                var response = await _apiClient.PutAsync<Dictionary<string, string>, ApiResponse<object>>($"Coupon/{id}/deactivate", new Dictionary<string, string>());
                TempData[response?.Success == true ? "CouponSuccess" : "CouponError"] = response?.Message ?? "Could not deactivate the coupon.";
            }
            catch (HttpRequestException)
            {
                TempData["CouponError"] = "Could not deactivate the coupon.";
            }
            return RedirectToAction(nameof(Coupons));
        }
        [HttpGet]
        public async Task<IActionResult> Inventory(string filter = "all", int threshold = 10, string? search = null)
        {
            threshold = Math.Clamp(threshold, 1, 1000);
            filter = filter is "all" or "low" or "out" ? filter : "all";
            var model = new InventoryViewModel
            {
                Threshold = threshold,
                Filter = filter,
                Search = search
            };
            try
            {
                var response = await _apiClient.GetAsync<ApiResponse<List<ProductAdminViewModel>>>("Product");
                var products = (response?.Data ?? new()).Where(p => p.IsActive).ToList();
                model.TotalProducts = products.Count;
                model.LowStockCount = products.Count(p => p.Stock > 0 && p.Stock <= threshold);
                model.OutOfStockCount = products.Count(p => p.Stock == 0);
                model.Products = products.Where(p => filter == "all" || (filter == "low" && p.Stock > 0 && p.Stock <= threshold) ||
                        (filter == "out" && p.Stock == 0)).Where(p => string.IsNullOrWhiteSpace(search) ||
                        p.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)).OrderBy(p => p.Stock).ThenBy(p => p.Name).ToList();
            }
            catch (HttpRequestException)
            {
                ViewBag.InventoryError = "Could not load inventory. Please try again.";
            }
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Restock(int id, int quantity, string filter = "all",int threshold = 10, string? search = null)
        {
            if (id <= 0 || quantity < 1 || quantity > 100000)
            {
                TempData["InventoryError"] = "Enter a valid stock quantity.";
                return RedirectToAction(nameof(Inventory), new { filter, threshold, search });
            }

            try
            {
                var response = await _apiClient.PutAsync<RestockProductRequest, ApiResponse<object>>($"Product/{id}/restock",
                        new RestockProductRequest { Quantity = quantity });
                TempData[response?.Success == true ? "InventorySuccess" : "InventoryError"] = response?.Message ?? "Could not update stock.";
            }
            catch (HttpRequestException)
            {
                TempData["InventoryError"] = "Could not update stock. Please try again.";
            }

            return RedirectToAction(nameof(Inventory), new { filter, threshold, search });
        }
    }
}
