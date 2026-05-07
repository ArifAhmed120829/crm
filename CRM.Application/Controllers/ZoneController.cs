using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers
{
    public class ZoneController : Controller
    {
        private readonly AppDbContext _context;

        public ZoneController(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(Guid? companyId)
        {
            if (companyId == null)
            {
                TempData["Error"] = "Zone & Area must be accessed through a company.";
                return RedirectToAction("Index", "Company");
            }

            var company = await _context.Companies.FindAsync(companyId);
            if (company == null)
            {
                TempData["Error"] = "Company not found.";
                return RedirectToAction("Index", "Company");
            }

            ViewBag.CompanyId = companyId;
            ViewBag.CompanyName = company.CompanyName;
            return View();
        }

        // ─── Zone CRUD ───────────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> GetZones(Guid companyId)
        {
            var zones = await _context.Zones
                .Where(z => !z.IsDeleted && z.CompanyId == companyId)
                .OrderBy(z => z.Name)
                .Select(z => new { id = z.Id, name = z.Name, code = z.Code })
                .ToListAsync();

            return Json(zones);
        }

        [HttpGet]
        public IActionResult CreateZone(Guid companyId)
        {
            var zone = new Zone();
            zone.Id = Guid.Empty; // sentinel
            ViewBag.CompanyId = companyId;
            return PartialView("_CreateOrEditZone", zone);
        }

        [HttpGet]
        public async Task<IActionResult> EditZone(Guid id, Guid companyId)
        {
            var zone = await _context.Zones.FindAsync(id);
            if (zone == null) return NotFound();
            ViewBag.CompanyId = companyId;
            return PartialView("_CreateOrEditZone", zone);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveZone(Zone zone)
        {
            ModelState.Remove("Company");
            ModelState.Remove("Areas");
            ModelState.Remove("CompanyId");
            ModelState.Remove("CreatedByUserId");
            ModelState.Remove("UpdatedByUserId");

            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return Json(new { success = false, message = string.Join(", ", errors) });
            }

            if (zone.Id == Guid.Empty)
            {
                // Create
                zone.Id = Guid.NewGuid();
                zone.DateAdded = DateTime.UtcNow;
                zone.DateUpdated = DateTime.UtcNow;
                zone.IsActive = true;
                zone.IsDeleted = false;
                _context.Zones.Add(zone);
            }
            else
            {
                // Edit
                var existing = await _context.Zones.FindAsync(zone.Id);
                if (existing == null) return Json(new { success = false, message = "Zone not found." });
                existing.Name = zone.Name;
                existing.Code = zone.Code;
                existing.DateUpdated = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteZone(Guid id)
        {
            var zone = await _context.Zones.FindAsync(id);
            if (zone == null) return Json(new { success = false, message = "Zone not found." });

            zone.IsDeleted = true;
            zone.DateDeleted = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = $"Zone '{zone.Name}' deleted." });
        }

        // ─── Area CRUD ───────────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> GetAreas(Guid zoneId)
        {
            var areas = await _context.Areas
                .Where(a => a.ZoneId == zoneId && !a.IsDeleted)
                .OrderBy(a => a.Name)
                .Select(a => new { id = a.Id, name = a.Name, code = a.Code, zoneId = a.ZoneId })
                .ToListAsync();

            return Json(areas);
        }

        [HttpGet]
        public async Task<IActionResult> CreateArea(Guid zoneId)
        {
            var zone = await _context.Zones.FindAsync(zoneId);
            if (zone == null) return NotFound();
            ViewBag.ZoneName = zone.Name;
            var area = new Area { ZoneId = zoneId };
            area.Id = Guid.Empty; // sentinel
            return PartialView("_CreateOrEditArea", area);
        }

        [HttpGet]
        public async Task<IActionResult> EditArea(Guid id)
        {
            var area = await _context.Areas.Include(a => a.Zone).FirstOrDefaultAsync(a => a.Id == id);
            if (area == null) return NotFound();

            ViewBag.ZoneName = area.Zone?.Name;
            return PartialView("_CreateOrEditArea", area);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveArea(Area area)
        {
            ModelState.Remove("Company");
            ModelState.Remove("Zone");
            ModelState.Remove("CreatedByUserId");
            ModelState.Remove("UpdatedByUserId");

            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return Json(new { success = false, message = string.Join(", ", errors) });
            }

            if (area.Id == Guid.Empty)
            {
                // Create
                area.Id = Guid.NewGuid();
                area.DateAdded = DateTime.UtcNow;
                area.DateUpdated = DateTime.UtcNow;
                area.IsActive = true;
                area.IsDeleted = false;
                _context.Areas.Add(area);
            }
            else
            {
                // Edit
                var existing = await _context.Areas.FindAsync(area.Id);
                if (existing == null) return Json(new { success = false, message = "Area not found." });
                existing.Name = area.Name;
                existing.Code = area.Code;
                existing.DateUpdated = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteArea(Guid id)
        {
            var area = await _context.Areas.FindAsync(id);
            if (area == null) return Json(new { success = false, message = "Area not found." });

            area.IsDeleted = true;
            area.DateDeleted = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = $"Area '{area.Name}' deleted." });
        }
    }
}
