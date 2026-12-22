using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Talabat.API.Data;
using Talabat.API.DTOs;
using Talabat.API.Models;

namespace Talabat.API.Controllers
{
    [ApiController]
    [Route("api/cart")]
    [Authorize(Roles = "Customer")]
    public class CartController : ControllerBase
    {
        private readonly TalabatDbContext _context;

        public CartController(TalabatDbContext context) => _context = context;

        private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        private Task<Cart?> FindCart() => _context.Carts
            .Include(c => c.Restaurant)
            .Include(c => c.Items).ThenInclude(i => i.MenuItem)
            .FirstOrDefaultAsync(c => c.CustomerId == UserId);

        private static CartDto ToDto(Cart? cart)
        {
            if (cart == null || cart.Items.Count == 0)
                return new CartDto(null, null, new(), 0, 0, 0);

            var items = cart.Items
                .OrderBy(i => i.CartItemId)
                .Select(i => new CartItemDto(i.MenuItemId, i.MenuItem.Title,
                    i.MenuItem.Price, i.Quantity, i.MenuItem.Price * i.Quantity))
                .ToList();

            var subtotal = items.Sum(i => i.TotalPrice);
            var fee = cart.Restaurant.DeliveryFee;

            return new CartDto(cart.RestaurantId, cart.Restaurant.Name, items,
                subtotal, fee, subtotal + fee);
        }

        [HttpGet]
        public async Task<IActionResult> Get() => Ok(ToDto(await FindCart()));

        [HttpPost("items")]
        public async Task<IActionResult> Add(AddToCartDto dto)
        {
            var menuItem = await _context.MenuItems
                .Include(m => m.Restaurant)
                .FirstOrDefaultAsync(m => m.MenuItemId == dto.MenuItemId);

            if (menuItem == null)
                return NotFound(new { message = "Menu item not found." });

            if (!menuItem.IsAvailable || !menuItem.Restaurant.IsActive)
                return BadRequest(new { message = "This item is not available." });

            var cart = await FindCart();

            if (cart == null)
            {
                cart = new Cart { CustomerId = UserId, Restaurant = menuItem.Restaurant };
                _context.Carts.Add(cart);
            }
            else if (cart.RestaurantId != menuItem.RestaurantId)
            {
                return Conflict(new { message = "Your cart has items from another restaurant. Clear it first." });
            }

            var item = cart.Items.FirstOrDefault(i => i.MenuItemId == dto.MenuItemId);

            if (item == null)
                cart.Items.Add(new CartItem { MenuItem = menuItem, Quantity = dto.Quantity });
            else if (item.Quantity + dto.Quantity > 100)
                return BadRequest(new { message = "Maximum quantity is 100." });
            else
                item.Quantity += dto.Quantity;

            await _context.SaveChangesAsync();
            return Ok(ToDto(cart));
        }

        [HttpPut("items/{menuItemId}")]
        public async Task<IActionResult> Update(int menuItemId, UpdateCartItemDto dto)
        {
            var cart = await FindCart();
            var item = cart?.Items.FirstOrDefault(i => i.MenuItemId == menuItemId);

            if (item == null)
                return NotFound(new { message = "Item is not in your cart." });

            item.Quantity = dto.Quantity;
            await _context.SaveChangesAsync();
            return Ok(ToDto(cart));
        }

        [HttpDelete("items/{menuItemId}")]
        public async Task<IActionResult> Remove(int menuItemId)
        {
            var cart = await FindCart();
            var item = cart?.Items.FirstOrDefault(i => i.MenuItemId == menuItemId);

            if (item == null)
                return NotFound(new { message = "Item is not in your cart." });

            // Removing the last item deletes the cart, freeing it for another restaurant
            if (cart!.Items.Count == 1)
                _context.Carts.Remove(cart);
            else
                _context.CartItems.Remove(item);

            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete]
        public async Task<IActionResult> Clear()
        {
            var cart = await FindCart();

            if (cart != null)
            {
                _context.Carts.Remove(cart);
                await _context.SaveChangesAsync();
            }

            return NoContent();
        }
    }
}