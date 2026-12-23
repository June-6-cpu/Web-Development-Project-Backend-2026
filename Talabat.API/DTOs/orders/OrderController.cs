//here were endpoints are created to link the frontend with the backend and to get data from the database
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Talabat.API.DTOs.orders
{
    [ApiController]//api returns json data by default
    [Route("api/[controller]")]
    [Authorize]//just with JWT token can access this controller
    public class OrdersController : ControllerBase
    {
        private readonly IOrderService _orderService;

        public OrdersController(IOrderService orderService)
        {
            _orderService = orderService;
        }
        //endpoints
    [HttpPost]//post request to create order
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> CreateOrder([FromBody] CreateOrderDto dto)
        {
            var customerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var result = await _orderService.CreateOrderAsync(customerId, dto);
            return Ok(result);
        }
        [HttpGet("my-orders")]
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> GetMyOrders()
        {
            var customerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var orders = await _orderService.GetCustomerOrdersAsync(customerId);
            return Ok(orders);
        }
        [HttpPut("{id}/cancel")]
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> CancelOrder(int id)
        {
            var customerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            await _orderService.CancelOrderAsync(id, customerId);
            return Ok(new { message = "Order cancelled successfully." });
        }
        [HttpGet("restaurant/{restaurantId}")]
        [Authorize(Roles = "RestaurantOwner")]
        public async Task<IActionResult> GetRestaurantOrders(int restaurantId)
        {
            var ownerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var orders = await _orderService.GetRestaurantOrdersAsync(restaurantId, ownerId);
            return Ok(orders);
        }


        [HttpPut("{id}/status")]
        [Authorize(Roles = "RestaurantOwner")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateOrderStatusDto dto)
        {
            var ownerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            await _orderService.UpdateOrderStatusAsync(id, ownerId, dto.NewStatus);
            return Ok(new { message = "Order status updated successfully." });
        }


    }
}
