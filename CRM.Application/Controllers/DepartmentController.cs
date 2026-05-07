using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers
{
    public class DepartmentController : Controller
    {
        private readonly AppDbContext _context;

        public DepartmentController(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(Guid? companyId)
        {
            if (companyId == null)
            {
                TempData["Error"] = "Department & Designation must be accessed through a company.";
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

        // ─── Department CRUD ─────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> GetDepartments(Guid companyId)
        {
            var departments = await _context.Departments
                .Where(d => d.CompanyId == companyId && !d.IsDeleted)
                .OrderBy(d => d.Name)
                .Select(d => new { id = d.Id, name = d.Name })
                .ToListAsync();

            return Json(departments);
        }

        [HttpGet]
        public IActionResult CreateDepartment(Guid companyId)
        {
            ViewBag.CompanyId = companyId;
            var dept = new Department { CompanyId = companyId };
            dept.Id = Guid.Empty; // sentinel so SaveDepartment knows it's a create
            return PartialView("_CreateOrEditDepartment", dept);
        }

        [HttpGet]
        public async Task<IActionResult> EditDepartment(Guid id)
        {
            var dept = await _context.Departments.FindAsync(id);
            if (dept == null) return NotFound();
            return PartialView("_CreateOrEditDepartment", dept);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveDepartment(Department department)
        {
            ModelState.Remove("Company");
            ModelState.Remove("Designations");
            ModelState.Remove("CompanyId");
            ModelState.Remove("CreatedByUserId");
            ModelState.Remove("UpdatedByUserId");

            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return Json(new { success = false, message = string.Join(", ", errors) });
            }

            if (department.Id == Guid.Empty)
            {
                department.Id = Guid.NewGuid();
                department.DateAdded = DateTime.UtcNow;
                department.DateUpdated = DateTime.UtcNow;
                department.IsActive = true;
                department.IsDeleted = false;
                _context.Departments.Add(department);
            }
            else
            {
                var existing = await _context.Departments.FindAsync(department.Id);
                if (existing == null) return Json(new { success = false, message = "Department not found." });
                existing.Name = department.Name;
                existing.DateUpdated = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteDepartment(Guid id)
        {
            var dept = await _context.Departments.FindAsync(id);
            if (dept == null) return Json(new { success = false, message = "Department not found." });

            dept.IsDeleted = true;
            dept.DateDeleted = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = $"Department '{dept.Name}' deleted." });
        }

        // ─── Designation CRUD ────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> GetDesignations(Guid departmentId)
        {
            var designations = await _context.Designations
                .Where(d => d.DepartmentId == departmentId && !d.IsDeleted)
                .OrderBy(d => d.Name)
                .Select(d => new { id = d.Id, name = d.Name, departmentId = d.DepartmentId })
                .ToListAsync();

            return Json(designations);
        }

        [HttpGet]
        public async Task<IActionResult> CreateDesignation(Guid departmentId)
        {
            var dept = await _context.Departments.FindAsync(departmentId);
            if (dept == null) return NotFound();
            ViewBag.DepartmentName = dept.Name;
            var desig = new Designation { DepartmentId = departmentId };
            desig.Id = Guid.Empty; // sentinel
            return PartialView("_CreateOrEditDesignation", desig);
        }

        [HttpGet]
        public async Task<IActionResult> EditDesignation(Guid id)
        {
            var designation = await _context.Designations
                .Include(d => d.Department)
                .FirstOrDefaultAsync(d => d.Id == id);
            if (designation == null) return NotFound();

            ViewBag.DepartmentName = designation.Department?.Name;
            return PartialView("_CreateOrEditDesignation", designation);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveDesignation(Designation designation)
        {
            ModelState.Remove("Company");
            ModelState.Remove("Department");
            ModelState.Remove("CompanyId");
            ModelState.Remove("CreatedByUserId");
            ModelState.Remove("UpdatedByUserId");

            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return Json(new { success = false, message = string.Join(", ", errors) });
            }

            if (designation.Id == Guid.Empty)
            {
                designation.Id = Guid.NewGuid();
                designation.DateAdded = DateTime.UtcNow;
                designation.DateUpdated = DateTime.UtcNow;
                designation.IsActive = true;
                designation.IsDeleted = false;
                _context.Designations.Add(designation);
            }
            else
            {
                var existing = await _context.Designations.FindAsync(designation.Id);
                if (existing == null) return Json(new { success = false, message = "Designation not found." });
                existing.Name = designation.Name;
                existing.DateUpdated = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteDesignation(Guid id)
        {
            var designation = await _context.Designations.FindAsync(id);
            if (designation == null) return Json(new { success = false, message = "Designation not found." });

            designation.IsDeleted = true;
            designation.DateDeleted = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = $"Designation '{designation.Name}' deleted." });
        }
    }
}
