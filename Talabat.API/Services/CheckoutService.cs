using Microsoft.EntityFrameworkCore;
using Talabat.API.Data;
using Talabat.API.DTOs;
using Talabat.API.DTOs.orders;

namespace Talabat.API.Services
{
    public record CheckoutResult(CheckoutResponseDto? Order, int ErrorStatus = 0, string? Error = null);

    public class CheckoutService
    {
        private readonly TalabatDbContext _context;
        private readonly IOrderService _orderService;

        public CheckoutService(TalabatDbContext context, IOrderService orderService)
        {
            _context = context;
            _orderService = orderService;
        }

        public async Task<CheckoutResult> CheckoutAsync(int customerId, CheckoutDto dto)
        {
            // Order creation and cart clearing succeed or fail together.
            // Returning or throwing before CommitAsync rolls everything back.
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var cart = await _context.Carts
                .AsNoTracking()
                .Include(c => c.Restaurant)
                .Include(c => c.Items).ThenInclude(i => i.MenuItem)
                .FirstOrDefaultAsync(c => c.CustomerId == customerId);

            if (cart == null || cart.Items.Count == 0)
                return new(null, 400, "Your cart is empty.");

            if (!cart.Restaurant.IsActive)
                return new(null, 409, "This restaurant is not accepting orders.");

            var unavailable = cart.Items
                .Where(i => !i.MenuItem.IsAvailable)
                .Select(i => i.MenuItem.Title)
                .ToList();

            if (unavailable.Count > 0)
                return new(null, 409, $"No longer available: {string.Join(", ", unavailable)}.");

            // Claim the cart first, so a double-clicked checkout cannot create two orders.
            // Cart items are removed by the cascade delete.
            var claimed = await _context.Carts
                .Where(c => c.CartId == cart.CartId)
                .ExecuteDeleteAsync();

            if (claimed == 0)
                return new(null, 409, "This cart has already been checked out.");

            // The order service reads prices from the database and saves the order items.
            var order = await _orderService.CreateOrderAsync(customerId, new CreateOrderDto
            {
                RestaurantId = cart.RestaurantId,
                DeliveryAddress = dto.DeliveryAddress.Trim(),
                PhoneNumber = dto.PhoneNumber,
                Notes = dto.Notes?.Trim(),
                PaymentMethod = dto.PaymentMethod,
                Items = cart.Items.Select(i => new CreateOrderItemDto
                {
                    MenuItemId = i.MenuItemId,
                    Quantity = i.Quantity
                }).ToList()
            });

            await transaction.CommitAsync();

            var subtotal = order.Items.Sum(i => i.UnitPrice * i.Quantity);

            return new(new CheckoutResponseDto(order.OrderId, cart.RestaurantId, subtotal,
                order.TotalPrice - subtotal, order.TotalPrice, order.Status,
                dto.PaymentMethod, order.CreatedAt));
        }
    }
}
