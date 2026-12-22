using System.ComponentModel.DataAnnotations;

namespace Talabat.API.DTOs
{
    public class CheckoutDto
    {
        [Required, StringLength(300, MinimumLength = 5)]
        public string DeliveryAddress { get; set; } = string.Empty;

        // Egyptian mobile number, e.g. 01012345678
        [Required, RegularExpression(@"^01[0125][0-9]{8}$", ErrorMessage = "Invalid phone number.")]
        public string PhoneNumber { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Notes { get; set; }

        [Required, RegularExpression("^CashOnDelivery$", ErrorMessage = "Only CashOnDelivery is supported.")]
        public string PaymentMethod { get; set; } = string.Empty;
    }

    public record CheckoutResponseDto(int OrderId, int RestaurantId, decimal Subtotal,
        decimal DeliveryFee, decimal Total, string Status, string PaymentMethod, DateTime CreatedAt);
}
