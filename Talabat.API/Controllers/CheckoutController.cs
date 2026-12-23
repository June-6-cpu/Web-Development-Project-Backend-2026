using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Talabat.API.DTOs;
using Talabat.API.Services;

namespace Talabat.API.Controllers
{
    [ApiController]
    [Route("api/checkout")]
    [Authorize(Roles = "Customer")]
    public class CheckoutController : ControllerBase
    {
        private readonly CheckoutService _checkoutService;

        public CheckoutController(CheckoutService checkoutService) => _checkoutService = checkoutService;

        [HttpPost]
        public async Task<IActionResult> Checkout(CheckoutDto dto)
        {
            var customerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var result = await _checkoutService.CheckoutAsync(customerId, dto);

            return result.Order != null
                ? StatusCode(201, result.Order)
                : StatusCode(result.ErrorStatus, new { message = result.Error });
        }
    }
}
