using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using CRM.DataAccess.Data;
using CRM.Core.Models;
using System.Security.Claims;

namespace CRM.Application.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class UserTableFilterController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ILogger<UserTableFilterController> _logger;

        public UserTableFilterController(AppDbContext context, ILogger<UserTableFilterController> logger)
        {
            _context = context;
            _logger = logger;
        }

        private Guid GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(userIdClaim, out var userId) ? userId : Guid.Empty;
        }

        [HttpGet("{tableIdentifier}")]
        public async Task<IActionResult> GetFilterSettings(string tableIdentifier)
        {
            try
            {
                var userId = GetCurrentUserId();
                if (userId == Guid.Empty)
                {
                    return Unauthorized(new { message = "User not authenticated" });
                }

                var filter = await _context.UserTableFilters
                    .FirstOrDefaultAsync(f => f.UserId == userId && f.TableIdentifier == tableIdentifier);

                if (filter == null)
                {
                    return Ok(new { filterSettings = (string?)null });
                }

                return Ok(new { filterSettings = filter.FilterSettings });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error retrieving filter settings for table {tableIdentifier}");
                return StatusCode(500, new { message = "Error retrieving filter settings" });
            }
        }

        [HttpPost]
        public async Task<IActionResult> SaveFilterSettings([FromBody] SaveFilterRequest request)
        {
            try
            {
                var userId = GetCurrentUserId();
                if (userId == Guid.Empty)
                {
                    return Unauthorized(new { message = "User not authenticated" });
                }

                var existingFilter = await _context.UserTableFilters
                    .FirstOrDefaultAsync(f => f.UserId == userId && f.TableIdentifier == request.TableIdentifier);

                if (existingFilter != null)
                {
                    existingFilter.FilterSettings = request.FilterSettings;
                    existingFilter.DateUpdated = DateTime.UtcNow;
                }
                else
                {
                    var newFilter = new UserTableFilter
                    {
                        Id = Guid.NewGuid(),
                        UserId = userId,
                        TableIdentifier = request.TableIdentifier,
                        FilterSettings = request.FilterSettings,
                        DateAdded = DateTime.UtcNow,
                        DateUpdated = DateTime.UtcNow
                    };
                    _context.UserTableFilters.Add(newFilter);
                }

                await _context.SaveChangesAsync();
                return Ok(new { success = true, message = "Filter settings saved successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error saving filter settings for table {request.TableIdentifier}");
                return StatusCode(500, new { message = "Error saving filter settings" });
            }
        }

        [HttpDelete("{tableIdentifier}")]
        public async Task<IActionResult> DeleteFilterSettings(string tableIdentifier)
        {
            try
            {
                var userId = GetCurrentUserId();
                if (userId == Guid.Empty)
                {
                    return Unauthorized(new { message = "User not authenticated" });
                }

                var filter = await _context.UserTableFilters
                    .FirstOrDefaultAsync(f => f.UserId == userId && f.TableIdentifier == tableIdentifier);

                if (filter != null)
                {
                    _context.UserTableFilters.Remove(filter);
                    await _context.SaveChangesAsync();
                }

                return Ok(new { success = true, message = "Filter settings deleted successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error deleting filter settings for table {tableIdentifier}");
                return StatusCode(500, new { message = "Error deleting filter settings" });
            }
        }
    }

    public class SaveFilterRequest
    {
        public string TableIdentifier { get; set; } = string.Empty;
        public string FilterSettings { get; set; } = string.Empty;
    }
}
