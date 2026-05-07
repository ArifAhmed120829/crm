using CRM.Core.Models;
using CRM.DataAccess.Data;
using CRM.Application.Attributes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "Manager", "TeamLead")]
    public class PipelineController : Controller
    {
        private readonly AppDbContext _context;

        public PipelineController(AppDbContext context)
        {
            _context = context;
        }

        // GET: Pipeline - Company view only
        public async Task<IActionResult> Index(Guid? companyId)
        {
            if (companyId == null)
            {
                TempData["Error"] = "Pipelines must be accessed through a company.";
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
            ViewBag.ProductId = null;
            ViewBag.ProductName = null;
            ViewBag.IsCompanyView = true;

            var pipelines = await _context.Pipelines
                .Include(p => p.Product)
                .Where(p => p.Product.CompanyId == companyId && !p.IsDeleted)
                .OrderByDescending(p => p.DateAdded)
                .ToListAsync();

            // Check if there are products without pipelines
            var productsWithPipelines = pipelines.Select(p => p.ProductId).ToList();
            var hasAvailableProducts = await _context.Products
                .AnyAsync(p => p.CompanyId == companyId && !productsWithPipelines.Contains(p.Id));
            ViewBag.HasAvailableProducts = hasAvailableProducts;

            return View(pipelines);
        }

        // GET: Pipeline/Create
        public async Task<IActionResult> Create(Guid? companyId)
        {
            if (companyId == null)
            {
                return BadRequest("CompanyId is required to create a pipeline.");
            }

            var company = await _context.Companies.FindAsync(companyId);
            if (company == null)
            {
                return BadRequest("Invalid company.");
            }

            ViewBag.CompanyId = companyId;
            
            // Get products that don't have an active pipeline yet
            var productsWithPipelines = await _context.Pipelines
                .Where(p => !p.IsDeleted)
                .Select(p => p.ProductId)
                .ToListAsync();
            
            ViewBag.Products = await _context.Products
                .Where(p => p.CompanyId == companyId && !productsWithPipelines.Contains(p.Id))
                .OrderBy(p => p.ProductName)
                .ToListAsync();

            var pipeline = new Pipeline
            {
                Id = Guid.Empty
            };

            return PartialView("_CreateOrEdit", pipeline);
        }

        // POST: Pipeline/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Pipeline pipeline, string? saveAction)
        {
            var isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            if (pipeline.ProductId == null || pipeline.ProductId == Guid.Empty)
            {
                if (isAjax)
                {
                    return Json(new { success = false, message = "Product is required." });
                }
                ModelState.AddModelError("", "Product is required.");
                return PartialView("_CreateOrEdit", pipeline);
            }

            // Check if product already has an active pipeline (not deleted)
            var existingPipeline = await _context.Pipelines
                .FirstOrDefaultAsync(p => p.ProductId == pipeline.ProductId && !p.IsDeleted);
            
            if (existingPipeline != null)
            {
                if (isAjax)
                {
                    return Json(new { success = false, message = "This product already has a pipeline. Each product can only have one pipeline template." });
                }
                ModelState.AddModelError("", "This product already has a pipeline. Each product can only have one pipeline template.");
                return PartialView("_CreateOrEdit", pipeline);
            }

            var productExists = await _context.Products.AnyAsync(p => p.Id == pipeline.ProductId);
            if (!productExists)
            {
                if (isAjax)
                {
                    return Json(new { success = false, message = "Invalid product." });
                }
                ModelState.AddModelError("", "Invalid product.");
                return PartialView("_CreateOrEdit", pipeline);
            }

            // Remove navigation properties from validation
            ModelState.Remove("Product");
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
                return PartialView("_CreateOrEdit", pipeline);
            }

            try
            {
                // Get the product to retrieve its CompanyId
                var product = await _context.Products.FindAsync(pipeline.ProductId);
                if (product == null)
                {
                    if (isAjax)
                    {
                        return Json(new { success = false, message = "Product not found." });
                    }
                    ModelState.AddModelError("", "Product not found.");
                    return PartialView("_CreateOrEdit", pipeline);
                }

                pipeline.Id = Guid.NewGuid();
                pipeline.CompanyId = product.CompanyId ?? Guid.Empty;
                pipeline.DateAdded = DateTime.UtcNow;
                pipeline.IsActive = true;

                // Ensure StageDurationDays has a valid value
                if (pipeline.StageDurationDays <= 0)
                {
                    pipeline.StageDurationDays = 15; // Default to 15 days
                }

                _context.Add(pipeline);
                await _context.SaveChangesAsync();

                TempData["Success"] = $"Pipeline '{pipeline.Name}' created successfully!";

                // Return JSON for AJAX requests
                if (isAjax)
                {
                    if (saveAction == "saveAndNew")
                    {
                        return Json(new { success = true, action = "saveAndNew", productId = pipeline.ProductId });
                    }
                    return Json(new { success = true, productId = pipeline.ProductId });
                }

                // Fallback for non-AJAX
                if (saveAction == "saveAndNew")
                {
                    return Json(new { success = true, action = "saveAndNew", productId = pipeline.ProductId });
                }

                return RedirectToAction(nameof(Index), new { companyId = pipeline.CompanyId });
            }
            catch (Exception ex)
            {
                // Log the full exception details
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                var fullMessage = $"Error saving pipeline: {innerMessage}";
                
                if (isAjax)
                {
                    return Json(new { success = false, message = fullMessage });
                }
                ModelState.AddModelError("", fullMessage);
                return PartialView("_CreateOrEdit", pipeline);
            }
        }

        // GET: Pipeline/Edit/5
        public async Task<IActionResult> Edit(Guid? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var pipeline = await _context.Pipelines
                .Include(p => p.Product)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (pipeline == null)
            {
                return NotFound();
            }

            if (pipeline.ProductId == null || pipeline.ProductId == Guid.Empty)
            {
                return BadRequest("Pipeline must be associated with a product.");
            }

            return PartialView("_CreateOrEdit", pipeline);
        }

        // GET: Pipeline/Details/5
        public async Task<IActionResult> Details(Guid? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var pipeline = await _context.Pipelines
                .Include(p => p.Product)
                .ThenInclude(p => p.Company)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (pipeline == null)
            {
                return NotFound();
            }

            return View(pipeline);
        }

        // POST: Pipeline/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Guid id, Pipeline pipeline)
        {
            var isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            if (id != pipeline.Id)
            {
                if (isAjax)
                {
                    return Json(new { success = false, message = "Invalid pipeline ID." });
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

            if (!ModelState.IsValid)
            {
                if (isAjax)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                    return Json(new { success = false, message = string.Join(", ", errors) });
                }
                return PartialView("_CreateOrEdit", pipeline);
            }

            try
            {
                var existingPipeline = await _context.Pipelines.FindAsync(id);

                if (existingPipeline == null)
                {
                    if (isAjax)
                    {
                        return Json(new { success = false, message = "Pipeline not found." });
                    }
                    return NotFound();
                }

                existingPipeline.Name = pipeline.Name;
                existingPipeline.Stage = pipeline.Stage;
                existingPipeline.StageDurationDays = pipeline.StageDurationDays > 0 ? pipeline.StageDurationDays : 15;
                existingPipeline.StageConditions = pipeline.StageConditions;
                existingPipeline.DateUpdated = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                TempData["Success"] = $"Pipeline '{pipeline.Name}' updated successfully!";

                // Return JSON for AJAX requests
                if (isAjax)
                {
                    return Json(new { success = true, productId = existingPipeline.ProductId });
                }

                return RedirectToAction(nameof(Index), new { productId = existingPipeline.ProductId });
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!PipelineExists(pipeline.Id))
                {
                    if (isAjax)
                    {
                        return Json(new { success = false, message = "Pipeline not found." });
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
                var fullMessage = $"Error updating pipeline: {innerMessage}";
                
                if (isAjax)
                {
                    return Json(new { success = false, message = fullMessage });
                }
                ModelState.AddModelError("", fullMessage);
                return PartialView("_CreateOrEdit", pipeline);
            }
        }

        // POST: Pipeline/DeleteConfirmed
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(Guid id)
        {
            var pipeline = await _context.Pipelines.FindAsync(id);
            Guid? companyId = null;

            if (pipeline != null)
            {
                // Get the product to retrieve CompanyId
                var product = await _context.Products.FindAsync(pipeline.ProductId);
                companyId = product?.CompanyId;
                
                // Soft delete
                pipeline.IsDeleted = true;
                pipeline.DateDeleted = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                
                TempData["Success"] = $"Pipeline '{pipeline.Name}' deleted successfully!";
            }
            else
            {
                TempData["Error"] = "Pipeline not found.";
            }

            return RedirectToAction(nameof(Index), new { companyId = companyId });
        }

        private bool PipelineExists(Guid id)
        {
            return _context.Pipelines.Any(e => e.Id == id);
        }

        // GET: Pipeline/GetAvailableProducts - Returns products without pipelines
        [HttpGet]
        public async Task<IActionResult> GetAvailableProducts(Guid companyId)
        {
            var productsWithPipelines = await _context.Pipelines
                .Where(p => !p.IsDeleted)
                .Select(p => p.ProductId)
                .ToListAsync();
            
            var availableProducts = await _context.Products
                .Where(p => p.CompanyId == companyId && !productsWithPipelines.Contains(p.Id))
                .OrderBy(p => p.ProductName)
                .Select(p => new { id = p.Id, name = p.ProductName })
                .ToListAsync();
            
            return Json(availableProducts);
        }

    }
}
