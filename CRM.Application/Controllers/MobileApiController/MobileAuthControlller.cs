using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CRM.Application.Helpers;
using CRM.DataAccess.Repositories;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers.MobileApi
{
    [ApiController]
    [Route("api/mobile/auth")]
    [Produces("application/json")]
    public class MobileAuthController : ControllerBase
    {        private readonly IUserRepository _userRepository;
        private readonly ILogger<MobileAuthController> _logger;
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly CRM.DataAccess.Repositories.Interfaces.IUserCompanyRepository _userCompanyRepository;

        private static Dictionary<string, (string Otp, DateTime Expiry)> _otpStorage = new();
        private static Dictionary<string, (string Otp, DateTime Expiry)> _passwordResetOtpStorage = new();

        public MobileAuthController(
            IUserRepository userRepository,
            ILogger<MobileAuthController> logger,
            AppDbContext context,
            IConfiguration configuration,
            CRM.DataAccess.Repositories.Interfaces.IUserCompanyRepository userCompanyRepository)
        {
            _userRepository = userRepository;
            _logger = logger;
            _context = context;
            _configuration = configuration;
            _userCompanyRepository = userCompanyRepository;
        }

        // Generate JWT token from claims
        private string GenerateJwtToken(List<Claim> claims, bool rememberMe)
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var expiry = rememberMe
                ? DateTime.UtcNow.AddDays(30)
                : DateTime.UtcNow.AddHours(double.Parse(_configuration["Jwt:ExpiryHours"] ?? "8"));

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: expiry,
                signingCredentials: creds);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        /// <summary>Login with email and password</summary>
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] CRM.Application.Controllers.AuthController.LoginRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
                    return BadRequest(new { success = false, message = "Email and password are required" });

                var allUsers = await _userRepository.GetAllAsync();
                var user = allUsers.FirstOrDefault(u =>
                    !string.IsNullOrEmpty(u.ContactEmail) &&
                    u.ContactEmail.ToLower() == request.Email.ToLower());

                if (user == null)
                    return Unauthorized(new { success = false, message = "Account not found." });

                if (string.IsNullOrEmpty(user.PasswordHash) || !PasswordHelper.VerifyPassword(request.Password, user.PasswordHash))
                    return Unauthorized(new { success = false, message = "Invalid email or password" });

                if (!user.IsActive)
                    return Unauthorized(new { success = false, message = "Your account is inactive." });

                // Get user companies
                var userCompanies = await _userCompanyRepository.GetUserCompaniesAsync(user.Id);
                var companiesList = userCompanies.ToList();

                Guid companyId = user.CompanyId;
                string? companyName = null;
                string? userRole = user.Role.ToString();

                if (companiesList.Any())
                {
                    var defaultCompany = companiesList.FirstOrDefault(c => c.IsDefault) ?? companiesList.First();
                    companyId = defaultCompany.CompanyId;
                    userRole = defaultCompany.Role.ToString() ?? userRole;
                    var company = await _context.Companies.FindAsync(companyId);
                    companyName = company?.CompanyName;
                }
                else
                {
                    var company = await _context.Companies.FindAsync(companyId);
                    companyName = company?.CompanyName;
                }

                // Generate JWT token (mobile — stateless, no cookie)
                var claims = new List<Claim>
                {
                    new Claim("uid", user.Id.ToString()),
                    new Claim("name", user.FullName ?? user.ContactEmail ?? ""),
                    new Claim("email", user.ContactEmail ?? ""),
                    new Claim("role", userRole ?? "User"),
                    new Claim("cid", companyId.ToString()),
                };

                var token = GenerateJwtToken(claims, request.RememberMe);
                var expiresAt = request.RememberMe
                    ? DateTime.UtcNow.AddDays(30)
                    : DateTime.UtcNow.AddHours(double.Parse(_configuration["Jwt:ExpiryHours"] ?? "8"));

                return Ok(new
                {
                    success = true,
                    message = "Login successful",
                    token,
                    expiresAt,
                    data = new
                    {
                        userId = user.Id,
                        fullName = user.FullName,
                        email = user.ContactEmail,
                        role = userRole,
                        companyId,
                        companyName,
                        companies = companiesList.Select(c => new { c.CompanyId, c.IsDefault, role = c.Role.ToString() })
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Login error");
                return StatusCode(500, new { success = false, message = "Login failed", error = ex.Message });
            }
        }

        /// <summary>Logout current user (JWT is stateless — just discard token on client)</summary>
        [HttpPost("logout")]
        public IActionResult Logout()
        {
            return Ok(new { success = true, message = "Logged out successfully" });
        }

        /// <summary>Get current logged-in user info</summary>
        [HttpGet("me")]
        public async Task<IActionResult> Me()
        {
            if (!User.Identity?.IsAuthenticated ?? true)
                return Unauthorized(new { success = false, message = "Not authenticated" });

            var userId = User.FindFirst("uid")?.Value;
            if (!Guid.TryParse(userId, out var uid))
                return Unauthorized(new { success = false, message = "Invalid session" });

            var user = await _context.Users.FindAsync(uid);
            if (user == null)
                return NotFound(new { success = false, message = "User not found" });

            return Ok(new
            {
                success = true,
                data = new
                {
                    userId = user.Id,
                    fullName = user.FullName,
                    email = user.ContactEmail,
                    role = User.FindFirst("role")?.Value,
                    companyId = User.FindFirst("cid")?.Value,
                    isActive = user.IsActive
                }
            });
        }

        /// <summary>Send OTP to email for registration</summary>
        [HttpPost("send-verification-code")]
        public async Task<IActionResult> SendVerificationCode([FromBody] MobileEmailRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Email))
                    return BadRequest(new { success = false, message = "Email is required" });

                var existing = await _context.Users.FirstOrDefaultAsync(u => u.ContactEmail == request.Email);
                if (existing != null)
                    return BadRequest(new { success = false, message = "Email already registered" });

                var otp = new Random().Next(100000, 999999).ToString();
                _otpStorage[request.Email] = (otp, DateTime.UtcNow.AddMinutes(10));

                // TODO: Send actual email
                _logger.LogInformation("OTP for {Email}: {Otp}", request.Email, otp);

                return Ok(new { success = true, message = "Verification code sent" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Verify OTP code</summary>
        [HttpPost("verify-otp")]
        public IActionResult VerifyOtp([FromBody] MobileOtpRequest request)
        {
            if (!_otpStorage.TryGetValue(request.Email, out var stored))
                return BadRequest(new { success = false, message = "No OTP found for this email" });

            if (stored.Expiry < DateTime.UtcNow)
                return BadRequest(new { success = false, message = "OTP expired" });

            if (stored.Otp != request.Otp)
                return BadRequest(new { success = false, message = "Invalid OTP" });

            return Ok(new { success = true, message = "OTP verified" });
        }

        /// <summary>Send password reset OTP</summary>
        [HttpPost("send-password-reset-code")]
        public async Task<IActionResult> SendPasswordResetCode([FromBody] MobileEmailRequest request)
        {
            try
            {
                var user = await _context.Users.FirstOrDefaultAsync(u => u.ContactEmail == request.Email);
                if (user == null)
                    return NotFound(new { success = false, message = "Email not found" });

                var otp = new Random().Next(100000, 999999).ToString();
                _passwordResetOtpStorage[request.Email] = (otp, DateTime.UtcNow.AddMinutes(10));

                _logger.LogInformation("Password reset OTP for {Email}: {Otp}", request.Email, otp);

                return Ok(new { success = true, message = "Password reset code sent" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Reset password with OTP</summary>
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] MobileResetPasswordRequest request)
        {
            try
            {
                if (!_passwordResetOtpStorage.TryGetValue(request.Email, out var stored))
                    return BadRequest(new { success = false, message = "No reset code found" });

                if (stored.Expiry < DateTime.UtcNow)
                    return BadRequest(new { success = false, message = "Reset code expired" });

                if (stored.Otp != request.Otp)
                    return BadRequest(new { success = false, message = "Invalid reset code" });

                var user = await _context.Users.FirstOrDefaultAsync(u => u.ContactEmail == request.Email);
                if (user == null)
                    return NotFound(new { success = false, message = "User not found" });

                user.PasswordHash = PasswordHelper.HashPassword(request.NewPassword);
                user.DateUpdated = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                _passwordResetOtpStorage.Remove(request.Email);

                return Ok(new { success = true, message = "Password reset successfully" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }

    // ---- Request Models ----

    public class MobileEmailRequest
    {
        public string Email { get; set; } = string.Empty;
    }

    public class MobileOtpRequest
    {
        public string Email { get; set; } = string.Empty;
        public string Otp { get; set; } = string.Empty;
    }

    public class MobileResetPasswordRequest
    {
        public string Email { get; set; } = string.Empty;
        public string Otp { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }
}