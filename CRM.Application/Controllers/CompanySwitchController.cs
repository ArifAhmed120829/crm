using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using CRM.Application.DTOs;
using CRM.DataAccess.Repositories.Interfaces;
using CRM.Core.Enums;
using Microsoft.Extensions.Caching.Memory;

namespace CRM.Application.Controllers
{
    public class CompanySwitchController : Controller
    {
        private readonly IUserCompanyRepository _userCompanyRepository;
        private readonly ILogger<CompanySwitchController> _logger;
        private readonly IMemoryCache _cache;

        public CompanySwitchController(
            IUserCompanyRepository userCompanyRepository,
            ILogger<CompanySwitchController> logger,
            IMemoryCache cache)
        {
            _userCompanyRepository = userCompanyRepository;
            _logger = logger;
            _cache = cache;
        }

        /// <summary>
        /// Get all companies for the current user
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetUserCompanies()
        {
            try
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                var userCompanies = await _userCompanyRepository.GetUserCompaniesAsync(userId);
                var companiesDto = userCompanies.Select(uc => new UserCompanyDto
                {
                    CompanyId = uc.CompanyId,
                    CompanyName = uc.Company?.CompanyName ?? "Unknown",
                    CompanyLogoPath = uc.Company?.CompanyLogoPath,
                    Role = (int)uc.Role,
                    RoleName = uc.Role.ToString(),
                    IsDefault = uc.IsDefault,
                    IsActive = uc.IsActive
                }).ToList();

                return Json(new { success = true, companies = companiesDto });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user companies");
                return Json(new { success = false, message = "Error retrieving companies" });
            }
        }

        /// <summary>
        /// Switch to a different company
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> SwitchCompany([FromBody] CompanySwitchDto dto)
        {
            try
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                // Verify user has access to this company
                var userCompany = await _userCompanyRepository.GetUserCompanyAsync(userId, dto.CompanyId);
                if (userCompany == null)
                {
                    return Json(new { success = false, message = "You don't have access to this company" });
                }

                // Update claims with new company and role
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim(ClaimTypes.Name, User.FindFirst(ClaimTypes.Name)?.Value ?? "User"),
                    new Claim(ClaimTypes.Email, User.FindFirst(ClaimTypes.Email)?.Value ?? string.Empty),
                    new Claim("CompanyId", dto.CompanyId.ToString()),
                    new Claim(ClaimTypes.Role, userCompany.Role.ToString())
                };

                var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var authProperties = new AuthenticationProperties
                {
                    IsPersistent = User.Identity?.IsAuthenticated ?? false,
                    ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
                };

                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(claimsIdentity),
                    authProperties);

                // Update cookies
                var cookieOptions = new CookieOptions
                {
                    HttpOnly = false,
                    Secure = false,
                    SameSite = SameSiteMode.Lax,
                    Expires = DateTimeOffset.UtcNow.AddHours(8)
                };

                Response.Cookies.Append("ComId", dto.CompanyId.ToString(), cookieOptions);

                _logger.LogInformation("User {UserId} switched to company {CompanyId} with role {Role}", 
                    userId, dto.CompanyId, userCompany.Role);

                // Determine appropriate redirect URL based on new role
                string redirectUrl;
                if (userCompany.Role == UserRole.SDR)
                {
                    redirectUrl = Url.Action("SDR", "Dashboard") ?? "/Dashboard/SDR";
                }
                else
                {
                    redirectUrl = Url.Action("Index", "Dashboard") ?? "/Dashboard/Index";
                }

                return Json(new
                {
                    success = true,
                    message = "Company switched successfully",
                    companyId = dto.CompanyId.ToString(),
                    companyName = userCompany.Company?.CompanyName,
                    role = userCompany.Role.ToString(),
                    roleValue = (int)userCompany.Role,
                    redirectUrl = redirectUrl,
                    requiresRedirect = true
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error switching company");
                return Json(new { success = false, message = "Error switching company" });
            }
        }

        /// <summary>
        /// Set a company as default for login
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> SetDefaultCompany([FromBody] SetDefaultCompanyDto dto)
        {
            try
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                // Verify user has access to this company
                var hasAccess = await _userCompanyRepository.UserHasAccessToCompanyAsync(userId, dto.CompanyId);
                if (!hasAccess)
                {
                    return Json(new { success = false, message = "You don't have access to this company" });
                }

                await _userCompanyRepository.SetDefaultCompanyAsync(userId, dto.CompanyId);

                _logger.LogInformation("User {UserId} set company {CompanyId} as default", userId, dto.CompanyId);

                return Json(new { success = true, message = "Default company updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error setting default company");
                return Json(new { success = false, message = "Error setting default company" });
            }
        }
    }
}
