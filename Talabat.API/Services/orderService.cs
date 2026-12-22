using Microsoft.EntityFrameworkCore;
using Talabat.API.Data;
using Talabat.API.Models;
namespace Talabat.API.DTOs.orders
{
    public class OrderService : IOrderService
    {
        private readonly TalabatDbContext _context;//get from dbcontext to get data from db

        public OrderService(TalabatDbContext context)
        {
            _context = context;
        }
        public async Task<OrderResponseDto> CreateOrderAsync(int customerId, CreateOrderDto dto)
        {//take copy from db and save it in _context var
            var cart = await _context.Carts
           .Include(c => c.Items)
           .FirstOrDefaultAsync(c => c.CustomerId == customerId);
            if (cart != null) dto.RestaurantId = cart.RestaurantId;

            var restaurant = await _context.Restaurants.FindAsync(dto.RestaurantId);//await is for waiting db response ... grt resturant
            if (restaurant == null || !restaurant.IsActive)
                throw new Exception("Restaurant not available.");

            if (dto.Items == null || !dto.Items.Any() || dto.Items.Any(i => i.Quantity <= 0))
                throw new Exception("Order must contain items with a positive quantity.");

            var itemIds = dto.Items.Select(i => i.MenuItemId).ToList();
            if (cart != null) _context.Carts.Remove(cart);
            var menuItems = await _context.MenuItems
                .Where(m => itemIds.Contains(m.MenuItemId) && m.RestaurantId == dto.RestaurantId && m.IsAvailable)
                .ToListAsync();

            var orderItems = new List<OrderItem>();
            decimal itemsTotal = 0;

            foreach (var item in dto.Items)
            {
                var menuItem = menuItems.FirstOrDefault(m => m.MenuItemId == item.MenuItemId)
                ?? throw new Exception("One of the items is not available.");
                itemsTotal += menuItem.Price * item.Quantity;

                orderItems.Add(new OrderItem
                {
                    MenuItemId = menuItem.MenuItemId,
                    Quantity = item.Quantity,
                    UnitPrice = menuItem.Price
                });//similar to push back 
            }
            var order = new Order
            {
                CustomerId = customerId,
                RestaurantId = dto.RestaurantId,
                DeliveryAddress = dto.DeliveryAddress,
                OrderItems = orderItems,
                PhoneNumber = dto.PhoneNumber,
                Notes = dto.Notes,
                Status = OrderStatus.Pending.ToString(),
                CreatedAt = DateTime.UtcNow,
                TotalPrice = itemsTotal + restaurant.DeliveryFee,
                PaymentMethod = dto.PaymentMethod,
            };

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();
            return new OrderResponseDto
            {
                OrderId = order.OrderId,
                RestaurantName = restaurant.Name,
                CreatedAt = order.CreatedAt,
                Status = order.Status,
                DeliveryAddress = order.DeliveryAddress,
                TotalPrice = order.TotalPrice,
                Items = orderItems.Select(oi => new OrderItemResponseDto
                {
                    MenuItemTitle = menuItems.First(m => m.MenuItemId == oi.MenuItemId).Title,
                    UnitPrice = oi.UnitPrice,
                    Quantity = oi.Quantity
                }).ToList()
            };


        }
        public async Task<bool> CancelOrderAsync(int orderId, int customerId)
        {
            var order = await _context.Orders
                .FirstOrDefaultAsync(o => o.OrderId == orderId && o.CustomerId == customerId);//make sure the order belongs to the customer

            if (order == null)
                throw new Exception("Order not found.");

            if (order.Status != OrderStatus.Pending.ToString())
                throw new Exception("Order can only be cancelled while Pending.");

            order.Status = OrderStatus.Cancelled.ToString();
            await _context.SaveChangesAsync();
            return true;
        }
        public async Task<bool> UpdateOrderStatusAsync(int orderId, int ownerId, OrderStatus newStatus)
        {
            var order = await _context.Orders
                .Include(o => o.Restaurant)//if this order belongs to this restaurant
                .FirstOrDefaultAsync(o => o.OrderId == orderId);

            if (order == null || order.Restaurant.OwnerId != ownerId)
                throw new Exception("Order not found or unauthorized.");

            if (order.Status == OrderStatus.Cancelled.ToString() || order.Status == OrderStatus.Delivered.ToString())
                throw new Exception("Cannot update a cancelled or delivered order.");

            var allowed = order.Status switch
            {
                nameof(OrderStatus.Pending) => newStatus == OrderStatus.Preparing,
                nameof(OrderStatus.Preparing) => newStatus == OrderStatus.OutForDelivery,
                nameof(OrderStatus.OutForDelivery) => newStatus == OrderStatus.Delivered,
                _ => false
            };
            if (!allowed) throw new Exception("Invalid status change.");

            order.Status = newStatus.ToString();
            await _context.SaveChangesAsync();
            return true;
        }
        public async Task<List<OrderResponseDto>> GetCustomerOrdersAsync(int customerId)//get all orders of this customer ; helps in customer interface
        {
            var orders = await _context.Orders
                .Include(o => o.Restaurant)//get resturant
                .Include(o => o.OrderItems).ThenInclude(oi => oi.MenuItem)//get order items and get menu items of each order item
                .Where(o => o.CustomerId == customerId)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            return orders.Select(o => new OrderResponseDto
            {
                OrderId = o.OrderId,
                RestaurantName = o.Restaurant.Name,
                CreatedAt = o.CreatedAt,
                Status = o.Status,
                DeliveryAddress = o.DeliveryAddress,
                TotalPrice = o.TotalPrice,
                Items = o.OrderItems.Select(oi => new OrderItemResponseDto
                {
                    MenuItemTitle = oi.MenuItem.Title,
                    UnitPrice = oi.UnitPrice,
                    Quantity = oi.Quantity
                }).ToList()
            }).ToList();
        }

        public async Task<List<OrderResponseDto>> GetRestaurantOrdersAsync(int restaurantId, int ownerId)
        {
            var orders = await _context.Orders
                .Include(o => o.Restaurant)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems).ThenInclude(oi => oi.MenuItem)
                .Where(o => o.RestaurantId == restaurantId && o.Restaurant.OwnerId == ownerId)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            return orders.Select(o => new OrderResponseDto
            {
                OrderId = o.OrderId,
                CustomerName = o.Customer.FullName,
                RestaurantName = o.Restaurant.Name,
                CreatedAt = o.CreatedAt,
                Status = o.Status,
                DeliveryAddress = o.DeliveryAddress,
                TotalPrice = o.TotalPrice,
                Items = o.OrderItems.Select(oi => new OrderItemResponseDto
                {
                    MenuItemTitle = oi.MenuItem.Title,
                    UnitPrice = oi.UnitPrice,
                    Quantity = oi.Quantity
                }).ToList()
            }).ToList();
        }

    }
}
