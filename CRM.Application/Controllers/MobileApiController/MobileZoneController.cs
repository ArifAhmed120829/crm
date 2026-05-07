using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using CRM.DataAccess.Data;
using CRM.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers.MobileApi
{
    [ApiController]
    [Route("api/mobile/zones")]
    [Produces("application/json")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class MobileZoneController : ControllerBase
    {
        private readonly AppDbContext _context;

        public MobileZoneController(AppDbContext context)
        {
            _context = context;
        }

        private Guid? GetCompanyId() =>
            Guid.TryParse(User.FindFirst("cid")?.Value, out var id) ? id : null;

        /// <summary>Get all zones for current company</summary>
        [HttpGet]
        public async Task<IActionResult> GetZones()
        {
            try
            {
                var companyId = GetCompanyId();
                if (companyId == null) return Unauthorized(new { success = false, message = "Invalid session" });

                var zones = await _context.Zones
                    .Where(z => !z.IsDeleted && z.CompanyId == companyId)
                    .OrderBy(z => z.Name)
                    .Select(z => new { z.Id, z.Name, z.Code })
                    .ToListAsync();

                return Ok(new { success = true, data = zones });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Create a new zone</summary>
        [HttpPost]
        public async Task<IActionResult> CreateZone([FromBody] MobileCreateZoneRequest dto)
        {
            try
            {
                var companyId = GetCompanyId();
                if (companyId == null) return Unauthorized(new { success = false, message = "Invalid session" });

                var zone = new Zone
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId.Value,
                    Name = dto.Name,
                    Code = dto.Code,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow
                };

                _context.Zones.Add(zone);
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Zone created", data = new { zone.Id, zone.Name } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Update a zone</summary>
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateZone(Guid id, [FromBody] MobileCreateZoneRequest dto)
        {
            try
            {
                var companyId = GetCompanyId();
                var zone = await _context.Zones
                    .FirstOrDefaultAsync(z => z.Id == id && z.CompanyId == companyId && !z.IsDeleted);

                if (zone == null)
                    return NotFound(new { success = false, message = "Zone not found" });

                zone.Name = dto.Name;
                zone.Code = dto.Code;
                zone.DateUpdated = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Zone updated" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Delete a zone</summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteZone(Guid id)
        {
            try
            {
                var companyId = GetCompanyId();
                var zone = await _context.Zones
                    .FirstOrDefaultAsync(z => z.Id == id && z.CompanyId == companyId && !z.IsDeleted);

                if (zone == null)
                    return NotFound(new { success = false, message = "Zone not found" });

                zone.IsDeleted = true;
                zone.DateDeleted = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Zone deleted" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get areas for a zone</summary>
        [HttpGet("{id}/areas")]
        public async Task<IActionResult> GetAreas(Guid id)
        {
            try
            {
                var areas = await _context.Areas
                    .Where(a => a.ZoneId == id && !a.IsDeleted)
                    .OrderBy(a => a.Name)
                    .Select(a => new { a.Id, a.Name, a.Code })
                    .ToListAsync();

                return Ok(new { success = true, data = areas });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Create an area under a zone</summary>
        [HttpPost("{id}/areas")]
        public async Task<IActionResult> CreateArea(Guid id, [FromBody] MobileCreateAreaRequest dto)
        {
            try
            {
                var zone = await _context.Zones.FindAsync(id);
                if (zone == null)
                    return NotFound(new { success = false, message = "Zone not found" });

                var area = new Area
                {
                    Id = Guid.NewGuid(),
                    ZoneId = id,
                    Name = dto.Name,
                    Code = dto.Code,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow
                };

                _context.Areas.Add(area);
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Area created", data = new { area.Id, area.Name } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Delete an area</summary>
        [HttpDelete("areas/{areaId}")]
        public async Task<IActionResult> DeleteArea(Guid areaId)
        {
            try
            {
                var area = await _context.Areas.FindAsync(areaId);
                if (area == null)
                    return NotFound(new { success = false, message = "Area not found" });

                area.IsDeleted = true;
                area.DateDeleted = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Area deleted" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }

    public class MobileCreateZoneRequest
    {
        public string Name { get; set; } = string.Empty;
        public string? Code { get; set; }
    }

    public class MobileCreateAreaRequest
    {
        public string Name { get; set; } = string.Empty;
        public string? Code { get; set; }
    }
}
