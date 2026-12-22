using System.ComponentModel.DataAnnotations;

namespace Talabat.API.DTOs
{
    public class AddToCartDto
    {
        public int MenuItemId { get; set; }
        [Range(1, 100)] public int Quantity { get; set; }
    }

    public class UpdateCartItemDto
    {
        [Range(1, 100)] public int Quantity { get; set; }
    }

    public record CartItemDto(int MenuItemId, string Name, decimal UnitPrice, int Quantity, decimal TotalPrice);

    public record CartDto(int? RestaurantId, string? RestaurantName, List<CartItemDto> Items,
        decimal Subtotal, decimal DeliveryFee, decimal Total);
}