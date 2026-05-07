using CRM.Core.Models;
using CRM.DataAccess.Data;
using CRM.Application.Attributes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "Manager", "TeamLead")]
    public class DocumentController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public DocumentController(AppDbContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

        // GET: Document - Company view
        public async Task<IActionResult> Index(Guid? companyId)
        {
            if (companyId == null)
            {
                TempData["Error"] = "Documents must be accessed through a company.";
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

            var documents = await _context.Documents
                .Include(d => d.Product)
                .Where(d => d.CompanyId == companyId && !d.IsDeleted)
                .OrderByDescending(d => d.DateAdded)
                .ToListAsync();

            return View(documents);
        }

        // GET: Document/Create
        public async Task<IActionResult> Create(Guid? companyId)
        {
            if (companyId == null)
            {
                return BadRequest("CompanyId is required to create a document.");
            }

            var company = await _context.Companies.FindAsync(companyId);
            if (company == null)
            {
                return BadRequest("Invalid company.");
            }

            ViewBag.CompanyId = companyId;
            ViewBag.Products = await _context.Products
                .Where(p => p.CompanyId == companyId)
                .OrderBy(p => p.ProductName)
                .ToListAsync();

            var document = new Document
            {
                Id = Guid.Empty
            };

            return PartialView("_CreateOrEdit", document);
        }

        // POST: Document/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Document document, IFormFile? uploadedFile, string? saveAction)
        {
            var isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            if (document.ProductId == null || document.ProductId == Guid.Empty)
            {
                if (isAjax)
                {
                    return Json(new { success = false, message = "Product is required." });
                }
                ModelState.AddModelError("", "Product is required.");
                return PartialView("_CreateOrEdit", document);
            }

            var productExists = await _context.Products.AnyAsync(p => p.Id == document.ProductId);
            if (!productExists)
            {
                if (isAjax)
                {
                    return Json(new { success = false, message = "Invalid product." });
                }
                ModelState.AddModelError("", "Invalid product.");
                return PartialView("_CreateOrEdit", document);
            }

            // Remove navigation properties from validation
            ModelState.Remove("Product");
            ModelState.Remove("Company");
            ModelState.Remove("CreatedByUserId");
            ModelState.Remove("UpdatedByUserId");
            ModelState.Remove("DateAdded");
            ModelState.Remove("DateUpdated");
            ModelState.Remove("DateDeleted");
            ModelState.Remove("Link");

            if (!ModelState.IsValid)
            {
                if (isAjax)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                    return Json(new { success = false, message = string.Join(", ", errors) });
                }
                return PartialView("_CreateOrEdit", document);
            }

            try
            {
                // Get the product to retrieve its CompanyId
                var product = await _context.Products.FindAsync(document.ProductId);
                if (product == null)
                {
                    if (isAjax)
                    {
                        return Json(new { success = false, message = "Product not found." });
                    }
                    ModelState.AddModelError("", "Product not found.");
                    return PartialView("_CreateOrEdit", document);
                }

                // Handle file upload
                if (uploadedFile != null && uploadedFile.Length > 0)
                {
                    var uploadsFolder = Path.Combine(_environment.WebRootPath, "uploads", "documents");
                    Directory.CreateDirectory(uploadsFolder);

                    var uniqueFileName = Guid.NewGuid().ToString() + "_" + Path.GetFileName(uploadedFile.FileName);
                    var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                    using (var fileStream = new FileStream(filePath, FileMode.Create))
                    {
                        await uploadedFile.CopyToAsync(fileStream);
                    }

                    document.Link = "/uploads/documents/" + uniqueFileName;
                }

                document.Id = Guid.NewGuid();
                document.CompanyId = product.CompanyId ?? Guid.Empty;
                document.DateAdded = DateTime.UtcNow;
                document.IsActive = true;

                _context.Add(document);
                await _context.SaveChangesAsync();

                TempData["Success"] = $"Document '{document.Title}' created successfully!";

                // Return JSON for AJAX requests
                if (isAjax)
                {
                    if (saveAction == "saveAndNew")
                    {
                        return Json(new { success = true, action = "saveAndNew", companyId = document.CompanyId });
                    }
                    return Json(new { success = true, companyId = document.CompanyId });
                }

                return RedirectToAction(nameof(Index), new { companyId = document.CompanyId });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                var fullMessage = $"Error saving document: {innerMessage}";
                
                if (isAjax)
                {
                    return Json(new { success = false, message = fullMessage });
                }
                ModelState.AddModelError("", fullMessage);
                return PartialView("_CreateOrEdit", document);
            }
        }

        // GET: Document/Edit/5
        public async Task<IActionResult> Edit(Guid? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var document = await _context.Documents
                .Include(d => d.Product)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (document == null)
            {
                return NotFound();
            }

            if (document.ProductId == null || document.ProductId == Guid.Empty)
            {
                return BadRequest("Document must be associated with a product.");
            }

            ViewBag.CompanyId = document.CompanyId;
            ViewBag.Products = await _context.Products
                .Where(p => p.CompanyId == document.CompanyId)
                .OrderBy(p => p.ProductName)
                .ToListAsync();

            return PartialView("_CreateOrEdit", document);
        }

        // POST: Document/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Guid id, Document document, IFormFile? uploadedFile)
        {
            var isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            if (id != document.Id)
            {
                if (isAjax)
                {
                    return Json(new { success = false, message = "Invalid document ID." });
                }
                return NotFound();
            }

            // Remove navigation properties from validation
            ModelState.Remove("Product");
            ModelState.Remove("Company");
            ModelState.Remove("CreatedByUserId");
            ModelState.Remove("UpdatedByUserId");
            ModelState.Remove("DateAdded");
            ModelState.Remove("DateUpdated");
            ModelState.Remove("DateDeleted");
            ModelState.Remove("Link");

            if (!ModelState.IsValid)
            {
                if (isAjax)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                    return Json(new { success = false, message = string.Join(", ", errors) });
                }
                return PartialView("_CreateOrEdit", document);
            }

            try
            {
                var existingDocument = await _context.Documents.FindAsync(id);

                if (existingDocument == null)
                {
                    if (isAjax)
                    {
                        return Json(new { success = false, message = "Document not found." });
                    }
                    return NotFound();
                }

                // Handle file upload
                if (uploadedFile != null && uploadedFile.Length > 0)
                {
                    var uploadsFolder = Path.Combine(_environment.WebRootPath, "uploads", "documents");
                    Directory.CreateDirectory(uploadsFolder);

                    var uniqueFileName = Guid.NewGuid().ToString() + "_" + Path.GetFileName(uploadedFile.FileName);
                    var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                    using (var fileStream = new FileStream(filePath, FileMode.Create))
                    {
                        await uploadedFile.CopyToAsync(fileStream);
                    }

                    // Delete old file if exists
                    if (!string.IsNullOrEmpty(existingDocument.Link))
                    {
                        var oldFilePath = Path.Combine(_environment.WebRootPath, existingDocument.Link.TrimStart('/'));
                        if (System.IO.File.Exists(oldFilePath))
                        {
                            System.IO.File.Delete(oldFilePath);
                        }
                    }

                    existingDocument.Link = "/uploads/documents/" + uniqueFileName;
                }

                existingDocument.DocumentCode = document.DocumentCode;
                existingDocument.Title = document.Title;
                existingDocument.ProductId = document.ProductId;
                existingDocument.DateUpdated = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                TempData["Success"] = $"Document '{document.Title}' updated successfully!";

                // Return JSON for AJAX requests
                if (isAjax)
                {
                    return Json(new { success = true, companyId = existingDocument.CompanyId });
                }

                return RedirectToAction(nameof(Index), new { companyId = existingDocument.CompanyId });
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!DocumentExists(document.Id))
                {
                    if (isAjax)
                    {
                        return Json(new { success = false, message = "Document not found." });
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
                var fullMessage = $"Error updating document: {innerMessage}";
                
                if (isAjax)
                {
                    return Json(new { success = false, message = fullMessage });
                }
                ModelState.AddModelError("", fullMessage);
                return PartialView("_CreateOrEdit", document);
            }
        }

        // POST: Document/DeleteConfirmed
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(Guid id)
        {
            var document = await _context.Documents.FindAsync(id);
            Guid? companyId = null;

            if (document != null)
            {
                companyId = document.CompanyId;
                
                // Soft delete
                document.IsDeleted = true;
                document.DateDeleted = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                
                TempData["Success"] = $"Document '{document.Title}' deleted successfully!";
            }
            else
            {
                TempData["Error"] = "Document not found.";
            }

            return RedirectToAction(nameof(Index), new { companyId = companyId });
        }

        private bool DocumentExists(Guid id)
        {
            return _context.Documents.Any(e => e.Id == id);
        }
    }
}
