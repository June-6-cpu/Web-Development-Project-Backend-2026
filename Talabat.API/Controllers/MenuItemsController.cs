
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
    [Route("api/menuitems")]
    public class MenuItemsController : ControllerBase
    {
        private readonly TalabatDbContext _context;

        public MenuItemsController(TalabatDbContext context)
        {
            _context = context;
        }

        // GET: api/restaurants/{restaurantId}/menu-items
        [HttpGet("/api/restaurants/{restaurantId}/menu-items")]
        
        // GET: api/restaurants/{restaurantId}/menu-items
        public async Task<IActionResult> GetRestaurantMenuItems(
            int restaurantId,
            [FromQuery] string? search,
            [FromQuery] decimal? minPrice,
            [FromQuery] decimal? maxPrice,
            [FromQuery] bool? isAvailable)
        {
            // Check whether the restaurant exists
            var restaurantExists = await _context.Restaurants
                .AnyAsync(r => r.RestaurantId == restaurantId);

            if (!restaurantExists)
            {
                return NotFound(new
                {
                    message = "Restaurant not found."
                });
            }

            // Validate price range
            if (minPrice.HasValue && maxPrice.HasValue &&
                minPrice.Value > maxPrice.Value)
            {
                return BadRequest(new
                {
                    message = "Minimum price cannot be greater than maximum price."
                });
            }

            // Start with menu items belonging to this restaurant
            var query = _context.MenuItems
                .AsNoTracking()
                .Where(m => m.RestaurantId == restaurantId);

            // Search by menu item title
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(m =>
                    m.Title.ToLower().Contains(search.ToLower()));
            }

            // Filter by minimum price
            if (minPrice.HasValue)
            {
                query = query.Where(m => m.Price >= minPrice.Value);
            }

            // Filter by maximum price
            if (maxPrice.HasValue)
            {
                query = query.Where(m => m.Price <= maxPrice.Value);
            }

            // Filter by availability
            if (isAvailable.HasValue)
            {
                query = query.Where(m => m.IsAvailable == isAvailable.Value);
            }

            var menuItems = await query
                .Select(m => new
                {
                    m.MenuItemId,
                    m.RestaurantId,
                    m.Title,
                    m.Description,
                    m.Price,
                    m.ImageUrl,
                    m.IsAvailable
                })
                .ToListAsync();

            return Ok(menuItems);
        }


        // GET: api/menuitems/{id}
        [HttpGet("{id}")]
        public async Task<IActionResult> GetMenuItem(int id)
        {
            var menuItem = await _context.MenuItems
                .AsNoTracking()
                .Where(m => m.MenuItemId == id)
                .Select(m => new
                {
                    m.MenuItemId,
                    m.RestaurantId,
                    m.Title,
                    m.Description,
                    m.Price,
                    m.ImageUrl,
                    m.IsAvailable
                })
                .FirstOrDefaultAsync();

            if (menuItem == null)
            {
                return NotFound(new
                {
                    message = "Menu item not found."
                });
            }

            return Ok(menuItem);
        }

        // POST: api/restaurants/{restaurantId}/menu-items
        [Authorize(Roles = "RestaurantOwner")]
        [HttpPost("/api/restaurants/{restaurantId}/menu-items")]
        public async Task<IActionResult> CreateMenuItem(
            int restaurantId,
            [FromBody] CreateMenuItemRequest request)
        {
            // Find the restaurant
            var restaurant = await _context.Restaurants
                .FirstOrDefaultAsync(r => r.RestaurantId == restaurantId);

            if (restaurant == null)
            {
                return NotFound(new
                {
                    message = "Restaurant not found."
                });
            }

            // Get the logged-in user's ID from the JWT
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out var ownerId))
            {
                return Unauthorized();
            }

            // Check whether the logged-in user owns this restaurant
            if (restaurant.OwnerId != ownerId)
            {
                return Forbid();
            }

            // Validate menu item details
            if (string.IsNullOrWhiteSpace(request.Title))
            {
                return BadRequest(new
                {
                    message = "Menu item title is required."
                });
            }

            if (request.Price <= 0)
            {
                return BadRequest(new
                {
                    message = "Menu item price must be greater than zero."
                });
            }

            // Create the menu item
            var menuItem = new MenuItem
            {
                RestaurantId = restaurantId,
                Title = request.Title.Trim(),
                Description = request.Description.Trim(),
                Price = request.Price,
                ImageUrl = request.ImageUrl.Trim(),
                IsAvailable = request.IsAvailable
            };

            _context.MenuItems.Add(menuItem);

            await _context.SaveChangesAsync();

            // Return the newly created menu item
            return CreatedAtAction(
                nameof(GetMenuItem),
                new { id = menuItem.MenuItemId },
                new
                {
                    menuItem.MenuItemId,
                    menuItem.RestaurantId,
                    menuItem.Title,
                    menuItem.Description,
                    menuItem.Price,
                    menuItem.ImageUrl,
                    menuItem.IsAvailable
                });
        }

            // PUT: api/menuitems/{id}

            [Authorize(Roles = "RestaurantOwner")]
            [HttpPut("{id}")]
            public async Task<IActionResult> UpdateMenuItem(
                int id,
                [FromBody] UpdateMenuItemRequest request)
            {
                // Find the menu item
                var menuItem = await _context.MenuItems
                    .FirstOrDefaultAsync(m => m.MenuItemId == id);

                if (menuItem == null)
                {
                    return NotFound(new
                    {
                        message = "Menu item not found."
                    });
                }
                // Find the restaurant that owns this menu item
                var restaurant = await _context.Restaurants
                    .FirstOrDefaultAsync(r => r.RestaurantId == menuItem.RestaurantId);

                if (restaurant == null)
                {
                    return NotFound(new
                    {
                        message = "Restaurant not found."
                    });
                }

                // Get the logged-in user's ID from the JWT
                var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

                if (!int.TryParse(userIdValue, out var ownerId))
                {
                    return Unauthorized();
                }

                // Check whether the logged-in user owns this restaurant
                if (restaurant.OwnerId != ownerId)
                {
                    return Forbid();
                }

                // Validate required fields
                if (string.IsNullOrWhiteSpace(request.Title))
                {
                    return BadRequest(new
                    {
                        message = "Menu item title is required."
                    });
                }

                if (request.Price <= 0)
                {
                    return BadRequest(new
                    {
                        message = "Menu item price must be greater than zero."
                    });
                }

                // Update menu item information
                menuItem.Title = request.Title.Trim();
                menuItem.Description = request.Description.Trim();
                menuItem.Price = request.Price;
                menuItem.ImageUrl = request.ImageUrl.Trim();
                menuItem.IsAvailable = request.IsAvailable;

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    menuItem.MenuItemId,
                    menuItem.RestaurantId,
                    menuItem.Title,
                    menuItem.Description,
                    menuItem.Price,
                    menuItem.ImageUrl,
                    menuItem.IsAvailable
                });
            }

    // DELETE: api/menuitems/{id}

    [Authorize(Roles = "RestaurantOwner")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteMenuItem(int id)
    {
        // Find the menu item
        var menuItem = await _context.MenuItems
            .FirstOrDefaultAsync(m => m.MenuItemId == id);

        if (menuItem == null)
        {
            return NotFound(new
            {
                message = "Menu item not found."
            });
        }
        // Find the restaurant that owns this menu item
        var restaurant = await _context.Restaurants
            .FirstOrDefaultAsync(r => r.RestaurantId == menuItem.RestaurantId);

        if (restaurant == null)
        {
            return NotFound(new
            {
                message = "Restaurant not found."
            });
        }

        // Get the logged-in user's ID from the JWT
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(userIdValue, out var ownerId))
        {
            return Unauthorized();
        }

        // Check whether the logged-in user owns this restaurant
        if (restaurant.OwnerId != ownerId)
        {
            return Forbid();
        }

        // Delete the menu item
        _context.MenuItems.Remove(menuItem);

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Menu item deleted successfully."
        });
    }



    }
}
