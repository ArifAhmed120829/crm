using System.ComponentModel.DataAnnotations;

namespace CRM.Application.ApiModels
{
    /// <summary>
    /// Request model for user login
    /// </summary>
    public class LoginRequest
    {
        /// <summary>
        /// User's email address
        /// </summary>
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email format")]
        public required string Email { get; set; }

        /// <summary>
        /// User's password
        /// </summary>
        [Required(ErrorMessage = "Password is required")]
        public required string Password { get; set; }

        /// <summary>
        /// Remember me option for extended session
        /// </summary>
        public bool RememberMe { get; set; }
    }

    /// <summary>
    /// Request model for email-based operations
    /// </summary>
    public class EmailRequest
    {
        /// <summary>
        /// Email address
        /// </summary>
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email format")]
        public required string Email { get; set; }
    }

    /// <summary>
    /// Request model for OTP verification
    /// </summary>
    public class OtpRequest
    {
        /// <summary>
        /// Email address
        /// </summary>
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email format")]
        public required string Email { get; set; }

        /// <summary>
        /// 7-digit OTP code
        /// </summary>
        [Required(ErrorMessage = "OTP is required")]
        [StringLength(7, MinimumLength = 7, ErrorMessage = "OTP must be 7 digits")]
        public required string Otp { get; set; }
    }

    /// <summary>
    /// Request model for password validation
    /// </summary>
    public class PasswordRequest
    {
        /// <summary>
        /// Password to validate
        /// </summary>
        [Required(ErrorMessage = "Password is required")]
        public required string Password { get; set; }
    }

    /// <summary>
    /// Request model for company website lookup
    /// </summary>
    public class CompanyWebsiteRequest
    {
        /// <summary>
        /// Company website URL
        /// </summary>
        [Required(ErrorMessage = "Website is required")]
        [Url(ErrorMessage = "Invalid URL format")]
        public required string Website { get; set; }
    }

    /// <summary>
    /// Request model for completing user registration
    /// </summary>
    public class CompleteRegistrationRequest
    {
        /// <summary>
        /// User's email address
        /// </summary>
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email format")]
        public required string Email { get; set; }

        /// <summary>
        /// User's password
        /// </summary>
        [Required(ErrorMessage = "Password is required")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters")]
        public required string Password { get; set; }

        /// <summary>
        /// User's first name
        /// </summary>
        [Required(ErrorMessage = "First name is required")]
        public required string FirstName { get; set; }

        /// <summary>
        /// User's last name
        /// </summary>
        [Required(ErrorMessage = "Last name is required")]
        public required string LastName { get; set; }

        /// <summary>
        /// Company website URL
        /// </summary>
        [Required(ErrorMessage = "Website is required")]
        public required string Website { get; set; }

        /// <summary>
        /// Company name
        /// </summary>
        [Required(ErrorMessage = "Company name is required")]
        public required string CompanyName { get; set; }

        /// <summary>
        /// Company industry/business type
        /// </summary>
        [Required(ErrorMessage = "Industry is required")]
        public required string Industry { get; set; }

        /// <summary>
        /// Company size
        /// </summary>
        [Required(ErrorMessage = "Company size is required")]
        public required string CompanySize { get; set; }

        /// <summary>
        /// Company address
        /// </summary>
        [Required(ErrorMessage = "Company address is required")]
        public required string CompanyAddress { get; set; }

        /// <summary>
        /// Whether to create a new company or use existing
        /// </summary>
        public bool CreateNewCompany { get; set; }

        /// <summary>
        /// Existing company ID if not creating new
        /// </summary>
        public Guid? ExistingCompanyId { get; set; }
    }

    /// <summary>
    /// Request model for password reset
    /// </summary>
    public class ResetPasswordRequest
    {
        /// <summary>
        /// User's email address
        /// </summary>
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email format")]
        public required string Email { get; set; }

        /// <summary>
        /// 7-digit OTP code
        /// </summary>
        [Required(ErrorMessage = "OTP is required")]
        [StringLength(7, MinimumLength = 7, ErrorMessage = "OTP must be 7 digits")]
        public required string Otp { get; set; }

        /// <summary>
        /// New password
        /// </summary>
        [Required(ErrorMessage = "New password is required")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters")]
        public required string NewPassword { get; set; }
    }
}
