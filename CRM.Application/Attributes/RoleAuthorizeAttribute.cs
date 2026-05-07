using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;
using System.Security.Claims;

namespace CRM.Application.Attributes
{
    /// <summary>
    /// Custom authorization attribute to restrict access based on user roles
    /// </summary>
    public class RoleAuthorizeAttribute : Attribute, IAuthorizationFilter
    {
        private readonly string[] _allowedRoles;

        public RoleAuthorizeAttribute(params string[] allowedRoles)
        {
            _allowedRoles = allowedRoles;
        }

        public void OnAuthorization(AuthorizationFilterContext context)
        {
            var user = context.HttpContext.User;
            var isAjax = context.HttpContext.Request.Headers["X-Requested-With"] == "XMLHttpRequest"
                      || (context.HttpContext.Request.ContentType?.Contains("application/json") ?? false)
                      || (context.HttpContext.Request.Headers["Accept"].ToString().Contains("application/json"));

            if (!user.Identity?.IsAuthenticated ?? true)
            {
                if (isAjax)
                {
                    context.Result = new JsonResult(new { success = false, message = "Unauthorized. Please log in." })
                    {
                        StatusCode = 401
                    };
                }
                else
                {
                    context.Result = new RedirectToActionResult("Login", "Auth", null);
                }
                return;
            }

            var userRole = user.FindFirst(ClaimTypes.Role)?.Value;

            // Log for debugging
            var logger = context.HttpContext.RequestServices.GetService(typeof(ILogger<RoleAuthorizeAttribute>)) as ILogger<RoleAuthorizeAttribute>;
            logger?.LogInformation("User role: {UserRole}, Allowed roles: {AllowedRoles}, Path: {Path}", 
                userRole ?? "NULL", 
                string.Join(", ", _allowedRoles),
                context.HttpContext.Request.Path);

            if (string.IsNullOrEmpty(userRole) || !_allowedRoles.Contains(userRole))
            {
                if (isAjax)
                {
                    context.Result = new JsonResult(new { success = false, message = $"Access denied. Your role '{userRole ?? "NULL"}' is not authorized. Required roles: {string.Join(", ", _allowedRoles)}" })
                    {
                        StatusCode = 403
                    };
                }
                else
                {
                    context.Result = new RedirectToActionResult("AccessDenied", "Auth", null);
                }
                return;
            }
        }
    }
}
