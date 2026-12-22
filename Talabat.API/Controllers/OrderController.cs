using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Talabat.API.DTOs.orders
{
    [ApiController]
    [Route("api/orders")]
    [Authorize]
    public class OrdersController : ControllerBase
    {
        private readonly IOrderService _orderService;

        public OrdersController(IOrderService orderService)
        {
            _orderService = orderService;
        }

        private int UserId =>
            int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        [HttpPost]
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> CreateOrder([FromBody] CreateOrderDto dto)
        {
            try
            {
                return Ok(await _orderService.CreateOrderAsync(UserId, dto));
            }
            catch (Exception ex) when (ex.GetType() == typeof(Exception))
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("my-orders")]
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> GetMyOrders()
        {
            return Ok(await _orderService.GetCustomerOrdersAsync(UserId));
        }

        [HttpPut("{id}/cancel")]
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> CancelOrder(int id)
        {
            try
            {
                await _orderService.CancelOrderAsync(id, UserId);
                return Ok(new { message = "Order cancelled successfully." });
            }
            catch (Exception ex) when (ex.GetType() == typeof(Exception))
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("restaurant/{restaurantId}")]
        [Authorize(Roles = "RestaurantOwner")]
        public async Task<IActionResult> GetRestaurantOrders(int restaurantId)
        {
            return Ok(await _orderService.GetRestaurantOrdersAsync(restaurantId, UserId));
        }

        [HttpPut("{id}/status")]
        [Authorize(Roles = "RestaurantOwner")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateOrderStatusDto dto)
        {
            try
            {
                await _orderService.UpdateOrderStatusAsync(id, UserId, dto.NewStatus);
                return Ok(new { message = "Order status updated successfully." });
            }
            catch (Exception ex) when (ex.GetType() == typeof(Exception))
            {
                return BadRequest(new { message = ex.Message });
            }
        }
    }
}