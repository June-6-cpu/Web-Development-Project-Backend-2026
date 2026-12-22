namespace Talabat.API.Models
{
    public class Restaurant
    {
        // Attributes
        public int RestaurantId { get; set; }

        public int OwnerId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string CuisineCategory { get; set; } = string.Empty;

        public decimal DeliveryFee { get; set; }

        public int EstimatedDeliveryMinutes { get; set; }

        public bool IsActive { get; set; }

        // Relationships
        public User Owner { get; set; } = null!;

        public ICollection<MenuItem> MenuItems { get; set; } = new List<MenuItem>();

        public ICollection<Order> Orders { get; set; } = new List<Order>();

        public ICollection<Review> Reviews { get; set; } = new List<Review>();
    }
}
