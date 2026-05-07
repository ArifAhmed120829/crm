using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CRM.DataAccess.Data;
using CRM.Core.Models;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace CRM.Application.Controllers
{
    public class LocationController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<LocationController> _logger;

        public LocationController(
            AppDbContext context, 
            IWebHostEnvironment environment,
            ILogger<LocationController> logger)
        {
            _context = context;
            _environment = environment;
            _logger = logger;
        }

        public IActionResult Index()
        {
            return View("Seed");
        }

        public IActionResult Seed()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> GetAllZones()
        {
            try
            {
                var companyIdClaim = User.FindFirst("CompanyId")?.Value;
                Guid.TryParse(companyIdClaim, out Guid companyId);

                var zones = await _context.Zones
                    .Where(z => !z.IsDeleted && z.CompanyId == companyId)
                    .OrderBy(z => z.Name)
                    .Select(z => new
                    {
                        id = z.Id,
                        text = z.Name,
                        code = z.Code
                    })
                    .ToListAsync();

                return Json(zones);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetZonesFromJson()
        {
            try
            {
                var jsonFilePath = Path.Combine(_environment.WebRootPath, "data", "bangladesh-zones-areas.json");
                
                if (!System.IO.File.Exists(jsonFilePath))
                {
                    return Json(new { success = false, message = "Data file not found" });
                }

                var jsonContent = await System.IO.File.ReadAllTextAsync(jsonFilePath);
                
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };
                
                var zones = System.Text.Json.JsonSerializer.Deserialize<ZoneAreaData>(jsonContent, options);
                
                var result = zones.Zones.Select(z => new
                {
                    id = z.Name, // Use name as ID for JSON-based zones
                    text = z.Name,
                    code = z.Code
                }).ToList();

                return Json(result);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetAreasByZoneFromJson(string zoneName)
        {
            try
            {
                var jsonFilePath = Path.Combine(_environment.WebRootPath, "data", "bangladesh-zones-areas.json");
                
                if (!System.IO.File.Exists(jsonFilePath))
                {
                    return Json(new { success = false, message = "Data file not found" });
                }

                var jsonContent = await System.IO.File.ReadAllTextAsync(jsonFilePath);
                
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };
                
                var zones = System.Text.Json.JsonSerializer.Deserialize<ZoneAreaData>(jsonContent, options);
                
                var zone = zones.Zones.FirstOrDefault(z => z.Name == zoneName);
                if (zone == null)
                {
                    return Json(new { results = new List<object>() });
                }

                var result = zone.Areas.Select(area => new
                {
                    id = area, // Use area name as ID
                    text = area
                }).ToList();

                return Json(new { results = result });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> SearchAreasByZone(Guid? zoneId, string term = "", int page = 1)
        {
            try
            {
                const int pageSize = 20;

                var companyIdClaim = User.FindFirst("CompanyId")?.Value;
                Guid.TryParse(companyIdClaim, out Guid companyId);

                var query = _context.Areas
                    .Where(a => !a.IsDeleted)
                    .AsQueryable();

                if (zoneId.HasValue && zoneId.Value != Guid.Empty)
                {
                    query = query.Where(a => a.ZoneId == zoneId.Value);
                }

                if (!string.IsNullOrWhiteSpace(term))
                {
                    query = query.Where(a => EF.Functions.ILike(a.Name, $"%{term}%"));
                }

                var totalCount = await query.CountAsync();

                var items = await query
                    .OrderBy(a => a.Name)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(a => new
                    {
                        id = a.Id,
                        text = a.Name,
                        code = a.Code
                    })
                    .ToListAsync();

                return Json(new
                {
                    results = items,
                    pagination = new
                    {
                        more = page * pageSize < totalCount
                    }
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> SeedBangladeshData()
        {
            try
            {
                _logger.LogInformation("Starting seed process...");
                
                // Check if data already exists
                var existingZonesCount = await _context.Zones.CountAsync(z => !z.IsDeleted);
                _logger.LogInformation($"Existing zones count: {existingZonesCount}");
                
                if (existingZonesCount > 0)
                {
                    return Json(new { success = false, message = "Zones already exist in the database" });
                }

                var jsonFilePath = Path.Combine(_environment.WebRootPath, "data", "bangladesh-zones-areas.json");
                _logger.LogInformation($"Looking for file at: {jsonFilePath}");
                
                if (!System.IO.File.Exists(jsonFilePath))
                {
                    return Json(new { success = false, message = $"Data file not found at: {jsonFilePath}" });
                }

                // Create a logger factory to get the correct logger type
                var loggerFactory = HttpContext.RequestServices.GetRequiredService<ILoggerFactory>();
                var seedLogger = loggerFactory.CreateLogger<Services.ZoneAreaSeedService>();
                
                var seedService = new Services.ZoneAreaSeedService(_context, seedLogger);
                var result = await seedService.SeedZonesAndAreasAsync(jsonFilePath);

                if (result)
                {
                    return Json(new { success = true, message = "Successfully seeded Bangladesh zones and areas" });
                }
                else
                {
                    return Json(new { success = false, message = "Failed to seed data - check server logs for details" });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error seeding Bangladesh data");
                return Json(new { success = false, message = $"Error: {ex.Message}", details = ex.ToString() });
            }
        }
    }

    // Data classes for JSON deserialization
    public class ZoneAreaData
    {
        [System.Text.Json.Serialization.JsonPropertyName("zones")]
        public List<ZoneData> Zones { get; set; } = new List<ZoneData>();
    }

    public class ZoneData
    {
        [System.Text.Json.Serialization.JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
        
        [System.Text.Json.Serialization.JsonPropertyName("code")]
        public string Code { get; set; } = string.Empty;
        
        [System.Text.Json.Serialization.JsonPropertyName("areas")]
        public List<string> Areas { get; set; } = new List<string>();
    }
}
