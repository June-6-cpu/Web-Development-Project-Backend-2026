
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Talabat.API.Data;
using Talabat.API.DTOs;
using Talabat.API.Models;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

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
        
        // GET: api/restaurants
        [HttpGet]
        public async Task<IActionResult> GetRestaurants(
            [FromQuery] string? search,
            [FromQuery] string? cuisineCategory,
            [FromQuery] bool? isActive)
        {
            var query = _context.Restaurants
                .AsNoTracking()
                .AsQueryable();

            // Search by restaurant name
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(r =>
                    r.Name.ToLower().Contains(search.ToLower()));
            }

            // Filter by cuisine category
            if (!string.IsNullOrWhiteSpace(cuisineCategory))
            {
                query = query.Where(r =>
                    r.CuisineCategory.ToLower() == cuisineCategory.ToLower());
            }

            // Filter by active status
            if (isActive.HasValue)
            {
                query = query.Where(r => r.IsActive == isActive.Value);
            }

            var restaurants = await query
                .Select(r => new
                {
                    r.RestaurantId,
                    r.OwnerId,
                    r.Name,
                    r.CuisineCategory,
                    r.DeliveryFee,
                    r.EstimatedDeliveryMinutes,
                    r.IsActive
                })
                .ToListAsync();

            return Ok(restaurants);
        }


        // GET: api/restaurants/{id}
        [HttpGet("{id}")]
        public async Task<IActionResult> GetRestaurant(int id)
        {
            var restaurant = await _context.Restaurants
                .AsNoTracking()
                .Where(r => r.RestaurantId == id)
                .Select(r => new
                {
                    r.RestaurantId,
                    r.OwnerId,
                    r.Name,
                    r.CuisineCategory,
                    r.DeliveryFee,
                    r.EstimatedDeliveryMinutes,
                    r.IsActive
                })
                .FirstOrDefaultAsync();

            if (restaurant == null)
            {
                return NotFound(new
                {
                    message = "Restaurant not found."
                });
            }

            return Ok(restaurant);
        }

        // POST: api/restaurants

        [Authorize(Roles = "RestaurantOwner")]
        [HttpPost]
        public async Task<IActionResult> CreateRestaurant(
            [FromBody] CreateRestaurantRequest request)
        {
            // Validate required fields
            if (string.IsNullOrWhiteSpace(request.Name) ||
                string.IsNullOrWhiteSpace(request.CuisineCategory))
            {
                return BadRequest(new
                {
                    message = "Restaurant name and cuisine category are required."
                });
            }

            if (request.DeliveryFee < 0 ||
                request.EstimatedDeliveryMinutes <= 0)
            {
                return BadRequest(new
                {
                    message = "Delivery fee must be non-negative and estimated delivery time must be greater than zero."
                });
            }

                        // Get the owner ID from the authenticated user's JWT
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out var ownerId))
            {
                return Unauthorized();
            }

            // Create the restaurant
            var restaurant = new Restaurant
            {
                OwnerId = ownerId,
                Name = request.Name.Trim(),
                CuisineCategory = request.CuisineCategory.Trim(),
                DeliveryFee = request.DeliveryFee,
                EstimatedDeliveryMinutes = request.EstimatedDeliveryMinutes,
                IsActive = request.IsActive
            };

            _context.Restaurants.Add(restaurant);

            await _context.SaveChangesAsync();

            // Return the newly created restaurant
            return CreatedAtAction(
                nameof(GetRestaurant),
                new { id = restaurant.RestaurantId },
                new
                {
                    restaurant.RestaurantId,
                    restaurant.OwnerId,
                    restaurant.Name,
                    restaurant.CuisineCategory,
                    restaurant.DeliveryFee,
                    restaurant.EstimatedDeliveryMinutes,
                    restaurant.IsActive
                });
        }

        // PUT: api/restaurants/{id}
        [Authorize(Roles = "RestaurantOwner")]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateRestaurant(
            int id,
            [FromBody] UpdateRestaurantRequest request)
        {
            // Find the restaurant
            var restaurant = await _context.Restaurants
                .FirstOrDefaultAsync(r => r.RestaurantId == id);

            if (restaurant == null)
            {
                return NotFound(new
                {
                    message = "Restaurant not found."
                });
            }
            // Check whether the logged-in owner owns this restaurant
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out var ownerId))
            {
                return Unauthorized();
            }

            if (restaurant.OwnerId != ownerId)
            {
                return Forbid();
            }

            // Validate required fields
            if (string.IsNullOrWhiteSpace(request.Name) ||
                string.IsNullOrWhiteSpace(request.CuisineCategory))
            {
                return BadRequest(new
                {
                    message = "Restaurant name and cuisine category are required."
                });
            }

            if (request.DeliveryFee < 0 ||
                request.EstimatedDeliveryMinutes <= 0)
            {
                return BadRequest(new
                {
                    message = "Delivery fee must be non-negative and estimated delivery time must be greater than zero."
                });
            }

            // Update restaurant information
            restaurant.Name = request.Name.Trim();
            restaurant.CuisineCategory = request.CuisineCategory.Trim();
            restaurant.DeliveryFee = request.DeliveryFee;
            restaurant.EstimatedDeliveryMinutes = request.EstimatedDeliveryMinutes;
            restaurant.IsActive = request.IsActive;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                restaurant.RestaurantId,
                restaurant.OwnerId,
                restaurant.Name,
                restaurant.CuisineCategory,
                restaurant.DeliveryFee,
                restaurant.EstimatedDeliveryMinutes,
                restaurant.IsActive
            });
        }

        // DELETE: api/restaurants/{id}
        [Authorize(Roles = "RestaurantOwner")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteRestaurant(int id)
        {
            // Find the restaurant
            var restaurant = await _context.Restaurants
                .FirstOrDefaultAsync(r => r.RestaurantId == id);

            if (restaurant == null)
            {
                return NotFound(new
                {
                    message = "Restaurant not found."
                });
            }
            // Check whether the logged-in owner owns this restaurant
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out var ownerId))
            {
                return Unauthorized();
            }

            if (restaurant.OwnerId != ownerId)
            {
                return Forbid();
            }

            // Soft delete: deactivate the restaurant
            restaurant.IsActive = false;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Restaurant deactivated successfully."
            });
        }



    }
}
