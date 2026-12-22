namespace Talabat.API.Models
{
    public class Order
    {
        // Attributes
        public int OrderId { get; set; }

        public int CustomerId { get; set; }

        public int RestaurantId { get; set; }

        public DateTime CreatedAt { get; set; }

        public string Status { get; set; } = string.Empty;

        public string DeliveryAddress { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;

        public string? Notes { get; set; }

        public string PaymentMethod { get; set; } = "CashOnDelivery";

        public decimal TotalPrice { get; set; }

        // Relationships
        public User Customer { get; set; } = null!;

        public Restaurant Restaurant { get; set; } = null!;

        public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

        public Review? Review { get; set; }
    }
}
