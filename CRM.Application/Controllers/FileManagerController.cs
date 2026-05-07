using Microsoft.AspNetCore.Mvc;
using CRM.Application.Attributes;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
    public class FileManagerController : Controller
    {
        private readonly ILogger<FileManagerController> _logger;

        public FileManagerController(ILogger<FileManagerController> logger)
        {
            _logger = logger;
        }

        // GET: /FileManager
        public IActionResult Index()
        {
            return View();
        }

        // GET: /FileManager/DiagnoseAuth
        [HttpGet]
        public IActionResult DiagnoseAuth()
        {
            var claims = User.Claims.Select(c => new { c.Type, c.Value }).ToList();
            var isAuthenticated = User.Identity?.IsAuthenticated ?? false;
            var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            
            return Json(new
            {
                isAuthenticated,
                role,
                claims,
                allowedRoles = new[] { "Admin", "CMO", "CSO", "SDR" },
                hasAccess = !string.IsNullOrEmpty(role) && new[] { "Admin", "CMO", "CSO", "SDR" }.Contains(role)
            });
        }
    }
}
