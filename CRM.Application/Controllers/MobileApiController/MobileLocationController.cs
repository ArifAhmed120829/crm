using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers.MobileApi
{
    [ApiController]
    [Route("api/mobile/locations")]
    [Produces("application/json")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class MobileLocationController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public MobileLocationController(AppDbContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

        private Guid? GetCompanyId() =>
            Guid.TryParse(User.FindFirst("cid")?.Value, out var id) ? id : null;

        /// <summary>Get all zones for current company</summary>
        [HttpGet("zones")]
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

        /// <summary>Get areas by zone ID</summary>
        [HttpGet("zones/{zoneId}/areas")]
        public async Task<IActionResult> GetAreasByZone(Guid zoneId, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
        {
            try
            {
                var query = _context.Areas
                    .Where(a => a.ZoneId == zoneId && !a.IsDeleted)
                    .AsQueryable();

                if (!string.IsNullOrEmpty(search))
                    query = query.Where(a => EF.Functions.ILike(a.Name, $"%{search}%"));

                var total = await query.CountAsync();
                var areas = await query
                    .OrderBy(a => a.Name)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(a => new { a.Id, a.Name, a.Code, a.ZoneId })
                    .ToListAsync();

                return Ok(new { success = true, total, data = areas });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get zones from JSON file (Bangladesh data)</summary>
        [HttpGet("zones/json")]
        public async Task<IActionResult> GetZonesFromJson()
        {
            try
            {
                var jsonFilePath = Path.Combine(_environment.WebRootPath, "data", "bangladesh-zones-areas.json");

                if (!System.IO.File.Exists(jsonFilePath))
                    return NotFound(new { success = false, message = "Zone data not found" });

                var jsonContent = await System.IO.File.ReadAllTextAsync(jsonFilePath);
                var options = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var zones = System.Text.Json.JsonSerializer.Deserialize<MobileZoneAreaData>(jsonContent, options);

                var result = zones?.Zones.Select(z => new { name = z.Name, code = z.Code }).ToList();
                return Ok(new { success = true, data = result });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get areas by zone name from JSON file</summary>
        [HttpGet("zones/json/{zoneName}/areas")]
        public async Task<IActionResult> GetAreasByZoneFromJson(string zoneName)
        {
            try
            {
                var jsonFilePath = Path.Combine(_environment.WebRootPath, "data", "bangladesh-zones-areas.json");

                if (!System.IO.File.Exists(jsonFilePath))
                    return NotFound(new { success = false, message = "Zone data not found" });

                var jsonContent = await System.IO.File.ReadAllTextAsync(jsonFilePath);
                var options = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var zones = System.Text.Json.JsonSerializer.Deserialize<MobileZoneAreaData>(jsonContent, options);

                var zone = zones?.Zones.FirstOrDefault(z => z.Name == zoneName);
                if (zone == null)
                    return NotFound(new { success = false, message = "Zone not found" });

                return Ok(new { success = true, data = zone.Areas });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }

    public class MobileZoneAreaData
    {
        [System.Text.Json.Serialization.JsonPropertyName("zones")]
        public List<MobileZoneData> Zones { get; set; } = new();
    }

    public class MobileZoneData
    {
        [System.Text.Json.Serialization.JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [System.Text.Json.Serialization.JsonPropertyName("code")]
        public string Code { get; set; } = string.Empty;

        [System.Text.Json.Serialization.JsonPropertyName("areas")]
        public List<string> Areas { get; set; } = new();
    }
}
