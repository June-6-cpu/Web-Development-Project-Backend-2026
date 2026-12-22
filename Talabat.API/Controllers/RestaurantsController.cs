using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Talabat.API.Data;
using Talabat.API.DTOs;
using Talabat.API.Models;

namespace Talabat.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class RestaurantsController : ControllerBase
    {
        private readonly TalabatDbContext _context;

        public RestaurantsController(TalabatDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetRestaurants(
            [FromQuery] string? search,
            [FromQuery] string? cuisineCategory,
            [FromQuery] bool? isActive)
        {
            var query = _context.Restaurants.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(r => r.Name.ToLower().Contains(search.ToLower()));

            if (!string.IsNullOrWhiteSpace(cuisineCategory))
                query = query.Where(r => r.CuisineCategory.ToLower() == cuisineCategory.ToLower());

            if (isActive.HasValue)
                query = query.Where(r => r.IsActive == isActive.Value);

            return Ok(await query.Select(r => ToResponse(r)).ToListAsync());
        }

        [Authorize(Roles = "RestaurantOwner,Admin")]
        [HttpGet("my-restaurants")]
        public async Task<IActionResult> GetMyRestaurants()
        {
            var query = _context.Restaurants.AsNoTracking();

            if (!User.IsInRole("Admin"))
            {
                if (!TryGetUserId(out var userId))
                    return Unauthorized();

                query = query.Where(r => r.OwnerId == userId);
            }

            return Ok(await query.Select(r => ToResponse(r)).ToListAsync());
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetRestaurant(int id)
        {
            var restaurant = await _context.Restaurants
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.RestaurantId == id);

            if (restaurant == null)
                return NotFound(new { message = "Restaurant not found." });

            return Ok(ToResponse(restaurant));
        }

        [Authorize(Roles = "RestaurantOwner,Admin")]
        [HttpPost]
        public async Task<IActionResult> CreateRestaurant(
            [FromBody] CreateRestaurantRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Name) ||
                string.IsNullOrWhiteSpace(request.CuisineCategory))
                return BadRequest(new { message = "Restaurant name and cuisine category are required." });

            if (request.DeliveryFee < 0 || request.EstimatedDeliveryMinutes <= 0)
                return BadRequest(new { message = "Delivery fee must be non-negative and estimated delivery time must be greater than zero." });

            if (!TryGetUserId(out var userId))
                return Unauthorized();

            if (User.IsInRole("Admin"))
            {
                if (request.OwnerId == null || !await IsOwner(request.OwnerId.Value))
                    return BadRequest(new { message = "Please choose a restaurant owner." });

                userId = request.OwnerId.Value;
            }

            var restaurant = new Restaurant
            {
                OwnerId = userId,
                Name = request.Name.Trim(),
                CuisineCategory = request.CuisineCategory.Trim(),
                DeliveryFee = request.DeliveryFee,
                EstimatedDeliveryMinutes = request.EstimatedDeliveryMinutes,
                IsActive = request.IsActive
            };

            _context.Restaurants.Add(restaurant);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetRestaurant),
                new { id = restaurant.RestaurantId },
                ToResponse(restaurant));
        }

        [Authorize(Roles = "RestaurantOwner,Admin")]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateRestaurant(
            int id,
            [FromBody] UpdateRestaurantRequest request)
        {
            var restaurant = await _context.Restaurants
                .FirstOrDefaultAsync(r => r.RestaurantId == id);

            if (restaurant == null)
                return NotFound(new { message = "Restaurant not found." });

            if (!CanManage(restaurant))
                return Forbid();

            if (string.IsNullOrWhiteSpace(request.Name) ||
                string.IsNullOrWhiteSpace(request.CuisineCategory))
                return BadRequest(new { message = "Restaurant name and cuisine category are required." });

            if (request.DeliveryFee < 0 || request.EstimatedDeliveryMinutes <= 0)
                return BadRequest(new { message = "Delivery fee must be non-negative and estimated delivery time must be greater than zero." });

            restaurant.Name = request.Name.Trim();
            restaurant.CuisineCategory = request.CuisineCategory.Trim();
            restaurant.DeliveryFee = request.DeliveryFee;
            restaurant.EstimatedDeliveryMinutes = request.EstimatedDeliveryMinutes;
            restaurant.IsActive = request.IsActive;

            await _context.SaveChangesAsync();

            return Ok(ToResponse(restaurant));
        }

        [Authorize(Roles = "RestaurantOwner,Admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteRestaurant(int id)
        {
            var restaurant = await _context.Restaurants
                .FirstOrDefaultAsync(r => r.RestaurantId == id);

            if (restaurant == null)
                return NotFound(new { message = "Restaurant not found." });

            if (!CanManage(restaurant))
                return Forbid();

            restaurant.IsActive = false;
            await _context.SaveChangesAsync();

            return Ok(new { message = "Restaurant deactivated successfully." });
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("{id}/owner/{ownerId}")]
        public async Task<IActionResult> AssignOwner(int id, int ownerId)
        {
            var restaurant = await _context.Restaurants.FindAsync(id);

            if (restaurant == null)
                return NotFound(new { message = "Restaurant not found." });

            if (!await IsOwner(ownerId))
                return BadRequest(new { message = "This user is not a restaurant owner." });

            restaurant.OwnerId = ownerId;
            await _context.SaveChangesAsync();

            return Ok(ToResponse(restaurant));
        }

        private Task<bool> IsOwner(int userId) =>
            _context.Users.AnyAsync(u => u.UserId == userId && u.Role == "RestaurantOwner");

        private bool TryGetUserId(out int userId) =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);

        private bool CanManage(Restaurant restaurant) =>
            User.IsInRole("Admin") ||
            (TryGetUserId(out var userId) && restaurant.OwnerId == userId);

        private static object ToResponse(Restaurant r) => new
        {
            r.RestaurantId,
            r.OwnerId,
            r.Name,
            r.CuisineCategory,
            r.DeliveryFee,
            r.EstimatedDeliveryMinutes,
            r.IsActive
        };
    }
}