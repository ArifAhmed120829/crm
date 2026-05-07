using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using CRM.DataAccess.Data;
using CRM.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers.MobileApi
{
    [ApiController]
    [Route("api/mobile/tags")]
    [Produces("application/json")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class MobileTagController : ControllerBase
    {
        private readonly AppDbContext _context;

        public MobileTagController(AppDbContext context)
        {
            _context = context;
        }

        private Guid? GetCompanyId() =>
            Guid.TryParse(User.FindFirst("cid")?.Value, out var id) ? id : null;

        /// <summary>Get all tags for current company</summary>
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            try
            {
                var companyId = GetCompanyId();
                if (companyId == null) return Unauthorized(new { success = false, message = "Invalid session" });

                var tags = await _context.Tags
                    .Where(t => t.CompanyId == companyId && !t.IsDeleted)
                    .OrderByDescending(t => t.DateAdded)
                    .Select(t => new { t.Id, t.Name })
                    .ToListAsync();

                return Ok(new { success = true, data = tags });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Create a new tag</summary>
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] MobileCreateTagRequest dto)
        {
            try
            {
                var companyId = GetCompanyId();
                if (companyId == null) return Unauthorized(new { success = false, message = "Invalid session" });

                var tag = new Tag
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId.Value,
                    Name = dto.Name,
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                };

                _context.Tags.Add(tag);
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Tag created", data = new { tag.Id, tag.Name } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Update a tag</summary>
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] MobileCreateTagRequest dto)
        {
            try
            {
                var companyId = GetCompanyId();
                var tag = await _context.Tags
                    .FirstOrDefaultAsync(t => t.Id == id && t.CompanyId == companyId && !t.IsDeleted);

                if (tag == null)
                    return NotFound(new { success = false, message = "Tag not found" });

                tag.Name = dto.Name;
                tag.DateUpdated = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Tag updated" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Delete a tag</summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                var companyId = GetCompanyId();
                var tag = await _context.Tags
                    .FirstOrDefaultAsync(t => t.Id == id && t.CompanyId == companyId && !t.IsDeleted);

                if (tag == null)
                    return NotFound(new { success = false, message = "Tag not found" });

                tag.IsDeleted = true;
                tag.DateDeleted = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Tag deleted" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }

    public class MobileCreateTagRequest
    {
        public string Name { get; set; } = string.Empty;
    }
}
