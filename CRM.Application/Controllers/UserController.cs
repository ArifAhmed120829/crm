using CRM.Application.Attributes;
using CRM.Application.DTOs;
using CRM.Application.Helpers;
using CRM.Application.Services;
using CRM.Core.Enums;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using CRM.DataAccess.Repositories;
using CRM.DataAccess.Repositories.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using System.Security.Claims;
using System.Text;

namespace CRM.Application.Controllers
{
    public class UserController : Controller
    {
        private readonly IUserRepository _userRepository;
        private readonly IUserCompanyRepository _userCompanyRepository;
        private readonly IUserActivityLogRepository _activityLogRepository;
        private readonly ILogger<UserController> _logger;
        private readonly IWebHostEnvironment _environment;
        private readonly IEmailService _emailService;
        private readonly IConfiguration _configuration;
        private readonly AppDbContext _context;

        public UserController(
            IUserRepository userRepository,
            IUserCompanyRepository userCompanyRepository,
            IUserActivityLogRepository activityLogRepository,
            ILogger<UserController> logger,
            IWebHostEnvironment environment,
            IEmailService emailService,
            IConfiguration configuration,
            AppDbContext context)
        {
            _userRepository = userRepository;
            _userCompanyRepository = userCompanyRepository;
            _activityLogRepository = activityLogRepository;
            _logger = logger;
            _environment = environment;
            _emailService = emailService;
            _configuration = configuration;
            _context = context;
        }

        [RoleAuthorize("Admin", "Manager", "TeamLead")]
        public async Task<IActionResult> Index(Guid? companyId)
        {
            // If no companyId provided, get it from user claims
            if (!companyId.HasValue || companyId.Value == Guid.Empty)
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!string.IsNullOrEmpty(companyIdClaim) && Guid.TryParse(companyIdClaim, out var claimCompanyId))
                {
                    companyId = claimCompanyId;
                }
            }

            ViewBag.CompanyId = companyId;
            ViewBag.UserRole  = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "";

            // Get company name for display
            if (companyId.HasValue && companyId.Value != Guid.Empty)
            {
                var userCompany = await _userCompanyRepository.GetUserCompanyAsync(
                    Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString()),
                    companyId.Value
                );
                ViewBag.CompanyName = userCompany?.Company?.CompanyName ?? "this company";
            }
            else
            {
                ViewBag.CompanyName = "this company";
            }

            return View();
        }

        [HttpGet]
        [RoleAuthorize("Admin")]
        public async Task<IActionResult> GetCompaniesForOnboarding()
        {
            try
            {
                var companies = await _context.Companies
                    .Where(c => !c.IsDeleted && c.IsActive)
                    .OrderBy(c => c.CompanyName)
                    .Select(c => new { id = c.Id, name = c.CompanyName ?? c.CompanyShortName ?? c.Id.ToString() })
                    .ToListAsync();
                return Json(new { success = true, data = companies });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving companies for onboarding");
                return Json(new { success = false, message = "Failed to retrieve companies" });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(Guid? companyId)
        {
            try
            {
                // If no companyId provided, get it from user claims
                if (!companyId.HasValue || companyId.Value == Guid.Empty)
                {
                    var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                    if (!string.IsNullOrEmpty(companyIdClaim) && Guid.TryParse(companyIdClaim, out var claimCompanyId))
                    {
                        companyId = claimCompanyId;
                    }
                }

                IEnumerable<User> users;
                
                if (companyId.HasValue && companyId.Value != Guid.Empty)
                {
                    users = await _userRepository.GetByCompanyIdAsync(companyId.Value);
                }
                else
                {
                    users = await _userRepository.GetAllAsync();
                }

                var userDtosList = new List<UserDto>();
                
                foreach (var u in users)
                {
                    // Get user's company associations to show multi-company info
                    var userCompanies = await _userCompanyRepository.GetUserCompaniesAsync(u.Id);
                    var userCompaniesList = userCompanies.ToList();
                    
                    // Determine the role to display (prefer UserCompany role over User table role)
                    int? displayRole = (int?)u.Role;
                    string? displayRoleName = u.Role?.ToString();
                    
                    if (userCompaniesList.Any())
                    {
                        // If viewing a specific company, show role for that company
                        if (companyId.HasValue)
                        {
                            var companyRole = userCompaniesList.FirstOrDefault(uc => uc.CompanyId == companyId.Value);
                            if (companyRole != null)
                            {
                                displayRole = (int)companyRole.Role;
                                displayRoleName = companyRole.Role.ToString();
                            }
                        }
                        else
                        {
                            // Show default company role
                            var defaultCompany = userCompaniesList.FirstOrDefault(uc => uc.IsDefault) ?? userCompaniesList.First();
                            displayRole = (int)defaultCompany.Role;
                            displayRoleName = defaultCompany.Role.ToString();
                        }
                    }
                    
                    userDtosList.Add(new UserDto
                    {
                        Id = u.Id,
                        CompanyId = u.CompanyId,
                        CompanyName = u.Company?.CompanyName,
                        FullName = u.FullName,
                        Role = displayRole,
                        RoleName = displayRoleName,
                        ZoneId = u.ZoneId,
                        AreaId = u.AreaId,
                        Zone = u.Zone,
                        Area = u.Area,
                        Designation = u.Designation,
                        Department = u.Department,
                        ContactPhone = u.ContactPhone,
                        ContactEmail = u.ContactEmail,
                        Status = u.Status,
                        UserProfilePath = GetUserPhotoUrl(u.UserProfilePath),
                        DateAdded = u.DateAdded,
                        CompanyCount = userCompaniesList.Count,
                        IsMultiCompany = userCompaniesList.Count > 1
                    });
                }

                return Json(new { success = true, data = userDtosList });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving users");
                return Json(new { success = false, message = "Failed to retrieve users" });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetById(Guid id)
        {
            try
            {
                var user = await _userRepository.GetByIdAsync(id);
                if (user == null)
                {
                    return Json(new { success = false, message = "User not found" });
                }

                var userDto = new UserDto
                {
                    Id = user.Id,
                    CompanyId = user.CompanyId,
                    CompanyName = user.Company?.CompanyName,
                    FullName = user.FullName,
                    Role = (int?)user.Role,
                    RoleName = user.Role?.ToString(),
                    ZoneId = user.ZoneId,
                    AreaId = user.AreaId,
                    Zone = user.Zone,
                    Area = user.Area,
                    Designation = user.Designation,
                    Department = user.Department,
                    ContactPhone = user.ContactPhone,
                    ContactEmail = user.ContactEmail,
                    Status = user.Status,
                    UserProfilePath = GetUserPhotoUrl(user.UserProfilePath),
                    DateAdded = user.DateAdded
                };

                return Json(new { success = true, data = userDto });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user");
                return Json(new { success = false, message = "Failed to retrieve user" });
            }
        }

        [HttpGet]
        [Route("api/users/search")]
        public async Task<IActionResult> Search([FromQuery] string? query, [FromQuery] Guid? folderId)
        {
            try
            {
                var currentUserIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var companyIdClaim = User.FindFirst("CompanyId")?.Value;

                if (!Guid.TryParse(companyIdClaim, out var companyId))
                {
                    return Json(new { success = false, message = "Company not found" });
                }

                if (string.IsNullOrEmpty(currentUserIdClaim) || !Guid.TryParse(currentUserIdClaim, out var currentUserId))
                {
                    _logger.LogWarning("User search failed: User not authenticated");
                    return Json(new { success = false, message = "User not authenticated" });
                }

                // Get users via both UserCompanies and direct CompanyId (legacy)
                var queryLower = query?.ToLower() ?? "";
                
                // Users via UserCompanies junction
                var usersViaJunction = await _context.UserCompanies
                    .Where(uc => uc.CompanyId == companyId && uc.IsActive)
                    .Select(uc => uc.UserId)
                    .ToListAsync();
                    
                // Users via direct CompanyId
                var usersViaDirect = await _context.Users
                    .Where(u => u.CompanyId == companyId && !u.IsDeleted)
                    .Select(u => u.Id)
                    .ToListAsync();
                    
                // Union and search
                var allUserIds = usersViaJunction.Union(usersViaDirect).Distinct().ToList();
                
                // Build query
                var usersQueryable = _context.Users
                    .Where(u => allUserIds.Contains(u.Id) && u.Id != currentUserId && !u.IsDeleted);

                // Exclude existing folder members if folderId is provided
                if (folderId.HasValue)
                {
                    var existingMemberIds = await _context.FolderMembers
                        .Where(fm => fm.FolderId == folderId.Value)
                        .Select(fm => fm.UserId)
                        .ToListAsync();
                    
                    usersQueryable = usersQueryable.Where(u => !existingMemberIds.Contains(u.Id));
                }

                var usersResult = await usersQueryable
                    .Where(u => string.IsNullOrEmpty(query) || 
                               (u.FullName != null && u.FullName.ToLower().Contains(queryLower)) ||
                               (u.ContactEmail != null && u.ContactEmail.ToLower().Contains(queryLower)))
                    .Take(100)
                    .Select(u => new
                    {
                        u.Id,
                        u.FullName,
                        u.ContactEmail
                    })
                    .ToListAsync();

                return Json(new { success = true, data = usersResult });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching users");
                return Json(new { success = false, message = "Failed to search users" });
            }
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromForm] CreateUserDto dto, IFormFile? photo)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values
                        .SelectMany(v => v.Errors)
                        .Select(e => e.ErrorMessage)
                        .ToList();
                    
                    var errorMessage = errors.Any() 
                        ? string.Join(", ", errors) 
                        : "Please fill in all required fields";
                    
                    _logger.LogWarning($"ModelState invalid: {errorMessage}");
                    return Json(new { success = false, message = errorMessage });
                }

                // Validate CompanyId
                if (dto.CompanyId == Guid.Empty)
                {
                    return Json(new { success = false, message = "Company ID is required" });
                }

                // Normalize email to lowercase
                var normalizedEmail = dto.ContactEmail?.ToLower()?.Trim();
                if (string.IsNullOrEmpty(normalizedEmail))
                {
                    return Json(new { success = false, message = "Email is required" });
                }

                // Check if user already exists (by email across all companies)
                var existingUser = await _userRepository.GetByEmailGlobalAsync(normalizedEmail);
                
                if (existingUser != null)
                {
                    // User exists - check if already onboarded to this company
                    var hasAccess = await _userCompanyRepository.UserHasAccessToCompanyAsync(existingUser.Id, dto.CompanyId);
                    
                    if (hasAccess)
                    {
                        return Json(new { success = false, message = "User is already onboarded to this company" });
                    }

                    // Add user to new company via UserCompany junction table
                    var userCompany = new UserCompany
                    {
                        UserId = existingUser.Id,
                        CompanyId = dto.CompanyId,
                        Role = dto.Role.HasValue ? (UserRole)dto.Role.Value : UserRole.SDR,
                        IsDefault = false,
                        IsActive = true
                    };

                    await _userCompanyRepository.CreateAsync(userCompany);

                    // Send invitation email (not a new password)
                    try
                    {
                        var baseUrl = _configuration["ApplicationSettings:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}";
                        var loginUrl = $"{baseUrl}/Auth/Login";
                        await _emailService.SendCompanyInvitationEmailAsync(
                            normalizedEmail,
                            existingUser.FullName ?? dto.FullName,
                            loginUrl,
                            dto.CompanyId,
                            existingUser.Id
                        );
                        _logger.LogInformation("Company invitation email sent to existing user {Email} for company {CompanyId}", normalizedEmail, dto.CompanyId);
                    }
                    catch (Exception emailEx)
                    {
                        _logger.LogError(emailEx, "Failed to send invitation email to {Email}", normalizedEmail);
                    }

                    return Json(new { 
                        success = true, 
                        message = "Existing user invited to company. Invitation email sent.", 
                        data = existingUser.Id,
                        isExistingUser = true
                    });
                }

                // New user - create user record
                // Handle photo upload
                string? photoPath = null;
                if (photo != null && photo.Length > 0)
                {
                    photoPath = await SavePhotoAsync(photo);
                }

                // Generate temporary password
                var temporaryPassword = PasswordHelper.GenerateTemporaryPassword();
                var passwordHash = PasswordHelper.HashPassword(temporaryPassword);

                var user = new User
                {
                    CompanyId = dto.CompanyId, // Primary company for legacy support
                    FullName = dto.FullName,
                    ContactEmail = normalizedEmail, // Use normalized email
                    ContactPhone = dto.ContactPhone,
                    Role = dto.Role.HasValue ? (UserRole)dto.Role.Value : null,
                    ZoneId = dto.ZoneId,
                    AreaId = dto.AreaId,
                    Zone = dto.Zone,
                    Area = dto.Area,
                    Designation = dto.Designation,
                    Department = dto.Department,
                    UserProfilePath = photoPath,
                    Status = "Active",
                    PasswordHash = passwordHash,
                    IsActive = true
                };

                var createdUser = await _userRepository.CreateAsync(user);

                // Create UserCompany entry for multi-company support
                var newUserCompany = new UserCompany
                {
                    UserId = createdUser.Id,
                    CompanyId = dto.CompanyId,
                    Role = dto.Role.HasValue ? (UserRole)dto.Role.Value : UserRole.SDR,
                    IsDefault = true, // First company is default
                    IsActive = true
                };
                await _userCompanyRepository.CreateAsync(newUserCompany);

                // Send welcome email with credentials
                try
                {
                    var baseUrl = _configuration["ApplicationSettings:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}";
                    var loginUrl = $"{baseUrl}/Auth/Login";
                    await _emailService.SendWelcomeEmailAsync(
                        normalizedEmail,
                        dto.FullName,
                        loginUrl,
                        temporaryPassword,
                        createdUser.Id,
                        dto.CompanyId
                    );
                    _logger.LogInformation("Welcome email sent to {Email}", normalizedEmail);
                }
                catch (Exception emailEx)
                {
                    _logger.LogError(emailEx, "Failed to send welcome email to {Email}, but user was created", normalizedEmail);
                    // Don't fail the user creation if email fails
                }

                await WriteActivityLog("Create", "User", createdUser.Id, dto.FullName, $"Created user {dto.FullName} ({normalizedEmail})", dto.CompanyId);

                return Json(new { 
                    success = true, 
                    message = "User created successfully and welcome email sent", 
                    data = createdUser.Id,
                    isExistingUser = false
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating user");
                return Json(new { success = false, message = $"Failed to create user: {ex.Message}" });
            }
        }

        [HttpPost]
        public async Task<IActionResult> Update([FromForm] UpdateUserDto dto, IFormFile? photo)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return Json(new { success = false, message = "Please fill in all required fields" });
                }

                var user = await _userRepository.GetByIdAsync(dto.Id);
                if (user == null)
                {
                    return Json(new { success = false, message = "User not found" });
                }

                // Get current user's role for permission check
                var currentUserRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                var isCurrentUserAdmin = currentUserRole == "Admin";

                // SECURITY: Prevent non-admins from updating users
                if (!isCurrentUserAdmin)
                {
                    return Json(new { success = false, message = "Only administrators can update user information" });
                }

                // Role changes are now allowed for all users including admins

                // Normalize email to lowercase
                var normalizedEmail = dto.ContactEmail?.ToLower()?.Trim();
                if (string.IsNullOrEmpty(normalizedEmail))
                {
                    return Json(new { success = false, message = "Email is required" });
                }

                // Check email uniqueness globally (not just within company)
                var isEmailUnique = await _userRepository.IsEmailUniqueAsync(normalizedEmail, dto.CompanyId, dto.Id);
                if (!isEmailUnique)
                {
                    return Json(new { success = false, message = "Email is already in use by another user" });
                }

                // Handle photo upload
                if (photo != null && photo.Length > 0)
                {
                    // Delete old photo if exists
                    if (!string.IsNullOrEmpty(user.UserProfilePath))
                    {
                        DeletePhoto(user.UserProfilePath);
                    }
                    user.UserProfilePath = await SavePhotoAsync(photo);
                }

                user.CompanyId = dto.CompanyId;
                user.FullName = dto.FullName;
                user.ContactEmail = normalizedEmail;
                user.ContactPhone = dto.ContactPhone;
                user.Role = dto.Role.HasValue ? (UserRole)dto.Role.Value : null;
                user.ZoneId = dto.ZoneId;
                user.AreaId = dto.AreaId;
                user.Zone = dto.Zone;
                user.Area = dto.Area;
                user.Designation = dto.Designation;
                user.Department = dto.Department;
                user.Status = dto.Status;

                await _userRepository.UpdateAsync(user);

                // CRITICAL: Update UserCompany table ONLY for the CURRENT company
                // This allows users to have different roles in different companies
                if (dto.Role.HasValue && dto.CompanyId != Guid.Empty)
                {
                    var newRole = (UserRole)dto.Role.Value;
                    _logger.LogInformation("Updating role to {Role} for user {UserId} in company {CompanyId}", 
                        newRole, dto.Id, dto.CompanyId);
                    
                    var userCompany = await _userCompanyRepository.GetUserCompanyAsync(dto.Id, dto.CompanyId);
                    
                    if (userCompany != null)
                    {
                        _logger.LogInformation("Found existing UserCompany entry. Old Role: {OldRole}, New Role: {NewRole}", 
                            userCompany.Role, newRole);
                        
                        userCompany.Role = newRole;
                        userCompany.DateUpdated = DateTime.UtcNow;
                        await _userCompanyRepository.UpdateAsync(userCompany);
                        
                        _logger.LogInformation("Updated role for user {UserId} in company {CompanyId} to {Role}", 
                            dto.Id, dto.CompanyId, newRole);
                    }
                    else
                    {
                        // Legacy user with no UserCompany entry - create one for this company
                        _logger.LogWarning("No UserCompany entry found for user {UserId} in company {CompanyId}. Creating entry.", 
                            dto.Id, dto.CompanyId);
                        
                        var newUserCompany = new UserCompany
                        {
                            UserId = dto.Id,
                            CompanyId = dto.CompanyId,
                            Role = newRole,
                            IsDefault = true, // First company becomes default
                            IsActive = true,
                            DateAdded = DateTime.UtcNow
                        };
                        await _userCompanyRepository.CreateAsync(newUserCompany);
                        
                        _logger.LogInformation("Created UserCompany entry for user {UserId} in company {CompanyId} with role {Role}", 
                            dto.Id, dto.CompanyId, newRole);
                    }
                    
                    // Log all company associations for debugging
                    var allUserCompanies = await _userCompanyRepository.GetUserCompaniesAsync(dto.Id);
                    _logger.LogInformation("User {UserId} now has {Count} company associations:", dto.Id, allUserCompanies.Count());
                    foreach (var uc in allUserCompanies)
                    {
                        _logger.LogInformation("  - Company: {CompanyId}, Role: {Role}, IsDefault: {IsDefault}", 
                            uc.CompanyId, uc.Role, uc.IsDefault);
                    }
                }

                await WriteActivityLog("Update", "User", dto.Id, dto.FullName, $"Updated user {dto.FullName} ({normalizedEmail})", dto.CompanyId);

                return Json(new { 
                    success = true, 
                    message = "User updated successfully in this company. The user must log out and log back in for role changes to take effect.",
                    requiresRelogin = dto.Role.HasValue
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating user");
                return Json(new { success = false, message = "Failed to update user" });
            }
        }

        [HttpDelete]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                var user = await _userRepository.GetByIdAsync(id);
                if (user == null)
                {
                    return Json(new { success = false, message = "User not found" });
                }

                // Delete photo if exists
                if (!string.IsNullOrEmpty(user.UserProfilePath))
                {
                    DeletePhoto(user.UserProfilePath);
                }

                var result = await _userRepository.DeleteAsync(id);
                if (!result)
                {
                    return Json(new { success = false, message = "Failed to delete user" });
                }

                await WriteActivityLog("Delete", "User", id, user.FullName, $"Deleted user {user.FullName} ({user.ContactEmail})", user.CompanyId);

                return Json(new { success = true, message = "User deleted successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting user");
                return Json(new { success = false, message = "Failed to delete user" });
            }
        }

        [HttpPost]
        public async Task<IActionResult> UploadPhoto(IFormFile photo)
        {
            if (photo == null || photo.Length == 0)
            {
                return Json(new { success = false, message = "No file uploaded" });
            }

            try
            {
                var fileName = await SavePhotoAsync(photo);
                var fileUrl = GetUserPhotoUrl(fileName);
                return Json(new { success = true, message = "Photo uploaded successfully", filePath = fileName, fileUrl });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error uploading photo");
                return Json(new { success = false, message = "Failed to upload photo" });
            }
        }

        private async Task<string> SavePhotoAsync(IFormFile photo)
        {
            var uploadsFolder = Path.Combine(_environment.WebRootPath, "uploads", "users");
            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }

            var uniqueFileName = $"{Guid.NewGuid()}_{photo.FileName}";
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await photo.CopyToAsync(fileStream);
            }

            return uniqueFileName;
        }

        private void DeletePhoto(string fileName)
        {
            try
            {
                var filePath = Path.Combine(_environment.WebRootPath, "uploads", "users", fileName);
                if (System.IO.File.Exists(filePath))
                {
                    System.IO.File.Delete(filePath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to delete photo: {FileName}", fileName);
            }
        }

        private string GetUserPhotoUrl(string? photoPath)
        {
            if (string.IsNullOrEmpty(photoPath))
            {
                return string.Empty;
            }

            return $"/uploads/users/{photoPath}";
        }

        [HttpPost]
        public async Task<IActionResult> RefreshUserSession(Guid userId, Guid companyId)
        {
            try
            {
                // Get the current logged-in user's ID
                var currentUserIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(currentUserIdClaim) || !Guid.TryParse(currentUserIdClaim, out var currentUserId))
                {
                    return Json(new { success = false, message = "Not authenticated" });
                }

                // Only allow users to refresh their own session
                if (currentUserId != userId)
                {
                    return Json(new { success = false, message = "You can only refresh your own session" });
                }

                var user = await _userRepository.GetByIdAsync(userId);
                if (user == null)
                {
                    return Json(new { success = false, message = "User not found" });
                }

                // Get the updated role from UserCompany table
                var userCompany = await _userCompanyRepository.GetUserCompanyAsync(userId, companyId);
                if (userCompany == null)
                {
                    return Json(new { success = false, message = "User company relationship not found" });
                }

                // Update claims with new role
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                    new Claim(ClaimTypes.Name, user.FullName ?? user.ContactEmail ?? "User"),
                    new Claim(ClaimTypes.Email, user.ContactEmail ?? string.Empty),
                    new Claim("CompanyId", companyId.ToString()),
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

                _logger.LogInformation("Session refreshed for user {UserId} with new role {Role}", userId, userCompany.Role);

                return Json(new { 
                    success = true, 
                    message = "Session refreshed successfully",
                    newRole = userCompany.Role.ToString()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refreshing user session for {UserId}", userId);
                return Json(new { success = false, message = "Failed to refresh session" });
            }
        }

        /// <summary>
        /// Returns activity logs for a specific user (admin only).
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetUserLogs(Guid userId, Guid? companyId)
        {
            try
            {
                if (!companyId.HasValue || companyId.Value == Guid.Empty)
                {
                    var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                    if (!string.IsNullOrEmpty(companyIdClaim) && Guid.TryParse(companyIdClaim, out var claimCompanyId))
                        companyId = claimCompanyId;
                }

                var logs = await _activityLogRepository.GetByActorUserIdAsync(userId, companyId ?? Guid.Empty);

                var result = logs.Select(l => new
                {
                    id = l.Id,
                    action = l.Action,
                    entityType = l.EntityType,
                    entityName = l.EntityName,
                    description = l.Description,
                    createdAt = l.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss")
                });

                return Json(new { success = true, data = result });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving activity logs for user {UserId}", userId);
                return Json(new { success = false, message = "Failed to retrieve logs" });
            }
        }

        private async Task WriteActivityLog(string action, string entityType, Guid? entityId, string? entityName, string? description, Guid companyId)
        {
            try
            {
                var actorIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(actorIdStr, out var actorId)) return;

                var actorName = User.FindFirst(ClaimTypes.Name)?.Value ?? "Unknown";

                await _activityLogRepository.AddAsync(new UserActivityLog
                {
                    ActorUserId = actorId,
                    ActorUserName = actorName,
                    Action = action,
                    EntityType = entityType,
                    EntityId = entityId,
                    EntityName = entityName,
                    Description = description,
                    CompanyId = companyId,
                    CreatedAt = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to write activity log");
            }
        }

        /// <summary>
        /// Diagnostic endpoint to check user's role configuration
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> DiagnoseUserRole(Guid userId)
        {
            try
            {
                var user = await _userRepository.GetByIdAsync(userId);
                if (user == null)
                {
                    return Json(new { success = false, message = "User not found" });
                }

                var userCompanies = await _userCompanyRepository.GetUserCompaniesAsync(userId);
                var userCompaniesList = userCompanies.ToList();

                var diagnosis = new
                {
                    userId = user.Id,
                    email = user.ContactEmail,
                    fullName = user.FullName,
                    userTableRole = user.Role?.ToString() ?? "NULL",
                    userTableCompanyId = user.CompanyId,
                    userCompanyCount = userCompaniesList.Count,
                    userCompanies = userCompaniesList.Select(uc => new
                    {
                        companyId = uc.CompanyId,
                        companyName = uc.Company?.CompanyName ?? "Unknown",
                        role = uc.Role.ToString(),
                        isDefault = uc.IsDefault,
                        isActive = uc.IsActive
                    }).ToList(),
                    loginWillUse = userCompaniesList.Any() 
                        ? new {
                            source = "UserCompany table",
                            companyId = (userCompaniesList.FirstOrDefault(uc => uc.IsDefault) ?? userCompaniesList.First()).CompanyId,
                            role = (userCompaniesList.FirstOrDefault(uc => uc.IsDefault) ?? userCompaniesList.First()).Role.ToString()
                        }
                        : new {
                            source = "User table (legacy)",
                            companyId = user.CompanyId,
                            role = (user.Role ?? UserRole.SDR).ToString()
                        }
                };

                return Json(new { success = true, data = diagnosis });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error diagnosing user role for {UserId}", userId);
                return Json(new { success = false, message = "Failed to diagnose user role" });
            }
        }

        [HttpPost]
        public async Task<IActionResult> ResendWelcomeEmail(Guid userId, bool resetPassword = false)
        {
            try
            {
                var user = await _userRepository.GetByIdAsync(userId);
                if (user == null)
                {
                    return Json(new { success = false, message = "User not found" });
                }

                if (string.IsNullOrEmpty(user.ContactEmail))
                {
                    return Json(new { success = false, message = "User has no email address" });
                }

                // Check if user has logged in before
                if (user.LastLoginDate.HasValue && !resetPassword)
                {
                    return Json(new { 
                        success = false, 
                        requireConfirmation = true,
                        message = "This user has logged in before and may have changed their password. Resending will generate a NEW password and invalidate their current one. Do you want to continue?",
                        lastLogin = user.LastLoginDate.Value.ToString("yyyy-MM-dd HH:mm")
                    });
                }

                // Generate new temporary password
                var temporaryPassword = PasswordHelper.GenerateTemporaryPassword();
                var passwordHash = PasswordHelper.HashPassword(temporaryPassword);

                // Update user's password
                user.PasswordHash = passwordHash;
                await _userRepository.UpdateAsync(user);

                // Send welcome email with new credentials
                var baseUrl = _configuration["ApplicationSettings:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}";
                var loginUrl = $"{baseUrl}/Auth/Login";
                await _emailService.SendWelcomeEmailAsync(
                    user.ContactEmail,
                    user.FullName ?? "User",
                    loginUrl,
                    temporaryPassword,
                    user.Id,
                    user.CompanyId
                );

                var logMessage = resetPassword 
                    ? "Password reset and welcome email resent to {Email} for user {UserId}" 
                    : "Welcome email resent to {Email} for user {UserId}";
                _logger.LogInformation(logMessage, user.ContactEmail, userId);
                
                var successMessage = resetPassword
                    ? "Password has been reset and new credentials sent via email"
                    : "Welcome email resent successfully with new credentials";
                
                return Json(new { success = true, message = successMessage });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error resending welcome email for user {UserId}", userId);
                return Json(new { success = false, message = "Failed to resend welcome email" });
            }
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Import()
        {
            _logger.LogInformation("Import endpoint called");
            
            var file = Request.Form.Files.FirstOrDefault();
            var companyIdStr = Request.Form["companyId"].FirstOrDefault();
            
            if (file == null || file.Length == 0)
            {
                return BadRequest(new { success = false, message = "No file uploaded. Please select a CSV or Excel file." });
            }

            if (string.IsNullOrEmpty(companyIdStr) || !Guid.TryParse(companyIdStr, out Guid companyId) || companyId == Guid.Empty)
            {
                return BadRequest(new { success = false, message = "Company ID is required for user import." });
            }

            try
            {
                var users = new List<User>();
                var extension = Path.GetExtension(file.FileName).ToLower();

                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);
                    stream.Position = 0;

                    if (extension == ".csv")
                    {
                        users = ParseCsv(stream, companyId);
                    }
                    else if (extension == ".xlsx" || extension == ".xls")
                    {
                        users = ParseExcel(stream, companyId);
                    }
                    else
                    {
                        return BadRequest(new { success = false, message = $"Invalid file format '{extension}'. Only CSV (.csv) and Excel (.xlsx, .xls) files are supported." });
                    }
                }

                if (!users.Any())
                {
                    return BadRequest(new { success = false, message = "No valid users found in the file. Please ensure the file has a header row and at least one data row with Full Name and Email." });
                }

                // Check for existing and new users
                var newUsers = new List<User>();
                var existingUserInvites = new List<(User user, UserRole role)>();
                var alreadyOnboarded = new List<string>();
                
                foreach (var user in users)
                {
                    var existingUser = await _userRepository.GetByEmailGlobalAsync(user.ContactEmail);
                    
                    if (existingUser != null)
                    {
                        // Check if already onboarded to this company
                        var hasAccess = await _userCompanyRepository.UserHasAccessToCompanyAsync(existingUser.Id, companyId);
                        
                        if (hasAccess)
                        {
                            alreadyOnboarded.Add(user.ContactEmail);
                        }
                        else
                        {
                            existingUserInvites.Add((existingUser, user.Role ?? UserRole.SDR));
                        }
                    }
                    else
                    {
                        newUsers.Add(user);
                    }
                }

                if (alreadyOnboarded.Any())
                {
                    return BadRequest(new { success = false, message = $"The following users are already onboarded to this company: {string.Join(", ", alreadyOnboarded)}" });
                }

                // Process new users
                var successCount = 0;
                var emailFailures = new List<string>();
                
                foreach (var user in newUsers)
                {
                    // Generate temporary password for each user
                    var temporaryPassword = PasswordHelper.GenerateTemporaryPassword();
                    user.PasswordHash = PasswordHelper.HashPassword(temporaryPassword);
                    user.IsActive = true;
                    
                    var createdUser = await _userRepository.CreateAsync(user);
                    
                    // Create UserCompany entry
                    var userCompany = new UserCompany
                    {
                        UserId = createdUser.Id,
                        CompanyId = companyId,
                        Role = user.Role ?? UserRole.SDR,
                        IsDefault = true,
                        IsActive = true
                    };
                    await _userCompanyRepository.CreateAsync(userCompany);
                    
                    successCount++;

                    // Try to send welcome email
                    try
                    {
                        var baseUrl = _configuration["ApplicationSettings:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}";
                        var loginUrl = $"{baseUrl}/Auth/Login";
                        await _emailService.SendWelcomeEmailAsync(
                            user.ContactEmail,
                            user.FullName ?? "User",
                            loginUrl,
                            temporaryPassword,
                            createdUser.Id,
                            companyId
                        );
                    }
                    catch (Exception emailEx)
                    {
                        _logger.LogError(emailEx, "Failed to send welcome email to {Email} during import", user.ContactEmail);
                        emailFailures.Add(user.ContactEmail);
                    }
                }

                // Process existing user invitations
                var inviteCount = 0;
                foreach (var (existingUser, role) in existingUserInvites)
                {
                    var userCompany = new UserCompany
                    {
                        UserId = existingUser.Id,
                        CompanyId = companyId,
                        Role = role,
                        IsDefault = false,
                        IsActive = true
                    };
                    await _userCompanyRepository.CreateAsync(userCompany);
                    inviteCount++;

                    // Send invitation email
                    try
                    {
                        var baseUrl = _configuration["ApplicationSettings:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}";
                        var loginUrl = $"{baseUrl}/Auth/Login";
                        await _emailService.SendCompanyInvitationEmailAsync(
                            existingUser.ContactEmail,
                            existingUser.FullName ?? "User",
                            loginUrl,
                            companyId,
                            existingUser.Id
                        );
                    }
                    catch (Exception emailEx)
                    {
                        _logger.LogError(emailEx, "Failed to send invitation email to {Email} during import", existingUser.ContactEmail);
                        emailFailures.Add(existingUser.ContactEmail);
                    }
                }

                var message = $"{successCount} new user(s) created";
                if (inviteCount > 0)
                {
                    message += $", {inviteCount} existing user(s) invited to company";
                }
                if (emailFailures.Any())
                {
                    message += $". Warning: Failed to send welcome emails to {emailFailures.Count} user(s). Use the Resend button to retry.";
                }

                _logger.LogInformation($"Successfully imported {successCount} users");
                return Json(new { success = true, message = message, count = successCount });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error importing users");
                return StatusCode(500, new { success = false, message = "Error importing users", error = ex.Message });
            }
        }

        private List<User> ParseCsv(Stream stream, Guid companyId)
        {
            var users = new List<User>();
            
            stream.Position = 0;
            var bom = new byte[2];
            stream.Read(bom, 0, 2);
            stream.Position = 0;
            
            var encoding = Encoding.UTF8;
            if (bom[0] == 0xFF && bom[1] == 0xFE)
            {
                encoding = Encoding.Unicode;
            }
            else if (bom[0] == 0xFE && bom[1] == 0xFF)
            {
                encoding = Encoding.BigEndianUnicode;
            }
            
            using (var reader = new StreamReader(stream, encoding))
            {
                var headerLine = reader.ReadLine();
                
                if (string.IsNullOrEmpty(headerLine)) 
                {
                    return users;
                }

                var headers = ParseCsvLine(headerLine).Select(h => h.Trim().Trim('"').ToLower()).ToArray();

                while (!reader.EndOfStream)
                {
                    var line = reader.ReadLine();
                    
                    if (string.IsNullOrEmpty(line))
                    {
                        continue;
                    }

                    var values = ParseCsvLine(line).Select(v => v.Trim().Trim('"')).ToArray();
                    
                    var user = MapUserFromRow(headers, values, companyId);
                    if (user != null)
                    {
                        users.Add(user);
                    }
                }
            }
            return users;
        }

        private string[] ParseCsvLine(string line)
        {
            int tabCount = line.Count(c => c == '\t');
            int commaCount = line.Count(c => c == ',');
            
            if (tabCount > 0 && tabCount > commaCount)
            {
                return line.Split('\t')
                    .Select(v => v.Trim().Trim('"'))
                    .ToArray();
            }
            
            var values = new List<string>();
            var currentValue = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (c == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (c == ',' && !inQuotes)
                {
                    values.Add(currentValue.ToString());
                    currentValue.Clear();
                }
                else
                {
                    currentValue.Append(c);
                }
            }

            values.Add(currentValue.ToString());
            return values.ToArray();
        }

        private List<User> ParseExcel(Stream stream, Guid companyId)
        {
            var users = new List<User>();
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            using (var package = new ExcelPackage(stream))
            {
                var worksheet = package.Workbook.Worksheets[0];
                var rowCount = worksheet.Dimension?.Rows ?? 0;
                var colCount = worksheet.Dimension?.Columns ?? 0;

                if (rowCount < 2) return users;

                var headers = new string[colCount];
                for (int col = 1; col <= colCount; col++)
                {
                    headers[col - 1] = worksheet.Cells[1, col].Text.Trim().ToLower();
                }

                for (int row = 2; row <= rowCount; row++)
                {
                    var values = new string[colCount];
                    for (int col = 1; col <= colCount; col++)
                    {
                        values[col - 1] = worksheet.Cells[row, col].Text.Trim();
                    }

                    var user = MapUserFromRow(headers, values, companyId);
                    if (user != null)
                    {
                        users.Add(user);
                    }
                }
            }

            return users;
        }

        private User? MapUserFromRow(string[] headers, string[] values, Guid companyId)
        {
            var fullName = GetValue(headers, values, "full name", "fullname", "name");
            var email = GetValue(headers, values, "contact email", "email");

            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email))
            {
                return null;
            }

            var user = new User
            {
                CompanyId = companyId,
                FullName = fullName,
                ContactEmail = email,
                ContactPhone = GetValue(headers, values, "contact phone", "phone"),
                Zone = GetValue(headers, values, "zone"),
                Area = GetValue(headers, values, "area"),
                Designation = GetValue(headers, values, "designation"),
                Department = GetValue(headers, values, "department"),
                Status = "Active"
            };

            // Parse Role
            var roleStr = GetValue(headers, values, "role");
            if (!string.IsNullOrWhiteSpace(roleStr) && int.TryParse(roleStr, out int roleInt))
            {
                if (Enum.IsDefined(typeof(UserRole), roleInt))
                {
                    user.Role = (UserRole)roleInt;
                }
            }

            return user;
        }

        private string GetValue(string[] headers, string[] values, params string[] possibleNames)
        {
            foreach (var name in possibleNames)
            {
                var index = Array.FindIndex(headers, h => h == name.ToLower());
                if (index >= 0 && index < values.Length)
                {
                    return values[index];
                }
            }
            return string.Empty;
        }

        // GET: /api/users/current-role
        [HttpGet]
        [Route("api/users/current-role")]
        public IActionResult GetCurrentUserRole()
        {
            try
            {
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                return Json(new { success = true, role = userRole, userId = userId });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error getting user role" });
            }
        }

        // GET: /api/users/managers - list all managers in company (Admin only)
        [HttpGet]
        [Route("api/users/managers")]
        [RoleAuthorize("Admin")]
        public async Task<IActionResult> GetManagers()
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                var managerRoles = new[] { UserRole.CMO, UserRole.CSO };
                var managers = await _context.Users
                    .Where(u => !u.IsDeleted && u.IsActive && u.CompanyId == companyId && managerRoles.Contains(u.Role.Value))
                    .Select(u => new { id = u.Id, fullName = u.FullName, role = u.Role.ToString() })
                    .ToListAsync();

                return Json(new { success = true, data = managers });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving managers", error = ex.Message });
            }
        }

        // GET: /api/users/sdrs - list all SDRs in company (Admin only)
        // Excludes SDRs already assigned to any manager
        [HttpGet]
        [Route("api/users/sdrs")]
        [RoleAuthorize("Admin")]
        public async Task<IActionResult> GetSdrs()
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                // Get all SDR IDs that are already assigned to any manager in this company
                var assignedSdrIds = await _context.ManagerSdrAssignments
                    .Where(a => a.CompanyId == companyId)
                    .Select(a => a.SdrUserId)
                    .ToListAsync();

                // Get only unassigned SDRs
                var sdrs = await _context.Users
                    .Where(u => !u.IsDeleted && u.IsActive && u.CompanyId == companyId && u.Role == UserRole.SDR && !assignedSdrIds.Contains(u.Id))
                    .Select(u => new { id = u.Id, fullName = u.FullName })
                    .ToListAsync();

                return Json(new { success = true, data = sdrs });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving SDRs", error = ex.Message });
            }
        }

        // GET: /api/users/{managerId}/assigned-sdrs - get SDRs assigned to a manager
        [HttpGet]
        [Route("api/users/{managerId:guid}/assigned-sdrs")]
        [RoleAuthorize("Admin")]
        public async Task<IActionResult> GetAssignedSdrs(Guid managerId)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                var assignments = await _context.ManagerSdrAssignments
                    .Include(a => a.Sdr)
                    .Where(a => a.ManagerUserId == managerId && a.CompanyId == companyId)
                    .Select(a => new { id = a.SdrUserId, fullName = a.Sdr.FullName, assignedAt = a.AssignedAt })
                    .ToListAsync();

                return Json(new { success = true, data = assignments });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving assignments", error = ex.Message });
            }
        }

        // POST: /api/users/assign-sdr - assign SDR to manager (Admin only)
        [HttpPost]
        [Route("api/users/assign-sdr")]
        [RoleAuthorize("Admin")]
        public async Task<IActionResult> AssignSdrToManager([FromBody] AssignSdrRequest request)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                // Check if SDR is already assigned to ANY manager in this company
                var existingAssignment = await _context.ManagerSdrAssignments
                    .Include(a => a.Manager)
                    .FirstOrDefaultAsync(a => a.SdrUserId == request.SdrId && a.CompanyId == companyId);

                if (existingAssignment != null)
                {
                    var managerName = existingAssignment.Manager?.FullName ?? "another manager";
                    return Json(new { 
                        success = false, 
                        message = $"This SDR is already assigned to {managerName}. Please unassign them first before assigning to a different manager." 
                    });
                }

                var assignment = new CRM.Core.Models.ManagerSdrAssignment
                {
                    ManagerUserId = request.ManagerId,
                    SdrUserId = request.SdrId,
                    CompanyId = companyId,
                    AssignedAt = DateTime.UtcNow
                };
                _context.ManagerSdrAssignments.Add(assignment);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "SDR assigned successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error assigning SDR", error = ex.Message });
            }
        }

        // DELETE: /api/users/unassign-sdr - remove SDR from manager (Admin only)
        [HttpDelete]
        [Route("api/users/unassign-sdr")]
        [RoleAuthorize("Admin")]
        public async Task<IActionResult> UnassignSdr([FromBody] AssignSdrRequest request)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                var assignment = await _context.ManagerSdrAssignments
                    .FirstOrDefaultAsync(a => a.ManagerUserId == request.ManagerId && a.SdrUserId == request.SdrId && a.CompanyId == companyId);

                if (assignment == null)
                    return Json(new { success = false, message = "Assignment not found" });

                _context.ManagerSdrAssignments.Remove(assignment);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "SDR unassigned successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error unassigning SDR", error = ex.Message });
            }
        }

        // POST: /api/users/{id}/change-role - change user role SDR↔Manager (Admin only)
        [HttpPost]
        [Route("api/users/{id:guid}/change-role")]
        [RoleAuthorize("Admin")]
        public async Task<IActionResult> ChangeUserRole(Guid id, [FromBody] ChangeRoleRequest request)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == id && u.CompanyId == companyId && !u.IsDeleted);
                if (user == null)
                    return Json(new { success = false, message = "User not found" });

                if (!Enum.TryParse<UserRole>(request.NewRole, true, out var newRole))
                    return Json(new { success = false, message = "Invalid role. Valid roles: SDR, CMO, CSO" });

                if (newRole == UserRole.Admin)
                    return Json(new { success = false, message = "Cannot promote to Admin via this endpoint" });

                var oldRole = user.Role;
                user.Role = newRole;

                // Also update UserCompany record
                var userCompany = await _context.UserCompanies
                    .FirstOrDefaultAsync(uc => uc.UserId == id && uc.CompanyId == companyId);
                if (userCompany != null)
                    userCompany.Role = newRole;

                // If demoting from Manager to SDR, remove all their SDR assignments
                if ((oldRole == UserRole.CMO || oldRole == UserRole.CSO) && newRole == UserRole.SDR)
                {
                    var assignments = await _context.ManagerSdrAssignments
                        .Where(a => a.ManagerUserId == id && a.CompanyId == companyId)
                        .ToListAsync();
                    _context.ManagerSdrAssignments.RemoveRange(assignments);
                }

                await _context.SaveChangesAsync();
                return Json(new { success = true, message = $"Role changed to {newRole} successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error changing role", error = ex.Message });
            }
        }
    }

    public class AssignSdrRequest
    {
        public Guid ManagerId { get; set; }
        public Guid SdrId { get; set; }
    }

    public class ChangeRoleRequest
    {
        public string NewRole { get; set; } = string.Empty;
    }
}
