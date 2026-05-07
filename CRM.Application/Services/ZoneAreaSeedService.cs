using System.Text.Json;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Services
{
    public class ZoneAreaSeedService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ZoneAreaSeedService> _logger;

        public ZoneAreaSeedService(AppDbContext context, ILogger<ZoneAreaSeedService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<bool> SeedZonesAndAreasAsync(string jsonFilePath)
        {
            try
            {
                // Check if data already exists
                var existingZonesCount = await _context.Zones.CountAsync(z => !z.IsDeleted);
                if (existingZonesCount > 0)
                {
                    _logger.LogInformation("Zones already exist. Skipping seed.");
                    return false;
                }

                // Read JSON file
                var jsonContent = await File.ReadAllTextAsync(jsonFilePath);
                var data = JsonSerializer.Deserialize<ZoneAreaData>(jsonContent, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (data == null || data.Zones == null || !data.Zones.Any())
                {
                    _logger.LogWarning("No zone data found in JSON file");
                    return false;
                }

                // Seed zones and areas
                foreach (var zoneData in data.Zones)
                {
                    var zone = new Zone
                    {
                        Id = Guid.NewGuid(),
                        Name = zoneData.Name,
                        Code = zoneData.Code,
                        IsActive = true,
                        IsDeleted = false,
                        DateAdded = DateTime.UtcNow
                    };

                    _context.Zones.Add(zone);

                    // Add areas for this zone
                    if (zoneData.Areas != null && zoneData.Areas.Any())
                    {
                        foreach (var areaName in zoneData.Areas)
                        {
                            var area = new Area
                            {
                                Id = Guid.NewGuid(),
                                ZoneId = zone.Id,
                                Name = areaName,
                                IsActive = true,
                                IsDeleted = false,
                                DateAdded = DateTime.UtcNow
                            };

                            _context.Areas.Add(area);
                        }
                    }
                }

                await _context.SaveChangesAsync();
                _logger.LogInformation("Successfully seeded {Count} zones with their areas", data.Zones.Count);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error seeding zones and areas");
                return false;
            }
        }

        private class ZoneAreaData
        {
            public List<ZoneData> Zones { get; set; } = new();
        }

        private class ZoneData
        {
            public string Name { get; set; } = string.Empty;
            public string Code { get; set; } = string.Empty;
            public List<string> Areas { get; set; } = new();
        }
    }
}
