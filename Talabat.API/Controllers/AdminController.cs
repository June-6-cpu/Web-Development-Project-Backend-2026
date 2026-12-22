using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Talabat.API.Data;

namespace Talabat.API.Controllers
{
    [ApiController]
    [Route("api/admin")]
    [Authorize(Roles = "Admin")]
    public class AdminController : ControllerBase
    {
        private readonly TalabatDbContext _context;
        public AdminController(TalabatDbContext context) => _context = context;

        [HttpGet("dashboard")]
        public async Task<IActionResult> GetDashboard()
        {
            var year = DateTime.UtcNow.Year;
            var orders = await _context.Orders.AsNoTracking()
                .Select(o => new { o.Status, o.TotalPrice, o.CreatedAt })
                .ToListAsync();
            var delivered = orders.Where(o => o.Status == "Delivered").ToList();

            var recent = await _context.Orders.AsNoTracking()
                .OrderByDescending(o => o.CreatedAt)
                .Take(5)
                .Select(o => new
                {
                    o.OrderId,
                    Customer = o.Customer.FullName,
                    Restaurant = o.Restaurant.Name,
                    Items = o.OrderItems.Sum(i => i.Quantity),
                    o.TotalPrice,
                    o.Status
                })
                .ToListAsync();

            return Ok(new
            {
                revenue = delivered.Sum(o => o.TotalPrice),
                totalOrders = orders.Count,
                users = await _context.Users.CountAsync(),
                delivered = delivered.Count,
                cancelled = orders.Count(o => o.Status == "Cancelled"),
                monthly = Enumerable.Range(1, 12).Select(m => delivered
                    .Where(o => o.CreatedAt.Year == year && o.CreatedAt.Month == m)
                    .Sum(o => o.TotalPrice)),
                recent
            });
        }
    }
}