using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using CRM.Application.ApiModels;
using CRM.Application.Helpers;
using CRM.Core.Models;
using CRM.DataAccess.Repositories;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using System.Net.Mail;
using System.Net;

namespace CRM.Application.Controllers
{
    /// <summary>
    /// API controller for mobile authentication operations
    /// </summary>
    [ApiController]
    [Route("api/auth")]
    [Produces("application/json")]
    public class AuthApiController : ControllerBase
    {
        private readonly IUserRepository _userRepository;
        private readonly ILogger<AuthApiController> _logger;
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly CRM.DataAccess.Repositories.Interfaces.IUserCompanyRepository _userCompanyRepository;
        private readonly CRM.Application.Services.FileManagement.Interfaces.IFolderService _folderService;

        // In-memory OTP storage (shared with AuthController)
        private static Dictionary<string, (string Otp, DateTime Expiry)> _otpStorage = new();
        private static Dictionary<string, (string Otp, DateTime Expiry)> _passwordResetOtpStorage = new();

        public AuthApiController(
            IUserRepository userRepository,
            ILogger<AuthApiController> logger,
            AppDbContext context,
            IConfiguration configuration,
            CRM.DataAccess.Repositories.Interfaces.IUserCompanyRepository userCompanyRepository,
            CRM.Application.Services.FileManagement.Interfaces.IFolderService folderService)
        {
            _userRepository = userRepository;
            _logger = logger;
            _context = context;
            _configuration = configuration;
            _userCompanyRepository = userCompanyRepository;
            _folderService = folderService;
        }

        /// <summary>
        /// Authenticate user and create session
        /// </summary>
        /// <param name="request">Login credentials</param>
        /// <returns>Login response with user information</returns>
        /// <response code="200">Login successful</response>
        /// <response code="400">Invalid request or inactive account</response>
        /// <response code="401">Invalid credentials</response>
        [HttpPost("login")]
        [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
                {
                    return BadRequest(new ErrorResponse { Message = "Email and password are required" });
                }

                // Check if user exists in local database
                var allUsers = await _userRepository.GetAllAsync();
                var localUser = allUsers.FirstOrDefault(u => 
                    !string.IsNullOrEmpty(u.ContactEmail) && 
                    u.ContactEmail.ToLower() == request.Email.ToLower());

                if (localUser == null)
                {
                    _logger.LogWarning("Login attempt for non-existent user: {Email}", request.Email);
                    return Unauthorized(new ErrorResponse { Message = "Invalid email or password" });
                }

                if (string.IsNullOrEmpty(localUser.PasswordHash))
                {
                    _logger.LogWarning("User {Email} has no password hash", request.Email);
                    return Unauthorized(new ErrorResponse { Message = "Invalid email or password" });
                }

                if (!PasswordHelper.VerifyPassword(request.Password, localUser.PasswordHash))
                {
                    _logger.LogWarning("Invalid password attempt for user: {Email}", request.Email);
                    return Unauthorized(new ErrorResponse { Message = "Invalid email or password" });
                }

                if (!localUser.IsActive)
                {
                    return BadRequest(new ErrorResponse { Message = "Your account is inactive. Please contact administrator." });
                }

                // Get user's companies
                var userCompanies = await _userCompanyRepository.GetUserCompaniesAsync(localUser.Id);
                var userCompaniesList = userCompanies.ToList();

                Guid loginCompanyId;
                CRM.Core.Enums.UserRole loginRole;

                if (userCompaniesList.Any())
                {
                    var defaultCompany = userCompaniesList.FirstOrDefault(uc => uc.IsDefault) 
                                        ?? userCompaniesList.First();
                    loginCompanyId = defaultCompany.CompanyId;
                    loginRole = defaultCompany.Role;
                }
                else
                {
                    loginCompanyId = localUser.CompanyId;
                    loginRole = localUser.Role ?? CRM.Core.Enums.UserRole.SDR;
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

                // Store user information in cookies
                var cookieOptions = new CookieOptions
                {
                    HttpOnly = false,
                    Secure = false,
                    SameSite = SameSiteMode.Lax,
                    Expires = request.RememberMe ? DateTimeOffset.UtcNow.AddDays(30) : DateTimeOffset.UtcNow.AddHours(8)
                };

                Response.Cookies.Append("UserId", localUser.Id.ToString(), cookieOptions);
                Response.Cookies.Append("ComId", loginCompanyId.ToString(), cookieOptions);
                Response.Cookies.Append("UserEmail", localUser.ContactEmail ?? "", cookieOptions);
                Response.Cookies.Append("UserName", localUser.FullName ?? "", cookieOptions);

                _logger.LogInformation("User {Email} logged in successfully via API", request.Email);

                // Ensure user has default folder
                try
                {
                    await _folderService.EnsureUserDefaultFolderAsync(localUser.Id.ToString(), loginCompanyId);
                }
                catch (Exception folderEx)
                {
                    _logger.LogWarning(folderEx, "Could not ensure default folder for user {UserId}", localUser.Id);
                }

                // Generate JWT token
                var jwtToken = GenerateJwtToken(claimsIdentity);

                // Determine redirect URL
                string redirectUrl = "/Dashboard/Index";
                if (loginRole == CRM.Core.Enums.UserRole.SDR)
                {
                    redirectUrl = "/Dashboard/SDR";
                }

                return Ok(new LoginResponse
                {
                    Success = true,
                    Message = "Login successful",
                    Token = jwtToken,
                    UserId = localUser.Id.ToString(),
                    CompanyId = loginCompanyId.ToString(),
                    UserName = localUser.FullName,
                    UserEmail = localUser.ContactEmail,
                    RedirectUrl = redirectUrl
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during API login for {Email}", request.Email);
                return StatusCode(500, new ErrorResponse { Message = "An error occurred during login. Please try again." });
            }
        }

        /// <summary>
        /// Send verification code to email for registration
        /// </summary>
        /// <param name="request">Email address</param>
        /// <returns>Success or error response</returns>
        /// <response code="200">Verification code sent successfully</response>
        /// <response code="400">Email already registered or invalid</response>
        [HttpPost("send-verification-code")]
        [ProducesResponseType(typeof(SuccessResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> SendVerificationCode([FromBody] EmailRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Email))
                {
                    return BadRequest(new ErrorResponse { Message = "Email is required" });
                }

                var emailExists = await _userRepository.EmailExistsAsync(request.Email.ToLower());
                if (emailExists)
                {
                    return BadRequest(new ErrorResponse { Message = "This email is already registered. Please login instead." });
                }

                var otp = new Random().Next(1000000, 9999999).ToString();
                _otpStorage[request.Email.ToLower()] = (otp, DateTime.UtcNow.AddMinutes(10));

                await SendOtpEmail(request.Email, otp);

                _logger.LogInformation("OTP sent to {Email} via API", request.Email);

                return Ok(new SuccessResponse { Message = "Verification code sent to your email" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending OTP to {Email}", request.Email);
                return StatusCode(500, new ErrorResponse { Message = "Failed to send verification code. Please try again." });
            }
        }

        /// <summary>
        /// Verify OTP code for registration
        /// </summary>
        /// <param name="request">Email and OTP</param>
        /// <returns>Success or error response</returns>
        /// <response code="200">OTP verified successfully</response>
        /// <response code="400">Invalid or expired OTP</response>
        [HttpPost("verify-otp")]
        [ProducesResponseType(typeof(SuccessResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        public IActionResult VerifyOtp([FromBody] OtpRequest request)
        {
            try
            {
                var email = request.Email.ToLower();

                if (!_otpStorage.ContainsKey(email))
                {
                    return BadRequest(new ErrorResponse { Message = "No verification code found. Please request a new one." });
                }

                var (storedOtp, expiry) = _otpStorage[email];

                if (DateTime.UtcNow > expiry)
                {
                    _otpStorage.Remove(email);
                    return BadRequest(new ErrorResponse { Message = "Verification code has expired. Please request a new one." });
                }

                if (storedOtp != request.Otp)
                {
                    return BadRequest(new ErrorResponse { Message = "Invalid verification code" });
                }

                return Ok(new SuccessResponse { Message = "Email verified successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying OTP");
                return StatusCode(500, new ErrorResponse { Message = "Verification failed. Please try again." });
            }
        }

        /// <summary>
        /// Validate password strength
        /// </summary>
        /// <param name="request">Password to validate</param>
        /// <returns>Validation result with errors if any</returns>
        /// <response code="200">Password validation result</response>
        [HttpPost("validate-password")]
        [ProducesResponseType(typeof(PasswordValidationResponse), StatusCodes.Status200OK)]
        public IActionResult ValidatePassword([FromBody] PasswordRequest request)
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
                    return Ok(new PasswordValidationResponse { Success = false, Errors = errors });
                }

                return Ok(new PasswordValidationResponse { Success = true, Message = "Password is valid" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating password");
                return StatusCode(500, new ErrorResponse { Message = "Validation failed" });
            }
        }

        /// <summary>
        /// Get company information by website URL
        /// </summary>
        /// <param name="request">Company website URL</param>
        /// <returns>Company information if found, or suggested data</returns>
        /// <response code="200">Company information retrieved</response>
        /// <response code="400">Invalid website URL</response>
        [HttpPost("get-company-info")]
        [ProducesResponseType(typeof(CompanyInfoResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetCompanyInfo([FromBody] CompanyWebsiteRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Website))
                {
                    return BadRequest(new ErrorResponse { Message = "Website URL is required" });
                }

                var uri = new Uri(request.Website.StartsWith("http") ? request.Website : "https://" + request.Website);
                var domain = uri.Host.Replace("www.", "");

                var company = await _context.Companies
                    .Where(c => !c.IsDeleted && 
                           (c.WebsiteUrl.Contains(domain) || c.Email.Contains(domain)))
                    .FirstOrDefaultAsync();

                if (company != null)
                {
                    return Ok(new CompanyInfoResponse
                    {
                        Success = true,
                        Found = true,
                        Company = new CompanyInfo
                        {
                            Id = company.Id,
                            Name = company.CompanyName,
                            Industry = company.BusinessType?.ToString() ?? "B2B",
                            Size = "51 to 200",
                            Address = company.PrimaryAddress
                        }
                    });
                }

                return Ok(new CompanyInfoResponse
                {
                    Success = true,
                    Found = false,
                    Suggested = new CompanyInfo
                    {
                        Name = domain.Split('.')[0].ToUpper(),
                        Industry = "B2B",
                        Size = "51 to 200"
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting company info");
                return StatusCode(500, new ErrorResponse { Message = "Failed to retrieve company information" });
            }
        }

        /// <summary>
        /// Complete user registration
        /// </summary>
        /// <param name="request">Registration details</param>
        /// <returns>Registration result with user and company IDs</returns>
        /// <response code="200">Registration completed successfully</response>
        /// <response code="400">Email not verified or already registered</response>
        [HttpPost("complete-registration")]
        [ProducesResponseType(typeof(RegistrationResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> CompleteRegistration([FromBody] CompleteRegistrationRequest request)
        {
            try
            {
                _logger.LogInformation("Starting API registration for email: {Email}", request.Email);

                if (!_otpStorage.ContainsKey(request.Email.ToLower()))
                {
                    _logger.LogWarning("Email not verified: {Email}", request.Email);
                    return BadRequest(new ErrorResponse { Message = "Email verification required" });
                }

                var emailExists = await _userRepository.EmailExistsAsync(request.Email.ToLower());
                if (emailExists)
                {
                    _logger.LogWarning("Email already exists: {Email}", request.Email);
                    return BadRequest(new ErrorResponse { Message = "Email already registered" });
                }

                Guid companyId;

                if (request.CreateNewCompany)
                {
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
                }
                else if (request.ExistingCompanyId.HasValue)
                {
                    companyId = request.ExistingCompanyId.Value;
                }
                else
                {
                    return BadRequest(new ErrorResponse { Message = "Company information required" });
                }

                var user = new User
                {
                    FullName = $"{request.FirstName} {request.LastName}".Trim(),
                    ContactEmail = request.Email.ToLower(),
                    PasswordHash = PasswordHelper.HashPassword(request.Password),
                    CompanyId = companyId,
                    Role = CRM.Core.Enums.UserRole.Admin,
                    Status = "Active"
                };

                var createdUser = await _userRepository.CreateAsync(user);

                var userCompany = new UserCompany
                {
                    UserId = createdUser.Id,
                    CompanyId = companyId,
                    Role = CRM.Core.Enums.UserRole.Admin,
                    IsDefault = true,
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                };

                await _userCompanyRepository.CreateAsync(userCompany);

                _otpStorage.Remove(request.Email.ToLower());

                _logger.LogInformation("API registration completed for {Email}", request.Email);

                // Generate JWT token for the newly registered user
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, createdUser.Id.ToString()),
                    new Claim(ClaimTypes.Name, createdUser.FullName ?? createdUser.ContactEmail ?? "User"),
                    new Claim(ClaimTypes.Email, createdUser.ContactEmail ?? string.Empty),
                    new Claim("CompanyId", companyId.ToString()),
                    new Claim(ClaimTypes.Role, CRM.Core.Enums.UserRole.Admin.ToString())
                };

                var claimsIdentity = new ClaimsIdentity(claims, "Bearer");
                var jwtToken = GenerateJwtToken(claimsIdentity);

                return Ok(new RegistrationResponse
                {
                    Success = true,
                    Message = "Registration completed successfully",
                    Token = jwtToken,
                    CompanyId = companyId.ToString(),
                    UserId = createdUser.Id.ToString()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error completing API registration for {Email}", request.Email);
                return StatusCode(500, new ErrorResponse { Message = $"Registration failed: {ex.Message}" });
            }
        }

        /// <summary>
        /// Send password reset code to email
        /// </summary>
        /// <param name="request">Email address</param>
        /// <returns>Success or error response</returns>
        /// <response code="200">Reset code sent successfully</response>
        /// <response code="400">Email not found</response>
        [HttpPost("send-password-reset-code")]
        [ProducesResponseType(typeof(SuccessResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> SendPasswordResetCode([FromBody] EmailRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Email))
                {
                    return BadRequest(new ErrorResponse { Message = "Email is required" });
                }

                var emailExists = await _userRepository.EmailExistsAsync(request.Email.ToLower());
                if (!emailExists)
                {
                    return BadRequest(new ErrorResponse { Message = "No account found with this email address" });
                }

                var otp = new Random().Next(1000000, 9999999).ToString();
                _passwordResetOtpStorage[request.Email.ToLower()] = (otp, DateTime.UtcNow.AddMinutes(10));

                await SendPasswordResetEmail(request.Email, otp);

                _logger.LogInformation("Password reset OTP sent to {Email} via API", request.Email);

                return Ok(new SuccessResponse { Message = "Verification code sent to your email" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending password reset OTP to {Email}", request.Email);
                return StatusCode(500, new ErrorResponse { Message = "Failed to send verification code. Please try again." });
            }
        }

        /// <summary>
        /// Verify password reset code
        /// </summary>
        /// <param name="request">Email and OTP</param>
        /// <returns>Success or error response</returns>
        /// <response code="200">Code verified successfully</response>
        /// <response code="400">Invalid or expired code</response>
        [HttpPost("verify-password-reset-code")]
        [ProducesResponseType(typeof(SuccessResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        public IActionResult VerifyPasswordResetCode([FromBody] OtpRequest request)
        {
            try
            {
                var email = request.Email.ToLower();

                if (!_passwordResetOtpStorage.ContainsKey(email))
                {
                    return BadRequest(new ErrorResponse { Message = "No verification code found. Please request a new one." });
                }

                var (storedOtp, expiry) = _passwordResetOtpStorage[email];

                if (DateTime.UtcNow > expiry)
                {
                    _passwordResetOtpStorage.Remove(email);
                    return BadRequest(new ErrorResponse { Message = "Verification code has expired. Please request a new one." });
                }

                if (storedOtp != request.Otp)
                {
                    return BadRequest(new ErrorResponse { Message = "Invalid verification code" });
                }

                return Ok(new SuccessResponse { Message = "Code verified successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying password reset OTP");
                return StatusCode(500, new ErrorResponse { Message = "Verification failed. Please try again." });
            }
        }

        /// <summary>
        /// Reset user password
        /// </summary>
        /// <param name="request">Email, OTP, and new password</param>
        /// <returns>Success or error response</returns>
        /// <response code="200">Password reset successfully</response>
        /// <response code="400">Invalid or expired code</response>
        [HttpPost("reset-password")]
        [ProducesResponseType(typeof(SuccessResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            try
            {
                var email = request.Email.ToLower();

                if (!_passwordResetOtpStorage.ContainsKey(email))
                {
                    return BadRequest(new ErrorResponse { Message = "Session expired. Please start over." });
                }

                var (storedOtp, expiry) = _passwordResetOtpStorage[email];

                if (DateTime.UtcNow > expiry || storedOtp != request.Otp)
                {
                    _passwordResetOtpStorage.Remove(email);
                    return BadRequest(new ErrorResponse { Message = "Invalid or expired verification code" });
                }

                var allUsers = await _userRepository.GetAllAsync();
                var user = allUsers.FirstOrDefault(u => 
                    !string.IsNullOrEmpty(u.ContactEmail) && 
                    u.ContactEmail.ToLower() == email);

                if (user == null)
                {
                    return BadRequest(new ErrorResponse { Message = "User not found" });
                }

                user.PasswordHash = PasswordHelper.HashPassword(request.NewPassword);
                await _userRepository.UpdateAsync(user);

                _passwordResetOtpStorage.Remove(email);

                _logger.LogInformation("Password reset successful via API for user: {Email}", request.Email);

                return Ok(new SuccessResponse { Message = "Password reset successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error resetting password for {Email}", request.Email);
                return StatusCode(500, new ErrorResponse { Message = "Failed to reset password. Please try again." });
            }
        }

        // Helper method to send OTP email
        private async Task SendOtpEmail(string email, string otp)
        {
            try
            {
                var smtpHost = _configuration["Email:SmtpHost"];
                var smtpPortStr = _configuration["Email:SmtpPort"];
                var smtpUser = _configuration["Email:SmtpUser"];
                var smtpPass = _configuration["Email:SmtpPassword"];
                var fromEmail = _configuration["Email:FromEmail"];
                var fromName = _configuration["Email:FromName"] ?? "CRM System";
                var enableSslStr = _configuration["Email:EnableSSL"];

                if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpUser) || string.IsNullOrEmpty(smtpPass))
                {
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
                _logger.LogWarning("OTP for {Email}: {Otp}", email, otp);
                Console.WriteLine($"=== OTP CODE FOR {email} (Email Failed) ===");
                Console.WriteLine($"OTP: {otp}");
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine($"=========================");
            }
        }

        // Helper method to send password reset email
        private async Task SendPasswordResetEmail(string email, string otp)
        {
            try
            {
                var smtpHost = _configuration["Email:SmtpHost"];
                var smtpPortStr = _configuration["Email:SmtpPort"];
                var smtpUser = _configuration["Email:SmtpUser"];
                var smtpPass = _configuration["Email:SmtpPassword"];
                var fromEmail = _configuration["Email:FromEmail"];
                var fromName = _configuration["Email:FromName"] ?? "CRM System";
                var enableSslStr = _configuration["Email:EnableSSL"];

                if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpUser) || string.IsNullOrEmpty(smtpPass))
                {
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
                _logger.LogWarning("Password Reset OTP for {Email}: {Otp}", email, otp);
                Console.WriteLine($"=== PASSWORD RESET OTP FOR {email} (Email Failed) ===");
                Console.WriteLine($"OTP: {otp}");
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine($"=========================");
            }
        }

        // Helper method to generate JWT token
        private string GenerateJwtToken(ClaimsIdentity claimsIdentity)
        {
            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes(_configuration["Jwt:Key"] ?? throw new InvalidOperationException("JWT Key not configured"));
            
            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = claimsIdentity,
                Expires = DateTime.UtcNow.AddHours(int.Parse(_configuration["Jwt:ExpiryInHours"] ?? "8")),
                Issuer = _configuration["Jwt:Issuer"],
                Audience = _configuration["Jwt:Audience"],
                SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
            };
            
            var token = tokenHandler.CreateToken(tokenDescriptor);
            return tokenHandler.WriteToken(token);
        }
    }
}
