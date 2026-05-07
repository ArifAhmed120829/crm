using CRM.Application.Attributes;
using CRM.Application.Services;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO")]
    public class LeadScoringConfigController : Controller
    {
        private readonly AppDbContext _context;
        private readonly LeadScoringConfigurationService _configService;

        public LeadScoringConfigController(AppDbContext context, LeadScoringConfigurationService configService)
        {
            _context = context;
            _configService = configService;
        }

        private Guid GetCurrentCompanyId()
        {
            var companyIdClaim = User.FindFirst("CompanyId")?.Value;
            return Guid.TryParse(companyIdClaim, out var companyId) ? companyId : Guid.Empty;
        }

        #region Configuration Management

        /// <summary>
        /// POST: /LeadScoringConfig/Initialize
        /// Initialize default lead scoring configurations for company
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Initialize()
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                await _configService.InitializeCompanyLeadScoringAsync(companyId);

                return Ok(new
                {
                    success = true,
                    message = "Lead scoring system initialized successfully"
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// GET: /LeadScoringConfig/GetConfigurations
        /// Get all configurations for the company
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetConfigurations(string? category = null)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var query = _context.LeadScoringConfigurations
                    .Where(c => c.CompanyId == companyId && c.IsActive);

                if (!string.IsNullOrWhiteSpace(category))
                {
                    query = query.Where(c => c.Category == category);
                }

                var configs = await query
                    .OrderBy(c => c.Category)
                    .ThenBy(c => c.ConfigKey)
                    .ToListAsync();

                return Ok(configs);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// POST: /LeadScoringConfig/UpdateConfiguration
        /// Update a configuration value
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> UpdateConfiguration([FromBody] UpdateConfigDto dto)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var config = await _context.LeadScoringConfigurations
                    .FirstOrDefaultAsync(c => c.ConfigKey == dto.ConfigKey && c.CompanyId == companyId);

                if (config == null)
                {
                    return NotFound(new { error = "Configuration not found" });
                }

                config.ConfigValue = dto.ConfigValue;
                config.DateUpdated = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    success = true,
                    message = "Configuration updated successfully",
                    config = config
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        #endregion

        #region Role Mapping Management

        /// <summary>
        /// GET: /LeadScoringConfig/GetRoleMappings
        /// Get all role decision power mappings
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetRoleMappings()
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var mappings = await _context.RoleDecisionPowerMappings
                    .Where(m => m.CompanyId == companyId && m.IsActive)
                    .OrderByDescending(m => m.Score)
                    .ThenBy(m => m.Designation)
                    .ToListAsync();

                return Ok(mappings);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// POST: /LeadScoringConfig/AddRoleMapping
        /// Add a new role mapping
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> AddRoleMapping([FromBody] RoleMappingDto dto)
        {
            try
            {
                var companyId = GetCurrentCompanyId();

                // Check if already exists
                var existing = await _context.RoleDecisionPowerMappings
                    .FirstOrDefaultAsync(m => m.Designation == dto.Designation && m.CompanyId == companyId);

                if (existing != null)
                {
                    return BadRequest(new { error = "Role mapping already exists" });
                }

                var mapping = new RoleDecisionPowerMapping
                {
                    CompanyId = companyId,
                    Designation = dto.Designation,
                    DecisionPowerLevel = dto.DecisionPowerLevel,
                    Score = dto.Score,
                    Description = dto.Description,
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                };

                _context.RoleDecisionPowerMappings.Add(mapping);
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    success = true,
                    message = "Role mapping added successfully",
                    mapping = mapping
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// PUT: /LeadScoringConfig/UpdateRoleMapping/{id}
        /// Update an existing role mapping
        /// </summary>
        [HttpPut]
        public async Task<IActionResult> UpdateRoleMapping(Guid id, [FromBody] RoleMappingDto dto)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var mapping = await _context.RoleDecisionPowerMappings
                    .FirstOrDefaultAsync(m => m.Id == id && m.CompanyId == companyId);

                if (mapping == null)
                {
                    return NotFound(new { error = "Role mapping not found" });
                }

                mapping.Designation = dto.Designation;
                mapping.DecisionPowerLevel = dto.DecisionPowerLevel;
                mapping.Score = dto.Score;
                mapping.Description = dto.Description;
                mapping.DateUpdated = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    success = true,
                    message = "Role mapping updated successfully",
                    mapping = mapping
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// DELETE: /LeadScoringConfig/DeleteRoleMapping/{id}
        /// Delete a role mapping
        /// </summary>
        [HttpDelete]
        public async Task<IActionResult> DeleteRoleMapping(Guid id)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var mapping = await _context.RoleDecisionPowerMappings
                    .FirstOrDefaultAsync(m => m.Id == id && m.CompanyId == companyId);

                if (mapping == null)
                {
                    return NotFound(new { error = "Role mapping not found" });
                }

                mapping.IsActive = false;
                mapping.DateUpdated = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    success = true,
                    message = "Role mapping deleted successfully"
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        #endregion

        #region Industry ICP Mapping Management

        /// <summary>
        /// GET: /LeadScoringConfig/GetIndustryMappings
        /// Get all industry ICP mappings
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetIndustryMappings()
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var mappings = await _context.IndustryICPMappings
                    .Where(m => m.CompanyId == companyId && m.IsActive)
                    .OrderByDescending(m => m.FitScore)
                    .ThenBy(m => m.IndustryName)
                    .ToListAsync();

                return Ok(mappings);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// POST: /LeadScoringConfig/AddIndustryMapping
        /// Add a new industry mapping
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> AddIndustryMapping([FromBody] IndustryMappingDto dto)
        {
            try
            {
                var companyId = GetCurrentCompanyId();

                // Check if already exists
                var existing = await _context.IndustryICPMappings
                    .FirstOrDefaultAsync(m => m.IndustryName == dto.IndustryName && m.CompanyId == companyId);

                if (existing != null)
                {
                    return BadRequest(new { error = "Industry mapping already exists" });
                }

                var mapping = new IndustryICPMapping
                {
                    CompanyId = companyId,
                    IndustryName = dto.IndustryName,
                    FitScore = dto.FitScore,
                    Category = dto.Category,
                    Description = dto.Description,
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                };

                _context.IndustryICPMappings.Add(mapping);
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    success = true,
                    message = "Industry mapping added successfully",
                    mapping = mapping
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// PUT: /LeadScoringConfig/UpdateIndustryMapping/{id}
        /// Update an existing industry mapping
        /// </summary>
        [HttpPut]
        public async Task<IActionResult> UpdateIndustryMapping(Guid id, [FromBody] IndustryMappingDto dto)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var mapping = await _context.IndustryICPMappings
                    .FirstOrDefaultAsync(m => m.Id == id && m.CompanyId == companyId);

                if (mapping == null)
                {
                    return NotFound(new { error = "Industry mapping not found" });
                }

                mapping.IndustryName = dto.IndustryName;
                mapping.FitScore = dto.FitScore;
                mapping.Category = dto.Category;
                mapping.Description = dto.Description;
                mapping.DateUpdated = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    success = true,
                    message = "Industry mapping updated successfully",
                    mapping = mapping
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// DELETE: /LeadScoringConfig/DeleteIndustryMapping/{id}
        /// Delete an industry mapping
        /// </summary>
        [HttpDelete]
        public async Task<IActionResult> DeleteIndustryMapping(Guid id)
        {
            try
            {
                var companyId = GetCurrentCompanyId();
                var mapping = await _context.IndustryICPMappings
                    .FirstOrDefaultAsync(m => m.Id == id && m.CompanyId == companyId);

                if (mapping == null)
                {
                    return NotFound(new { error = "Industry mapping not found" });
                }

                mapping.IsActive = false;
                mapping.DateUpdated = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    success = true,
                    message = "Industry mapping deleted successfully"
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        #endregion
    }

    // DTOs for configuration management
    public class UpdateConfigDto
    {
        public string ConfigKey { get; set; } = string.Empty;
        public string ConfigValue { get; set; } = string.Empty;
    }

    public class RoleMappingDto
    {
        public string Designation { get; set; } = string.Empty;
        public string DecisionPowerLevel { get; set; } = string.Empty;
        public int Score { get; set; }
        public string? Description { get; set; }
    }

    public class IndustryMappingDto
    {
        public string IndustryName { get; set; } = string.Empty;
        public int FitScore { get; set; }
        public string? Category { get; set; }
        public string? Description { get; set; }
    }
}
