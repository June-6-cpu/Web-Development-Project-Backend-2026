using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Talabat.API.Data;
using Talabat.API.Models;

namespace Talabat.API.Controllers
{
        public record CreateReviewRequest(int Rating, string Comment, int? OrderId = null);

    [ApiController]
    [Route("api/restaurants/{restaurantId}/reviews")]
    public class ReviewsController : ControllerBase
    {
        private readonly TalabatDbContext _context;

        public ReviewsController(TalabatDbContext context) => _context = context;

        private int? CurrentUserId =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

        private static bool IsValid(CreateReviewRequest r) =>
            r.Rating >= 1 && r.Rating <= 5 && !string.IsNullOrWhiteSpace(r.Comment);

        [HttpGet]
        public async Task<IActionResult> GetReviews(int restaurantId)
        {
            var userId = CurrentUserId ?? 0;

            var reviews = await _context.Reviews
                .Where(r => r.RestaurantId == restaurantId)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new { id = r.ReviewId, name = r.Customer.FullName, r.Rating, r.Comment, date = r.CreatedAt, isMine = r.CustomerId == userId })
                .ToListAsync();

            return Ok(reviews);
        }

        [Authorize]
        [HttpPost]
        public async Task<IActionResult> CreateReview(int restaurantId, CreateReviewRequest request)
        {
            if (CurrentUserId is not int customerId) return Unauthorized();
            if (!IsValid(request)) return BadRequest(new { message = "Add a rating from 1 to 5 and a comment." });

            var order = await _context.Orders
    .FirstOrDefaultAsync(o => o.CustomerId == customerId
        && o.RestaurantId == restaurantId
        && o.Status == "Delivered"
        && o.Review == null
        && (request.OrderId == null || o.OrderId == request.OrderId));

if (order == null)
    return BadRequest(new { message = "You can only review a delivered order once." });
            var review = new Review
            {
                OrderId = order.OrderId,
                CustomerId = customerId,
                RestaurantId = restaurantId,
                Rating = request.Rating,
                Comment = request.Comment.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            _context.Reviews.Add(review);
            await _context.SaveChangesAsync();

            var user = await _context.Users.FindAsync(customerId);

            return Ok(new { id = review.ReviewId, name = user!.FullName, review.Rating, review.Comment, date = review.CreatedAt, isMine = true });
        }

        [Authorize]
        [HttpPut("{reviewId}")]
        public async Task<IActionResult> UpdateReview(int restaurantId, int reviewId, CreateReviewRequest request)
        {
            var review = await _context.Reviews
                .FirstOrDefaultAsync(r => r.ReviewId == reviewId && r.RestaurantId == restaurantId);

            if (review == null) return NotFound(new { message = "Review not found." });
            if (review.CustomerId != CurrentUserId) return Forbid();
            if (!IsValid(request)) return BadRequest(new { message = "Add a rating from 1 to 5 and a comment." });

            review.Rating = request.Rating;
            review.Comment = request.Comment.Trim();
            await _context.SaveChangesAsync();

            return NoContent();
        }

        [Authorize]
        [HttpDelete("{reviewId}")]
        public async Task<IActionResult> DeleteReview(int restaurantId, int reviewId)
        {
            var review = await _context.Reviews
                .FirstOrDefaultAsync(r => r.ReviewId == reviewId && r.RestaurantId == restaurantId);

            if (review == null) return NotFound(new { message = "Review not found." });
            if (review.CustomerId != CurrentUserId) return Forbid();

            _context.Reviews.Remove(review);
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}