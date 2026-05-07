using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using CRM.Application.DTOs;
using CRM.Application.Helpers;
using CRM.Core.Models;
using CRM.DataAccess.Repositories;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using System.Net.Mail;
using System.Net;
using System.ComponentModel.DataAnnotations;
using CRM.Application.Services.FileManagement.Interfaces;

namespace CRM.Application.Controllers
{
    public class AuthController : Controller
    {
        private readonly IUserRepository _userRepository;
        private readonly ILogger<AuthController> _logger;
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly CRM.DataAccess.Repositories.Interfaces.IUserCompanyRepository _userCompanyRepository;
        private readonly IFolderService _folderService;

        // In-memory OTP storage (in production, use Redis or database)
        private static Dictionary<string, (string Otp, DateTime Expiry)> _otpStorage = new();
        private static Dictionary<string, (string Otp, DateTime Expiry)> _passwordResetOtpStorage = new();

        public AuthController(
            IUserRepository userRepository,
            ILogger<AuthController> logger,
            AppDbContext context,
            IConfiguration configuration,
            CRM.DataAccess.Repositories.Interfaces.IUserCompanyRepository userCompanyRepository,
            IFolderService folderService)
        {
            _userRepository = userRepository;
            _logger = logger;
            _context = context;
            _configuration = configuration;
            _userCompanyRepository = userCompanyRepository;
            _folderService = folderService;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
                {
                    return Json(new { success = false, message = "Email and password are required" });
                }

                // First, check if user exists in local database
                var allUsers = await _userRepository.GetAllAsync();
                var localUser = allUsers.FirstOrDefault(u => 
                    !string.IsNullOrEmpty(u.ContactEmail) && 
                    u.ContactEmail.ToLower() == request.Email.ToLower());

                if (localUser == null)
                {
                    _logger.LogWarning("Login attempt for non-existent user: {Email}. User needs to complete registration first.", request.Email);
                    return Json(new { success = false, message = "Account not found. Please complete registration first." });
                }

                if (string.IsNullOrEmpty(localUser.PasswordHash))
                {
                    _logger.LogWarning("User {Email} has no password hash", request.Email);
                    return Json(new { success = false, message = "Invalid email or password" });
                }

                if (!PasswordHelper.VerifyPassword(request.Password, localUser.PasswordHash))
                {
                    _logger.LogWarning("Invalid password attempt for user: {Email}", request.Email);
                    return Json(new { success = false, message = "Invalid email or password" });
                }

                if (!localUser.IsActive)
                {
                    return Json(new { success = false, message = "Your account is inactive. Please contact administrator." });
                }

                // Get user's companies - check if multi-company setup exists
                var userCompanies = await _userCompanyRepository.GetUserCompaniesAsync(localUser.Id);
                var userCompaniesList = userCompanies.ToList();

                _logger.LogInformation("User {Email} (ID: {UserId}) has {Count} company associations", 
                    request.Email, localUser.Id, userCompaniesList.Count);
                
                foreach (var uc in userCompaniesList)
                {
                    _logger.LogInformation("  - Company: {CompanyId} ({CompanyName}), Role: {Role}, IsDefault: {IsDefault}", 
                        uc.CompanyId, uc.Company?.CompanyName ?? "Unknown", uc.Role, uc.IsDefault);
                }

                Guid loginCompanyId;
                CRM.Core.Enums.UserRole loginRole;

                if (userCompaniesList.Any())
                {
                    // Multi-company setup: Use default company or first company
                    var defaultCompany = userCompaniesList.FirstOrDefault(uc => uc.IsDefault) 
                                        ?? userCompaniesList.First();
                    loginCompanyId = defaultCompany.CompanyId;
                    loginRole = defaultCompany.Role;
                    
                    _logger.LogInformation("User {Email} logging in with multi-company setup. Company: {CompanyId} ({CompanyName}), Role: {Role}, IsDefault: {IsDefault}", 
                        request.Email, loginCompanyId, defaultCompany.Company?.CompanyName ?? "Unknown", loginRole, defaultCompany.IsDefault);
                }
                else
                {
                    // Legacy single-company setup: Use User.CompanyId and User.Role
                    loginCompanyId = localUser.CompanyId;
                    loginRole = localUser.Role ?? CRM.Core.Enums.UserRole.SDR;
                    
                    _logger.LogInformation("User {Email} logging in with legacy single-company setup. Company: {CompanyId}, Role: {Role} (from User table)", 
                        request.Email, loginCompanyId, loginRole);
                }

                // Update last login
                localUser.LastLoginDate = DateTime.UtcNow;
                await _userRepository.UpdateAsync(localUser);

                // Create claims
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, localUser.Id.ToString()),
                    new Claim(ClaimTypes.Name, localUser.FullName ?? localUser.ContactEmail ?? "User"),
                    new Claim(ClaimTypes.Email, localUser.ContactEmail ?? string.Empty),
                    new Claim("CompanyId", loginCompanyId.ToString()),
                    new Claim(ClaimTypes.Role, loginRole.ToString())
                };

                var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var authProperties = new AuthenticationProperties
                {
                    IsPersistent = request.RememberMe,
                    ExpiresUtc = request.RememberMe ? DateTimeOffset.UtcNow.AddDays(30) : DateTimeOffset.UtcNow.AddHours(8)
                };

                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(claimsIdentity),
                    authProperties);

                // Store user information in cookies (similar to OKR sample)
                var cookieOptions = new CookieOptions
                {
                    HttpOnly = false, // Allow JavaScript access for client-side usage
                    Secure = false,
                    SameSite = SameSiteMode.Lax,
                    Expires = request.RememberMe ? DateTimeOffset.UtcNow.AddDays(30) : DateTimeOffset.UtcNow.AddHours(8)
                };

                Response.Cookies.Append("UserId", localUser.Id.ToString(), cookieOptions);
                Response.Cookies.Append("ComId", loginCompanyId.ToString(), cookieOptions);
                Response.Cookies.Append("UserEmail", localUser.ContactEmail ?? "", cookieOptions);
                Response.Cookies.Append("UserName", localUser.FullName ?? "", cookieOptions);

                _logger.LogInformation("User {Email} logged in successfully. CompanyId: {CompanyId}, Role: {Role}",
                    request.Email, loginCompanyId, loginRole);

                // Ensure user has a default "My Files" folder
                try
                {
                    await _folderService.EnsureUserDefaultFolderAsync(localUser.Id.ToString(), loginCompanyId);
                }
                catch (Exception folderEx)
                {
                    _logger.LogWarning(folderEx, "Could not ensure default folder for user {UserId}", localUser.Id);
                }

                // Determine redirect URL based on role
                string redirectUrl = Url.Action("Index", "Dashboard");
                if (loginRole == CRM.Core.Enums.UserRole.SDR)
                {
                    redirectUrl = Url.Action("SDR", "Dashboard");
                }

                return Json(new { 
                    success = true, 
                    message = "Login successful",
                    userId = localUser.Id.ToString(),
                    companyId = loginCompanyId.ToString(),
                    userName = localUser.FullName,
                    userEmail = localUser.ContactEmail,
                    redirectUrl = redirectUrl
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during login for {Email}", request.Email);
                return Json(new { success = false, message = "An error occurred during login. Please try again." });
            }
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterDto model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var emailExists = await _userRepository.EmailExistsAsync(model.Email.ToLower());
                if (emailExists)
                {
                    ModelState.AddModelError("Email", "This email is already registered.");
                    return View(model);
                }

                var user = new User
                {
                    FullName = model.FullName,
                    ContactEmail = model.Email.ToLower(),
                    ContactPhone = model.ContactPhone,
                    Designation = model.Designation,
                    Zone = model.Zone,
                    Role = model.Role,
                    CompanyId = model.CompanyId,
                    PasswordHash = PasswordHelper.HashPassword(model.Password),
                    Status = "Active",
                    IsActive = true
                };

                await _userRepository.CreateAsync(user);

                _logger.LogInformation("New user registered: {Email}", model.Email);

                TempData["SuccessMessage"] = "Registration successful! Please login with your credentials.";
                return RedirectToAction(nameof(Login));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during registration for {Email}", model.Email);
                ModelState.AddModelError(string.Empty, "An error occurred during registration. Please try again.");
                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            _logger.LogInformation("User logged out");
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> CheckEmail(string email)
        {
            var exists = await _userRepository.EmailExistsAsync(email.ToLower());
            return Json(!exists);
        }

        // Diagnostic endpoint to test password hashing
        [HttpGet]
        public IActionResult TestPasswordHash(string password = "Test123!")
        {
            try
            {
                var hash = PasswordHelper.HashPassword(password);
                var verify = PasswordHelper.VerifyPassword(password, hash);
                
                return Json(new
                {
                    success = true,
                    password = password,
                    hashLength = hash?.Length ?? 0,
                    hashSample = hash?.Substring(0, Math.Min(20, hash?.Length ?? 0)),
                    verifyResult = verify
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    error = ex.Message,
                    stackTrace = ex.StackTrace
                });
            }
        }

        // ============================================
        // Multi-Step Registration Flow
        // ============================================

        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        // Step 1: Send OTP to email
        [HttpPost]
        public async Task<IActionResult> SendVerificationCode([FromBody] EmailVerificationRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Email))
                {
                    return Json(new { success = false, message = "Email is required" });
                }

                // Check if email already exists
                var emailExists = await _userRepository.EmailExistsAsync(request.Email.ToLower());
                if (emailExists)
                {
                    return Json(new { success = false, message = "This email is already registered. Please login instead." });
                }

                // Generate 7-digit OTP
                var otp = new Random().Next(1000000, 9999999).ToString();
                
                // Store OTP with 10 minute expiry
                _otpStorage[request.Email.ToLower()] = (otp, DateTime.UtcNow.AddMinutes(10));

                // Send OTP via email
                await SendOtpEmail(request.Email, otp);

                _logger.LogInformation("OTP sent to {Email}. OTP: {Otp} (Check console if email not received)", request.Email, otp);

                return Json(new { success = true, message = "Verification code sent to your email" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending OTP to {Email}", request.Email);
                return Json(new { success = false, message = "Failed to send verification code. Please try again." });
            }
        }

        // Step 2: Verify OTP
        [HttpPost]
        public IActionResult VerifyOtp([FromBody] OtpVerificationRequest request)
        {
            try
            {
                var email = request.Email.ToLower();

                if (!_otpStorage.ContainsKey(email))
                {
                    return Json(new { success = false, message = "No verification code found. Please request a new one." });
                }

                var (storedOtp, expiry) = _otpStorage[email];

                if (DateTime.UtcNow > expiry)
                {
                    _otpStorage.Remove(email);
                    return Json(new { success = false, message = "Verification code has expired. Please request a new one." });
                }

                if (storedOtp != request.Otp)
                {
                    return Json(new { success = false, message = "Invalid verification code" });
                }

                // Mark as verified (keep in storage for password step)
                return Json(new { success = true, message = "Email verified successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying OTP");
                return Json(new { success = false, message = "Verification failed. Please try again." });
            }
        }

        // Step 3: Validate password (no storage yet)
        [HttpPost]
        public IActionResult ValidatePassword([FromBody] PasswordValidationRequest request)
        {
            try
            {
                var errors = new List<string>();

                if (request.Password.Length < 8)
                    errors.Add("Password must be at least 8 characters");
                
                if (!request.Password.Any(char.IsLower))
                    errors.Add("Password must contain at least one lowercase character");
                
                if (!request.Password.Any(char.IsUpper))
                    errors.Add("Password must contain at least one uppercase character");
                
                if (!request.Password.Any(c => char.IsDigit(c) || char.IsSymbol(c) || char.IsPunctuation(c) || char.IsWhiteSpace(c)))
                    errors.Add("Password must contain at least one number, symbol, or whitespace");

                if (errors.Any())
                {
                    return Json(new { success = false, errors = errors });
                }

                return Json(new { success = true, message = "Password is valid" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating password");
                return Json(new { success = false, message = "Validation failed" });
            }
        }

        // Step 4: Get company info from website
        [HttpPost]
        public async Task<IActionResult> GetCompanyInfo([FromBody] CompanyWebsiteRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Website))
                {
                    return Json(new { success = false, message = "Website URL is required" });
                }

                // Extract domain from URL
                var uri = new Uri(request.Website.StartsWith("http") ? request.Website : "https://" + request.Website);
                var domain = uri.Host.Replace("www.", "");

                // Try to find company by website or email domain
                var company = await _context.Companies
                    .Where(c => !c.IsDeleted && 
                           (c.WebsiteUrl.Contains(domain) || c.Email.Contains(domain)))
                    .FirstOrDefaultAsync();

                if (company != null)
                {
                    return Json(new
                    {
                        success = true,
                        found = true,
                        company = new
                        {
                            id = company.Id,
                            name = company.CompanyName,
                            industry = company.BusinessType?.ToString() ?? "B2B",
                            size = "51 to 200", // Default or calculate from data
                            address = company.PrimaryAddress
                        }
                    });
                }

                // If not found, return suggested data based on domain
                return Json(new
                {
                    success = true,
                    found = false,
                    suggested = new
                    {
                        name = domain.Split('.')[0].ToUpper(),
                        industry = "B2B",
                        size = "51 to 200"
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting company info");
                return Json(new { success = false, message = "Failed to retrieve company information" });
            }
        }

        // Step 5: Complete registration
        [HttpPost]
        public async Task<IActionResult> CompleteRegistration([FromBody] CompleteRegistrationRequest request)
        {
            try
            {
                _logger.LogInformation("Starting registration for email: {Email}", request.Email);

                // Verify email was verified
                if (!_otpStorage.ContainsKey(request.Email.ToLower()))
                {
                    _logger.LogWarning("Email not verified: {Email}", request.Email);
                    return Json(new { success = false, message = "Email verification required" });
                }

                // Check if email already exists (double-check)
                var emailExists = await _userRepository.EmailExistsAsync(request.Email.ToLower());
                if (emailExists)
                {
                    _logger.LogWarning("Email already exists: {Email}", request.Email);
                    return Json(new { success = false, message = "Email already registered" });
                }

                Guid companyId;

                // Handle company creation or selection
                if (request.CreateNewCompany)
                {
                    _logger.LogInformation("Creating new company: {CompanyName}", request.CompanyName);

                    // Create new company
                    var newCompany = new Company
                    {
                        Id = Guid.NewGuid(),
                        CompanyName = request.CompanyName,
                        BusinessType = Enum.TryParse<CRM.Core.Enums.BusinessType>(request.Industry, out var bt) ? bt : CRM.Core.Enums.BusinessType.B2B,
                        WebsiteUrl = request.Website,
                        PrimaryAddress = request.CompanyAddress,
                        Email = request.Email,
                        IsActive = true,
                        IsDeleted = false,
                        DateAdded = DateTime.UtcNow
                    };

                    _context.Companies.Add(newCompany);
                    await _context.SaveChangesAsync();

                    companyId = newCompany.Id;
                    _logger.LogInformation("Company created with ID: {CompanyId}", companyId);
                }
                else if (request.ExistingCompanyId.HasValue)
                {
                    companyId = request.ExistingCompanyId.Value;
                    _logger.LogInformation("Using existing company ID: {CompanyId}", companyId);
                }
                else
                {
                    _logger.LogWarning("No company information provided");
                    return Json(new { success = false, message = "Company information required" });
                }

                // Create user - Don't set Id or DateAdded, let repository handle it
                var user = new User
                {
                    FullName = $"{request.FirstName} {request.LastName}".Trim(),
                    ContactEmail = request.Email.ToLower(),
                    PasswordHash = PasswordHelper.HashPassword(request.Password),
                    CompanyId = companyId,
                    Role = CRM.Core.Enums.UserRole.Admin, // First user is admin
                    Status = "Active"
                };

                _logger.LogInformation("Creating user: {Email} with CompanyId: {CompanyId}, PasswordHash length: {Length}", 
                    user.ContactEmail, user.CompanyId, user.PasswordHash?.Length ?? 0);

                var createdUser = await _userRepository.CreateAsync(user);

                _logger.LogInformation("User created successfully with ID: {UserId}, Email: {Email}, CompanyId: {CompanyId}", 
                    createdUser.Id, createdUser.ContactEmail, createdUser.CompanyId);

                // Create UserCompany entry for multi-company support
                var userCompany = new UserCompany
                {
                    UserId = createdUser.Id,
                    CompanyId = companyId,
                    Role = CRM.Core.Enums.UserRole.Admin,
                    IsDefault = true, // First company is default
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                };

                await _userCompanyRepository.CreateAsync(userCompany);
                _logger.LogInformation("UserCompany entry created for User: {UserId}, Company: {CompanyId}", 
                    createdUser.Id, companyId);

                // Clean up OTP storage
                _otpStorage.Remove(request.Email.ToLower());

                return Json(new { 
                    success = true, 
                    message = "Registration completed successfully",
                    companyId = companyId.ToString(),
                    userId = createdUser.Id.ToString()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error completing registration for {Email}. Error: {Message}, StackTrace: {StackTrace}", 
                    request.Email, ex.Message, ex.StackTrace);
                return Json(new { success = false, message = $"Registration failed: {ex.Message}" });
            }
        }

        // Helper method to send OTP email
        private async Task SendOtpEmail(string email, string otp)
        {
            try
            {
                // Get SMTP settings from configuration
                var smtpHost = _configuration["Email:SmtpHost"];
                var smtpPortStr = _configuration["Email:SmtpPort"];
                var smtpUser = _configuration["Email:SmtpUser"];
                var smtpPass = _configuration["Email:SmtpPassword"];
                var fromEmail = _configuration["Email:FromEmail"];
                var fromName = _configuration["Email:FromName"] ?? "CRM System";
                var enableSslStr = _configuration["Email:EnableSSL"];

                if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpUser) || string.IsNullOrEmpty(smtpPass))
                {
                    // Log OTP to console for development
                    _logger.LogWarning("SMTP not configured. OTP for {Email}: {Otp}", email, otp);
                    Console.WriteLine($"=== OTP CODE FOR {email} ===");
                    Console.WriteLine($"OTP: {otp}");
                    Console.WriteLine($"=========================");
                    return;
                }

                var smtpPort = int.Parse(smtpPortStr ?? "587");
                var enableSsl = bool.Parse(enableSslStr ?? "true");

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(fromEmail ?? smtpUser, fromName),
                    Subject = "Your CRM Verification Code",
                    Body = $@"
                        <html>
                        <body style='font-family: Arial, sans-serif; padding: 20px; background-color: #f9fafb;'>
                            <div style='max-width: 600px; margin: 0 auto; background-color: white; padding: 30px; border-radius: 8px; box-shadow: 0 2px 4px rgba(0,0,0,0.1);'>
                                <h2 style='color: #111827; margin-bottom: 20px;'>Email Verification</h2>
                                <p style='color: #374151; font-size: 16px; line-height: 1.5;'>Thank you for registering with CRM System. Your verification code is:</p>
                                <div style='background-color: #f3f4f6; padding: 20px; border-radius: 8px; text-align: center; margin: 30px 0;'>
                                    <h1 style='color: #4F46E5; letter-spacing: 8px; margin: 0; font-size: 36px;'>{otp}</h1>
                                </div>
                                <p style='color: #6b7280; font-size: 14px; line-height: 1.5;'>This code will expire in 10 minutes.</p>
                                <p style='color: #6b7280; font-size: 14px; line-height: 1.5;'>If you didn't request this code, please ignore this email.</p>
                                <hr style='border: none; border-top: 1px solid #e5e7eb; margin: 30px 0;'>
                                <p style='color: #9ca3af; font-size: 12px; text-align: center;'>© 2024 CRM System. All rights reserved.</p>
                            </div>
                        </body>
                        </html>
                    ",
                    IsBodyHtml = true
                };
                mailMessage.To.Add(email);

                using var smtpClient = new SmtpClient(smtpHost, smtpPort)
                {
                    Credentials = new NetworkCredential(smtpUser, smtpPass),
                    EnableSsl = enableSsl
                };

                await smtpClient.SendMailAsync(mailMessage);
                _logger.LogInformation("OTP email sent successfully to {Email}", email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send OTP email to {Email}", email);
                // Log OTP to console as fallback
                _logger.LogWarning("OTP for {Email}: {Otp}", email, otp);
                Console.WriteLine($"=== OTP CODE FOR {email} (Email Failed) ===");
                Console.WriteLine($"OTP: {otp}");
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine($"=========================");
            }
        }

        // Request DTOs
        public class EmailVerificationRequest
        {
            public required string Email { get; set; }
        }

        public class OtpVerificationRequest
        {
            public required string Email { get; set; }
            public required string Otp { get; set; }
        }

        public class PasswordValidationRequest
        {
            public required string Password { get; set; }
        }

        public class CompanyWebsiteRequest
        {
            public required string Website { get; set; }
        }

        public class CompleteRegistrationRequest
        {
            public required string Email { get; set; }
            public required string Password { get; set; }
            public required string FirstName { get; set; }
            public required string LastName { get; set; }
            public required string Website { get; set; }
            public required string CompanyName { get; set; }
            public required string Industry { get; set; }
            public required string CompanySize { get; set; }
            public required string CompanyAddress { get; set; }
            public bool CreateNewCompany { get; set; }
            public Guid? ExistingCompanyId { get; set; }
        }

        public class LoginRequest
        {
            public required string Email { get; set; }
            public required string Password { get; set; }
            public bool RememberMe { get; set; }
        }

        // ============================================
        // Password Reset Flow
        // ============================================

        // Step 1: Send password reset OTP
        [HttpPost]
        public async Task<IActionResult> SendPasswordResetCode([FromBody] EmailVerificationRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Email))
                {
                    return Json(new { success = false, message = "Email is required" });
                }

                // Check if email exists
                var emailExists = await _userRepository.EmailExistsAsync(request.Email.ToLower());
                if (!emailExists)
                {
                    return Json(new { success = false, message = "No account found with this email address" });
                }

                // Generate 7-digit OTP
                var otp = new Random().Next(1000000, 9999999).ToString();
                
                // Store OTP with 10 minute expiry
                _passwordResetOtpStorage[request.Email.ToLower()] = (otp, DateTime.UtcNow.AddMinutes(10));

                // Send OTP via email
                await SendPasswordResetEmail(request.Email, otp);

                _logger.LogInformation("Password reset OTP sent to {Email}. OTP: {Otp} (Check console if email not received)", request.Email, otp);

                return Json(new { success = true, message = "Verification code sent to your email" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending password reset OTP to {Email}", request.Email);
                return Json(new { success = false, message = "Failed to send verification code. Please try again." });
            }
        }

        // Step 2: Verify password reset OTP
        [HttpPost]
        public IActionResult VerifyPasswordResetCode([FromBody] OtpVerificationRequest request)
        {
            try
            {
                var email = request.Email.ToLower();

                if (!_passwordResetOtpStorage.ContainsKey(email))
                {
                    return Json(new { success = false, message = "No verification code found. Please request a new one." });
                }

                var (storedOtp, expiry) = _passwordResetOtpStorage[email];

                if (DateTime.UtcNow > expiry)
                {
                    _passwordResetOtpStorage.Remove(email);
                    return Json(new { success = false, message = "Verification code has expired. Please request a new one." });
                }

                if (storedOtp != request.Otp)
                {
                    return Json(new { success = false, message = "Invalid verification code" });
                }

                return Json(new { success = true, message = "Code verified successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying password reset OTP");
                return Json(new { success = false, message = "Verification failed. Please try again." });
            }
        }

        // Step 3: Reset password
        [HttpPost]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            try
            {
                var email = request.Email.ToLower();

                // Verify OTP one more time
                if (!_passwordResetOtpStorage.ContainsKey(email))
                {
                    return Json(new { success = false, message = "Session expired. Please start over." });
                }

                var (storedOtp, expiry) = _passwordResetOtpStorage[email];

                if (DateTime.UtcNow > expiry || storedOtp != request.Otp)
                {
                    _passwordResetOtpStorage.Remove(email);
                    return Json(new { success = false, message = "Invalid or expired verification code" });
                }

                // Get user
                var allUsers = await _userRepository.GetAllAsync();
                var user = allUsers.FirstOrDefault(u => 
                    !string.IsNullOrEmpty(u.ContactEmail) && 
                    u.ContactEmail.ToLower() == email);

                if (user == null)
                {
                    return Json(new { success = false, message = "User not found" });
                }

                // Update password with BCrypt hash
                user.PasswordHash = PasswordHelper.HashPassword(request.NewPassword);
                await _userRepository.UpdateAsync(user);

                // Clean up OTP storage
                _passwordResetOtpStorage.Remove(email);

                _logger.LogInformation("Password reset successful for user: {Email}", request.Email);

                return Json(new { success = true, message = "Password reset successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error resetting password for {Email}", request.Email);
                return Json(new { success = false, message = "Failed to reset password. Please try again." });
            }
        }

        // Helper method to send password reset email
        private async Task SendPasswordResetEmail(string email, string otp)
        {
            try
            {
                // Get SMTP settings from configuration
                var smtpHost = _configuration["Email:SmtpHost"];
                var smtpPortStr = _configuration["Email:SmtpPort"];
                var smtpUser = _configuration["Email:SmtpUser"];
                var smtpPass = _configuration["Email:SmtpPassword"];
                var fromEmail = _configuration["Email:FromEmail"];
                var fromName = _configuration["Email:FromName"] ?? "CRM System";
                var enableSslStr = _configuration["Email:EnableSSL"];

                if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpUser) || string.IsNullOrEmpty(smtpPass))
                {
                    // Log OTP to console for development
                    _logger.LogWarning("SMTP not configured. Password Reset OTP for {Email}: {Otp}", email, otp);
                    Console.WriteLine($"=== PASSWORD RESET OTP FOR {email} ===");
                    Console.WriteLine($"OTP: {otp}");
                    Console.WriteLine($"=========================");
                    return;
                }

                var smtpPort = int.Parse(smtpPortStr ?? "587");
                var enableSsl = bool.Parse(enableSslStr ?? "true");

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(fromEmail ?? smtpUser, fromName),
                    Subject = "Password Reset - CRM System",
                    Body = $@"
                        <html>
                        <body style='font-family: Arial, sans-serif; padding: 20px; background-color: #f9fafb;'>
                            <div style='max-width: 600px; margin: 0 auto; background-color: white; padding: 30px; border-radius: 8px; box-shadow: 0 2px 4px rgba(0,0,0,0.1);'>
                                <h2 style='color: #111827; margin-bottom: 20px;'>Password Reset Request</h2>
                                <p style='color: #374151; font-size: 16px; line-height: 1.5;'>You requested to reset your password. Your verification code is:</p>
                                <div style='background-color: #f3f4f6; padding: 20px; border-radius: 8px; text-align: center; margin: 30px 0;'>
                                    <h1 style='color: #4F46E5; letter-spacing: 8px; margin: 0; font-size: 36px;'>{otp}</h1>
                                </div>
                                <p style='color: #6b7280; font-size: 14px; line-height: 1.5;'>This code will expire in 10 minutes.</p>
                                <p style='color: #6b7280; font-size: 14px; line-height: 1.5;'>If you didn't request a password reset, please ignore this email and your password will remain unchanged.</p>
                                <hr style='border: none; border-top: 1px solid #e5e7eb; margin: 30px 0;'>
                                <p style='color: #9ca3af; font-size: 12px; text-align: center;'>© 2024 CRM System. All rights reserved.</p>
                            </div>
                        </body>
                        </html>
                    ",
                    IsBodyHtml = true
                };
                mailMessage.To.Add(email);

                using var smtpClient = new SmtpClient(smtpHost, smtpPort)
                {
                    Credentials = new NetworkCredential(smtpUser, smtpPass),
                    EnableSsl = enableSsl
                };

                await smtpClient.SendMailAsync(mailMessage);
                _logger.LogInformation("Password reset email sent successfully to {Email}", email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send password reset email to {Email}", email);
                // Log OTP to console as fallback
                _logger.LogWarning("Password Reset OTP for {Email}: {Otp}", email, otp);
                Console.WriteLine($"=== PASSWORD RESET OTP FOR {email} (Email Failed) ===");
                Console.WriteLine($"OTP: {otp}");
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine($"=========================");
            }
        }

        public class ResetPasswordRequest
        {
            public required string Email { get; set; }
            public required string Otp { get; set; }
            public required string NewPassword { get; set; }
        }
    }
}
