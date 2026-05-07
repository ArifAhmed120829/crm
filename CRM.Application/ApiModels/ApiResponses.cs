namespace CRM.Application.ApiModels
{
    /// <summary>
    /// Generic API response wrapper for consistent JSON responses
    /// </summary>
    /// <typeparam name="T">Type of data being returned</typeparam>
    public class ApiResponse<T>
    {
        /// <summary>
        /// Indicates if the operation was successful
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// Response message
        /// </summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// Response data payload
        /// </summary>
        public T? Data { get; set; }

        /// <summary>
        /// Error details (if any)
        /// </summary>
        public object? Errors { get; set; }
    }

    /// <summary>
    /// Standard success response for API operations
    /// </summary>
    public class SuccessResponse
    {
        /// <summary>
        /// Indicates if the operation was successful
        /// </summary>
        public bool Success { get; set; } = true;

        /// <summary>
        /// Success message
        /// </summary>
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Standard error response for API operations
    /// </summary>
    public class ErrorResponse
    {
        /// <summary>
        /// Indicates if the operation was successful (always false for errors)
        /// </summary>
        public bool Success { get; set; } = false;

        /// <summary>
        /// Error message
        /// </summary>
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Response for successful login operation
    /// </summary>
    public class LoginResponse
    {
        /// <summary>
        /// Indicates if login was successful
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// Success or error message
        /// </summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// JWT authentication token
        /// </summary>
        public string? Token { get; set; }

        /// <summary>
        /// User ID (GUID)
        /// </summary>
        public string? UserId { get; set; }

        /// <summary>
        /// Company ID (GUID)
        /// </summary>
        public string? CompanyId { get; set; }

        /// <summary>
        /// User's full name
        /// </summary>
        public string? UserName { get; set; }

        /// <summary>
        /// User's email address
        /// </summary>
        public string? UserEmail { get; set; }

        /// <summary>
        /// Redirect URL for web clients
        /// </summary>
        public string? RedirectUrl { get; set; }
    }

    /// <summary>
    /// Response for password validation
    /// </summary>
    public class PasswordValidationResponse
    {
        /// <summary>
        /// Indicates if password is valid
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// List of validation errors (empty if valid)
        /// </summary>
        public List<string> Errors { get; set; } = new();

        /// <summary>
        /// Success message if valid
        /// </summary>
        public string? Message { get; set; }
    }

    /// <summary>
    /// Response for company information lookup
    /// </summary>
    public class CompanyInfoResponse
    {
        /// <summary>
        /// Indicates if operation was successful
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// Indicates if company was found in database
        /// </summary>
        public bool Found { get; set; }

        /// <summary>
        /// Company information (if found)
        /// </summary>
        public CompanyInfo? Company { get; set; }

        /// <summary>
        /// Suggested company information (if not found)
        /// </summary>
        public CompanyInfo? Suggested { get; set; }

        /// <summary>
        /// Error message if operation failed
        /// </summary>
        public string? Message { get; set; }
    }

    /// <summary>
    /// Company information details
    /// </summary>
    public class CompanyInfo
    {
        /// <summary>
        /// Company ID (GUID, null for suggestions)
        /// </summary>
        public Guid? Id { get; set; }

        /// <summary>
        /// Company name
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Industry/business type
        /// </summary>
        public string Industry { get; set; } = string.Empty;

        /// <summary>
        /// Company size
        /// </summary>
        public string Size { get; set; } = string.Empty;

        /// <summary>
        /// Company address
        /// </summary>
        public string? Address { get; set; }
    }

    /// <summary>
    /// Response for successful registration
    /// </summary>
    public class RegistrationResponse
    {
        /// <summary>
        /// Indicates if registration was successful
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// Success or error message
        /// </summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// JWT authentication token
        /// </summary>
        public string? Token { get; set; }

        /// <summary>
        /// Created company ID (GUID)
        /// </summary>
        public string? CompanyId { get; set; }

        /// <summary>
        /// Created user ID (GUID)
        /// </summary>
        public string? UserId { get; set; }
    }
}
