using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace CRM.Application.Controllers
{
    public class TagController : Controller
    {
        private readonly AppDbContext _context;

        public TagController(AppDbContext context)
        {
            _context = context;
        }

        // GET: Tag
        public async Task<IActionResult> Index(Guid? companyId)
        {
            if (companyId == null)
            {
                TempData["Error"] = "Tags must be accessed through a company.";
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

        [HttpGet]
        public async Task<IActionResult> GetTags(Guid companyId)
        {
            var tags = await _context.Tags
                .Where(t => t.CompanyId == companyId && !t.IsDeleted)
                .OrderByDescending(t => t.DateAdded)
                .Select(t => new
                {
                    id = t.Id,
                    name = t.Name
                })
                .ToListAsync();

            return Json(tags);
        }

        // GET: Tag/Create
        public async Task<IActionResult> Create(Guid companyId)
        {
            var company = await _context.Companies.FindAsync(companyId);
            if (company == null)
            {
                return BadRequest("Invalid company.");
            }

            var tag = new Tag
            {
                Id = Guid.Empty,
                CompanyId = companyId
            };

            return PartialView("_CreateOrEdit", tag);
        }

        // POST: Tag/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Tag tag)
        {
            var isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            ModelState.Remove("Company");
            ModelState.Remove("CreatedByUserId");
            ModelState.Remove("UpdatedByUserId");
            ModelState.Remove("DateAdded");
            ModelState.Remove("DateUpdated");
            ModelState.Remove("DateDeleted");

            if (!ModelState.IsValid)
            {
                if (isAjax)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                    return Json(new { success = false, message = string.Join(", ", errors) });
                }
                return PartialView("_CreateOrEdit", tag);
            }

            try
            {
                tag.Id = Guid.NewGuid();
                tag.DateAdded = DateTime.UtcNow;
                tag.IsActive = true;

                _context.Add(tag);
                await _context.SaveChangesAsync();

                if (isAjax)
                {
                    return Json(new { success = true });
                }

                TempData["Success"] = $"Tag '{tag.Name}' created successfully!";
                return RedirectToAction(nameof(Index), new { companyId = tag.CompanyId });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                var fullMessage = $"Error saving tag: {innerMessage}";
                
                if (isAjax)
                {
                    return Json(new { success = false, message = fullMessage });
                }
                ModelState.AddModelError("", fullMessage);
                return PartialView("_CreateOrEdit", tag);
            }
        }

        // GET: Tag/Edit/5
        public async Task<IActionResult> Edit(Guid? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var tag = await _context.Tags.FindAsync(id);
            if (tag == null)
            {
                return NotFound();
            }

            return PartialView("_CreateOrEdit", tag);
        }

        // POST: Tag/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Guid id, Tag tag)
        {
            var isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            if (id != tag.Id)
            {
                if (isAjax)
                {
                    return Json(new { success = false, message = "Invalid tag ID." });
                }
                return NotFound();
            }

            ModelState.Remove("Company");
            ModelState.Remove("CreatedByUserId");
            ModelState.Remove("UpdatedByUserId");
            ModelState.Remove("DateAdded");
            ModelState.Remove("DateUpdated");
            ModelState.Remove("DateDeleted");

            if (!ModelState.IsValid)
            {
                if (isAjax)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                    return Json(new { success = false, message = string.Join(", ", errors) });
                }
                return PartialView("_CreateOrEdit", tag);
            }

            try
            {
                var existingTag = await _context.Tags.FindAsync(id);

                if (existingTag == null)
                {
                    if (isAjax)
                    {
                        return Json(new { success = false, message = "Tag not found." });
                    }
                    return NotFound();
                }

                existingTag.Name = tag.Name;
                existingTag.DateUpdated = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                if (isAjax)
                {
                    return Json(new { success = true });
                }

                TempData["Success"] = $"Tag '{tag.Name}' updated successfully!";
                return RedirectToAction(nameof(Index), new { companyId = existingTag.CompanyId });
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!TagExists(tag.Id))
                {
                    if (isAjax)
                    {
                        return Json(new { success = false, message = "Tag not found." });
                    }
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                var fullMessage = $"Error updating tag: {innerMessage}";
                
                if (isAjax)
                {
                    return Json(new { success = false, message = fullMessage });
                }
                ModelState.AddModelError("", fullMessage);
                return PartialView("_CreateOrEdit", tag);
            }
        }

        // POST: Tag/DeleteConfirmed
        [HttpPost]
        public async Task<IActionResult> DeleteConfirmed(Guid id)
        {
            var tag = await _context.Tags.FindAsync(id);
            if (tag != null)
            {
                tag.IsDeleted = true;
                tag.DateDeleted = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                
                return Json(new { success = true, message = $"Tag '{tag.Name}' deleted successfully!" });
            }
            
            return Json(new { success = false, message = "Tag not found." });
        }

        private bool TagExists(Guid id)
        {
            return _context.Tags.Any(e => e.Id == id);
        }
    }
}
