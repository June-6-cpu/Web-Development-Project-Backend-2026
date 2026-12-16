using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Talabat.API.Data;
using Talabat.API.DTOs;
using Talabat.API.Models;

namespace Talabat.API.Controllers
{
    [ApiController]
    [Route("api/reviews")]
    public class ReviewsController : ControllerBase
    {
        private readonly TalabatDbContext _context;

        public ReviewsController(TalabatDbContext context)
        {
            _context = context;
        }

        [HttpGet("~/api/restaurants/{id}/reviews")]
        public async Task<IActionResult> GetRestaurantReviews(int id)
        {
            if (!await _context.Restaurants.AnyAsync(r => r.RestaurantId == id))
                return NotFound(new { message = "Restaurant not found." });

            var reviews = await _context.Reviews
                .AsNoTracking()
                .Where(r => r.RestaurantId == id)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new ReviewResponseDto
                {
                    Id = r.ReviewId,
                    RestaurantId = r.RestaurantId,
                    CustomerId = r.CustomerId,
                    CustomerName = r.Customer.FullName,
                    Rating = r.Rating,
                    Comment = r.Comment,
                    CreatedAt = r.CreatedAt
                })
                .ToListAsync();

            var averageRating = reviews.Count == 0
                ? 0
                : Math.Round(reviews.Average(r => r.Rating), 1);

            return Ok(new { averageRating, totalReviews = reviews.Count, reviews });
        }

        [Authorize(Roles = "Customer")]
        [HttpPost]
        public async Task<IActionResult> CreateReview(CreateReviewDto dto)
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized();

            var order = await _context.Orders
                .Include(o => o.Customer)
                .FirstOrDefaultAsync(o => o.OrderId == dto.OrderId);

            if (order == null)
                return NotFound(new { message = "Order not found." });

            if (order.CustomerId != userId)
                return Forbid();

            if (order.RestaurantId != dto.RestaurantId)
                return BadRequest(new { message = "Restaurant does not match the order." });

            if (order.Status != "Delivered")
                return BadRequest(new { message = "You can only review delivered orders." });

            if (await _context.Reviews.AnyAsync(r => r.OrderId == order.OrderId))
                return Conflict(new { message = "This order already has a review." });

            var review = new Review
            {
                OrderId = order.OrderId,
                CustomerId = userId,
                RestaurantId = order.RestaurantId,
                Rating = dto.Rating,
                Comment = dto.Comment.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            _context.Reviews.Add(review);
            await _context.SaveChangesAsync();

            return StatusCode(201, ToDto(review, order.Customer.FullName));
        }

        [Authorize]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateReview(int id, UpdateReviewDto dto)
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized();

            var review = await _context.Reviews
                .Include(r => r.Customer)
                .FirstOrDefaultAsync(r => r.ReviewId == id);

            if (review == null)
                return NotFound(new { message = "Review not found." });

            if (review.CustomerId != userId)
                return Forbid();

            review.Rating = dto.Rating;
            review.Comment = dto.Comment.Trim();
            await _context.SaveChangesAsync();

            return Ok(ToDto(review, review.Customer.FullName));
        }

        [Authorize]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteReview(int id)
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized();

            var review = await _context.Reviews.FirstOrDefaultAsync(r => r.ReviewId == id);

            if (review == null)
                return NotFound(new { message = "Review not found." });

            if (review.CustomerId != userId && !User.IsInRole("Admin"))
                return Forbid();

            _context.Reviews.Remove(review);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool TryGetUserId(out int userId) =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);

        private static ReviewResponseDto ToDto(Review review, string customerName) => new()
        {
            Id = review.ReviewId,
            RestaurantId = review.RestaurantId,
            CustomerId = review.CustomerId,
            CustomerName = customerName,
            Rating = review.Rating,
            Comment = review.Comment,
            CreatedAt = review.CreatedAt
        };
    }
}