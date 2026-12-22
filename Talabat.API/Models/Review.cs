namespace Talabat.API.Models
{
    public class Review
    {
        // Attributes
        public int ReviewId { get; set; }

        public int OrderId { get; set; }

        public int CustomerId { get; set; }

        public int RestaurantId { get; set; }

        public int Rating { get; set; }

        public DateTime CreatedAt { get; set; }

        public string Comment { get; set; } = string.Empty;

        // Relationships
        public User Customer { get; set; } = null!;

        public Restaurant Restaurant { get; set; } = null!;

        public Order Order { get; set; } = null!;
    }
}
