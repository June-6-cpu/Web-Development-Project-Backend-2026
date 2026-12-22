namespace Talabat.API.DTOs.orders
{
    public class CreateOrderDto
    {
        public int RestaurantId { get; set; }
        public string DeliveryAddress { get; set; } = string.Empty;
        public List<CreateOrderItemDto> Items { get; set; } = new();

        public string PhoneNumber { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public string PaymentMethod { get; set; } = "CashOnDelivery";
    }

    public class CreateOrderItemDto
    {
        public int MenuItemId { get; set; }
        public int Quantity { get; set; }
    }
}