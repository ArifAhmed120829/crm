using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using CRM.DataAccess.Data;
using CRM.DataAccess.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers.MobileApi
{
    [ApiController]
    [Route("api/mobile/users")]
    [Produces("application/json")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class MobileUserController : ControllerBase
    {
        private readonly IUserRepository _userRepository;
        private readonly AppDbContext _context;

        public MobileUserController(IUserRepository userRepository, AppDbContext context)
        {
            _userRepository = userRepository;
            _context = context;
        }

        private Guid? GetCompanyId() =>
            Guid.TryParse(User.FindFirst("cid")?.Value, out var id) ? id : null;

        private Guid? GetUserId() =>
            Guid.TryParse(User.FindFirst("uid")?.Value, out var id) ? id : null;

        private string? GetUserRole() => User.FindFirst("role")?.Value;

        /// <summary>Get all users in current company</summary>
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            try
            {
                var companyId = GetCompanyId();
                if (companyId == null) return Unauthorized(new { success = false, message = "Invalid session" });

                var allUsers = await _userRepository.GetByCompanyIdAsync(companyId.Value);

                var filtered = allUsers.Where(u =>
                    string.IsNullOrEmpty(search) ||
                    (u.FullName != null && u.FullName.Contains(search, StringComparison.OrdinalIgnoreCase)) ||
                    (u.ContactEmail != null && u.ContactEmail.Contains(search, StringComparison.OrdinalIgnoreCase))
                ).ToList();

                var total = filtered.Count;
                var data = filtered
                    .OrderByDescending(u => u.DateAdded)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(u => new
                    {
                        u.Id,
                        u.FullName,
                        u.ContactEmail,
                        u.ContactPhone,
                        u.Designation,
                        u.Department,
                        u.Zone,
                        u.Area,
                        role = u.Role.HasValue ? u.Role.Value.ToString() : null,
                        u.Status,
                        u.IsActive
                    })
                    .ToList();

                return Ok(new { success = true, total, page, pageSize, data });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get user by ID</summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            try
            {
                var user = await _userRepository.GetByIdAsync(id);
                if (user == null)
                    return NotFound(new { success = false, message = "User not found" });

                return Ok(new
                {
                    success = true,
                    data = new
                    {
                        user.Id,
                        user.FullName,
                        user.ContactEmail,
                        user.ContactPhone,
                        user.Designation,
                        user.Department,
                        user.Zone,
                        user.Area,
                        role = user.Role?.ToString(),
                        user.Status,
                        user.IsActive,
                        user.DateAdded
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get current logged-in user info</summary>
        [HttpGet("me")]
        public async Task<IActionResult> GetCurrentUser()
        {
            try
            {
                var userId = GetUserId();
                if (userId == null)
                    return Unauthorized(new { success = false, message = "Invalid session" });

                var user = await _userRepository.GetByIdAsync(userId.Value);
                if (user == null)
                    return NotFound(new { success = false, message = "User not found" });

                return Ok(new
                {
                    success = true,
                    data = new
                    {
                        user.Id,
                        user.FullName,
                        user.ContactEmail,
                        user.ContactPhone,
                        user.Designation,
                        user.Department,
                        user.Zone,
                        user.Area,
                        role = GetUserRole(),
                        companyId = GetCompanyId(),
                        user.IsActive
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get current user's role</summary>
        [HttpGet("current-role")]
        public IActionResult GetCurrentRole()
        {
            try
            {
                var role = GetUserRole();
                var userId = GetUserId();
                return Ok(new { success = true, role, userId });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Search users by name or email</summary>
        [HttpGet("search")]
        public async Task<IActionResult> Search([FromQuery] string? query = null)
        {
            try
            {
                var companyId = GetCompanyId();
                var currentUserId = GetUserId();

                if (companyId == null || currentUserId == null)
                    return Unauthorized(new { success = false, message = "Invalid session" });

                var queryLower = query?.ToLower() ?? "";

                var users = await _context.Users
                    .Where(u => u.CompanyId == companyId && u.Id != currentUserId && !u.IsDeleted
                        && (string.IsNullOrEmpty(query)
                            || (u.FullName != null && u.FullName.ToLower().Contains(queryLower))
                            || (u.ContactEmail != null && u.ContactEmail.ToLower().Contains(queryLower))))
                    .Take(50)
                    .Select(u => new { u.Id, u.FullName, u.ContactEmail })
                    .ToListAsync();

                return Ok(new { success = true, data = users });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }
}
