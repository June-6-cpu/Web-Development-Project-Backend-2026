using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Talabat.API.Data;
using Talabat.API.DTOs;
using Talabat.API.Services;

namespace Talabat.API.Controllers
{
    [ApiController]
    [Route("api/users")]
    [Authorize]
    public class UsersController : ControllerBase
    {
        private readonly TalabatDbContext _context;
        private readonly AuthService _authService;

        public UsersController(
            TalabatDbContext context,
            AuthService authService)
        {
            _context = context;
            _authService = authService;
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> GetUsers() =>
            Ok(await _context.Users
                .Where(u => u.Role != "Admin")
                .OrderBy(u => u.FullName)
                .Select(u => new { u.UserId, u.FullName, u.Email, u.Role })
                .ToListAsync());

        [Authorize(Roles = "Admin")]
        [HttpPut("{id}/make-owner")]
        public async Task<IActionResult> MakeOwner(int id)
        {
            var user = await _context.Users.FindAsync(id);

            if (user == null || user.Role == "Admin")
                return NotFound(new { message = "User not found." });

            user.Role = "RestaurantOwner";
            await _context.SaveChangesAsync();

            return NoContent();
        }

        [HttpPut("me")]
        public async Task<IActionResult> UpdateProfile(UpdateProfileDto dto)
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out var userId))
                return Unauthorized();

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.UserId == userId);

            if (user == null)
                return NotFound();

            user.FullName = dto.FullName.Trim();
            user.PhoneNumber = dto.PhoneNumber.Trim();

            await _context.SaveChangesAsync();

            return Ok(new UserResponseDto
            {
                Id = user.UserId,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                Role = user.Role
            });
        }

        [HttpPut("me/password")]
        public async Task<IActionResult> ChangePassword(ChangePasswordDto dto)
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out var userId))
                return Unauthorized();

            bool success = await _authService.ChangePasswordAsync(userId, dto);

            if (!success)
            {
                return BadRequest(new
                {
                    message = "Current password is incorrect."
                });
            }

            return NoContent();
        }
    }
}