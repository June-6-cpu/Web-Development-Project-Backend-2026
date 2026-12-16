
namespace Talabat.API.DTOs
{
    public class CreateRestaurantRequest
    {
        public int OwnerId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string CuisineCategory { get; set; } = string.Empty;

        public decimal DeliveryFee { get; set; }

        public int EstimatedDeliveryMinutes { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
