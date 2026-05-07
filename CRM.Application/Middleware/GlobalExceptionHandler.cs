using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using FluentValidation;
using System.Text.Json;

namespace CRM.Application.Middleware
{
    /// <summary>
    /// Global exception handler for structured error responses
    /// </summary>
    public class GlobalExceptionHandler : IExceptionHandler
    {
        private readonly ILogger<GlobalExceptionHandler> _logger;

        public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
        {
            _logger = logger;
        }

        public async ValueTask<bool> TryHandleAsync(
            HttpContext httpContext,
            Exception exception,
            CancellationToken cancellationToken)
        {
            _logger.LogError(exception, "An unhandled exception occurred: {Message}. Inner: {Inner}", 
                exception.Message, 
                exception.InnerException?.Message);

            var (statusCode, title, message) = exception switch
            {
                ValidationException validationEx => (
                    StatusCodes.Status400BadRequest,
                    "Validation Error",
                    string.Join("; ", validationEx.Errors.Select(e => e.ErrorMessage))
                ),
                UnauthorizedAccessException unauthorizedEx => (
                    StatusCodes.Status403Forbidden,
                    "Access Denied",
                    unauthorizedEx.Message
                ),
                TokenExpiredException tokenEx => (
                    StatusCodes.Status401Unauthorized,
                    "Token Expired",
                    tokenEx.Message
                ),
                FileNotFoundException fileNotFoundEx => (
                    StatusCodes.Status404NotFound,
                    "File Not Found",
                    fileNotFoundEx.Message
                ),
                ChecksumValidationException checksumEx => (
                    StatusCodes.Status500InternalServerError,
                    "File Integrity Error",
                    "File checksum validation failed. The file may be corrupted."
                ),
                InvalidOperationException invalidOpEx => (
                    StatusCodes.Status400BadRequest,
                    "Invalid Operation",
                    invalidOpEx.Message
                ),
                _ => (
                    StatusCodes.Status500InternalServerError,
                    "Internal Server Error",
                    $"DEBUG: {exception.Message} | Inner: {exception.InnerException?.Message} | Type: {exception.GetType().Name}"
                )
            };

            httpContext.Response.StatusCode = statusCode;
            httpContext.Response.ContentType = "application/json";

            var problemDetails = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = message,
                Instance = httpContext.Request.Path
            };

            var json = JsonSerializer.Serialize(problemDetails);
            await httpContext.Response.WriteAsync(json, cancellationToken);

            return true;
        }
    }

    /// <summary>
    /// Exception thrown when a download token has expired
    /// </summary>
    public class TokenExpiredException : Exception
    {
        public TokenExpiredException(string message) : base(message) { }
    }

    /// <summary>
    /// Exception thrown when file checksum validation fails
    /// </summary>
    public class ChecksumValidationException : Exception
    {
        public ChecksumValidationException(string message) : base(message) { }
    }
}
