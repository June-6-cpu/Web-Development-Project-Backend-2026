namespace Talabat.API.Models
{
    public class OrderItem
    {
        // Attributes
        public int OrderItemId { get; set; }

        public int OrderId { get; set; }

        public int MenuItemId { get; set; }

        public decimal UnitPrice { get; set; }

        public int Quantity { get; set; }

        // Relationships
        public Order Order { get; set; } = null!;

        public MenuItem MenuItem { get; set; } = null!;
    }
}
