using Microsoft.AspNetCore.Mvc;
using CRM.Application.Attributes;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO")]
    public class ReportController : Controller
    {
        private readonly AppDbContext _context;

        public ReportController(AppDbContext context)
        {
            _context = context;
        }

        // GET: /Report
        public async Task<IActionResult> Index()
        {
            var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
            if (!Guid.TryParse(companyIdClaim, out Guid companyId))
                return RedirectToAction("Index", "Settings");

            var products = await _context.Products
                .AsNoTracking()
                .Where(p => !p.IsDeleted && p.CompanyId == companyId)
                .Select(p => new { p.Id, p.ProductName, Category = p.Category.ToString() })
                .OrderBy(p => p.ProductName)
                .ToListAsync();

            var categories = products.Select(p => p.Category).Distinct().OrderBy(c => c).ToList();

            var zones = await _context.Zones
                .AsNoTracking()
                .Where(z => !z.IsDeleted)
                .Select(z => new { z.Id, z.Name })
                .OrderBy(z => z.Name)
                .ToListAsync();

            var areas = await _context.Areas
                .AsNoTracking()
                .Where(a => !a.IsDeleted)
                .Select(a => new { a.Id, a.Name, a.ZoneId })
                .OrderBy(a => a.Name)
                .ToListAsync();

            var users = await _context.Users
                .AsNoTracking()
                .Where(u => u.IsActive && !u.IsDeleted && u.CompanyId == companyId)
                .Select(u => new { u.Id, u.FullName })
                .OrderBy(u => u.FullName)
                .ToListAsync();

            var pipelines = await _context.Pipelines
                .AsNoTracking()
                .Where(p => !p.IsDeleted && p.CompanyId == companyId)
                .Select(p => new { p.Id, p.Name, p.Stage })
                .ToListAsync();

            var stages = pipelines
                .Where(p => !string.IsNullOrEmpty(p.Stage))
                .SelectMany(p => p.Stage!.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()))
                .Distinct()
                .OrderBy(s => s)
                .ToList();

            var companies = await _context.ClientCompanies
                .AsNoTracking()
                .Where(c => !c.IsDeleted && c.CompanyId == companyId)
                .Select(c => new { c.Id, c.CompName })
                .OrderBy(c => c.CompName)
                .ToListAsync();

            ViewBag.Products = products;
            ViewBag.Categories = categories;
            ViewBag.Zones = zones;
            ViewBag.Areas = areas;
            ViewBag.Users = users;
            ViewBag.Stages = stages;
            ViewBag.Companies = companies;

            return View();
        }

        // API: GET /Report/GetLeads
        [HttpGet]
        public async Task<IActionResult> GetLeads(
            [FromQuery] string? categories,
            [FromQuery] string? products,
            [FromQuery] string? zones,
            [FromQuery] string? areas,
            [FromQuery] string? stages,
            [FromQuery] string? assignedUsers,
            [FromQuery] string? companies,
            [FromQuery] decimal? minAmount,
            [FromQuery] decimal? maxAmount,
            [FromQuery] DateTime? startDate,
            [FromQuery] DateTime? endDate)
        {
            var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
            if (!Guid.TryParse(companyIdClaim, out Guid companyId))
                return Json(new { success = false, message = "Company not found" });

            var catList = Split(categories);
            var prodList = Split(products);
            var zoneList = Split(zones);
            var areaList = Split(areas);
            var stageList = Split(stages);
            var userList = Split(assignedUsers);
            var companyList = Split(companies);

            // Load product→category map for in-memory category filtering
            var productCategoryMap = await _context.Products
                .AsNoTracking()
                .Where(p => !p.IsDeleted && p.CompanyId == companyId)
                .Select(p => new { p.ProductName, Category = p.Category.ToString() })
                .ToListAsync();
            var catByProduct = productCategoryMap.ToDictionary(p => p.ProductName ?? "", p => p.Category);

            var query = _context.Leads
                .AsNoTracking()
                .Include(l => l.Pipeline)
                .Include(l => l.LeadProducts)
                .Where(l => !l.IsDeleted && l.CompanyId == companyId);

            if (zoneList.Any())
                query = query.Where(l => l.Zone != null && zoneList.Contains(l.Zone));

            if (areaList.Any())
                query = query.Where(l => l.Area != null && areaList.Contains(l.Area));

            if (userList.Any())
                query = query.Where(l => l.LeadAssigned != null && userList.Contains(l.LeadAssigned));

            if (companyList.Any())
                query = query.Where(l => l.CompanyName != null && companyList.Contains(l.CompanyName));

            if (minAmount.HasValue)
                query = query.Where(l => l.Amount >= minAmount.Value);

            if (maxAmount.HasValue)
                query = query.Where(l => l.Amount <= maxAmount.Value);

            if (startDate.HasValue)
                query = query.Where(l => l.DateAdded >= startDate.Value);

            if (endDate.HasValue)
                query = query.Where(l => l.DateAdded <= endDate.Value.AddDays(1));

            var leads = await query.OrderByDescending(l => l.DateAdded).Take(2000).ToListAsync();

            // In-memory filters for product/category/stage
            var result = leads
                .Where(l =>
                {
                    var pName = l.LeadProducts?.FirstOrDefault()?.ProductName ?? l.ProductName ?? "";
                    var pCat = catByProduct.TryGetValue(pName, out var c) ? c : "";

                    if (prodList.Any() && !prodList.Contains(pName)) return false;
                    if (catList.Any() && !catList.Contains(pCat)) return false;

                    if (stageList.Any())
                    {
                        var stageName = GetStageName(l);
                        if (!stageList.Any(s => stageName.Contains(s, StringComparison.OrdinalIgnoreCase)))
                            return false;
                    }

                    return true;
                })
                .Select(l => new
                {
                    id = l.Id,
                    leadNumber = l.LeadNumber ?? "",
                    companyName = l.CompanyName ?? "",
                    productName = l.LeadProducts?.FirstOrDefault()?.ProductName ?? l.ProductName ?? "",
                    productCategory = catByProduct.TryGetValue(l.LeadProducts?.FirstOrDefault()?.ProductName ?? l.ProductName ?? "", out var pc) ? pc : "",
                    zone = l.Zone ?? "",
                    area = l.Area ?? "",
                    leadAssigned = l.LeadAssigned ?? "",
                    amount = l.Amount ?? 0,
                    stage = GetStageName(l),
                    dateAdded = l.DateAdded?.ToString("dd MMM yyyy") ?? "",
                    startDate = l.StartDate?.ToString("dd MMM yyyy") ?? "",
                    endDate = l.EndDate?.ToString("dd MMM yyyy") ?? ""
                })
                .ToList();

            return Json(new { success = true, data = result });
        }

        private static string GetStageName(CRM.Core.Models.Lead l)
        {
            if (l.Pipeline == null || string.IsNullOrEmpty(l.Pipeline.Stage)) return "";
            var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
            if (l.CurrentStage < 0 || l.CurrentStage >= stages.Length) return "";
            var name = stages[l.CurrentStage].Trim();
            if (l.CurrentStage == stages.Length - 1 && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus))
                return $"{name} ({l.ClosedStatus})";
            return name;
        }

        private static List<string> Split(string? val) =>
            string.IsNullOrWhiteSpace(val)
                ? new List<string>()
                : val.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
    }
}
