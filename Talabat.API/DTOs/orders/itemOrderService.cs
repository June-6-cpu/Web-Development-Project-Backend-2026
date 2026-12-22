namespace Talabat.API.DTOs.orders
{
	public interface IOrderService
	{
		Task<OrderResponseDto> CreateOrderAsync(int customerId, CreateOrderDto dto);
        Task<bool> CancelOrderAsync(int orderId, int customerId);
        Task<bool> UpdateOrderStatusAsync(int orderId, int ownerId, OrderStatus newStatus);
        Task<List<OrderResponseDto>> GetCustomerOrdersAsync(int customerId);
        Task<List<OrderResponseDto>> GetRestaurantOrdersAsync(int restaurantId, int ownerId);

    }
}