using Microsoft.AspNetCore.Mvc;
using CRM.Application.Attributes;
using System.Security.Claims;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO")]
    public class SettingsController : Controller
    {
        // GET: /Settings
        public IActionResult Index()
        {
            // Get current user's CompanyId from claims
            var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
            if (!string.IsNullOrEmpty(companyIdClaim) && Guid.TryParse(companyIdClaim, out Guid companyId))
            {
                ViewBag.CompanyId = companyId;
            }
            
            return View();
        }
    }
}
