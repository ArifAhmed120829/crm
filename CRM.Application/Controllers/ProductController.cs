using CRM.Core.Models;
using CRM.DataAccess.Data;
using CRM.Application.Attributes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using OfficeOpenXml;
using System.Text;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "Manager", "TeamLead")]
    public class ProductController : Controller
    {
        private readonly AppDbContext _context;
        private readonly CRM.Application.Services.ActivityTemplateService _templateService;

        public ProductController(AppDbContext context, CRM.Application.Services.ActivityTemplateService templateService)
        {
            _context = context;
            _templateService = templateService;
        }

        // GET: Product - Must be accessed with companyId
        public async Task<IActionResult> Index(Guid? companyId)
        {
            if (companyId == null)
            {
                // Products must be accessed within a company context
                TempData["Error"] = "Products must be accessed through a company.";
                return RedirectToAction("Index", "Company");
            }

            // Verify company exists
            var company = await _context.Companies.FindAsync(companyId);
            if (company == null)
            {
                TempData["Error"] = "Company not found.";
                return RedirectToAction("Index", "Company");
            }

            ViewBag.CompanyId = companyId;
            ViewBag.CompanyName = company.CompanyName;
            
            var products = await _context.Products
                                         .Where(p => p.CompanyId == companyId && !p.IsDeleted && p.IsActive)
                                         .Include(p => p.SubModules)
                                         .OrderByDescending(p => p.DateAdded)
                                         .ToListAsync();
            
            return View(products);
        }

        // GET: Product/MigrateTemplates - Admin page to populate existing products with default templates
        public IActionResult MigrateTemplates()
        {
            return View();
        }

        // POST: Product/PopulateDefaultTemplates - One-time migration for existing products
        [HttpPost]
        public async Task<IActionResult> PopulateDefaultTemplates()
        {
            try
            {
                // Get all active products
                var products = await _context.Products
                    .Where(p => p.IsActive && !p.IsDeleted && p.CompanyId != null)
                    .ToListAsync();

                int processedCount = 0;
                int skippedCount = 0;
                var errors = new List<string>();

                foreach (var product in products)
                {
                    // Check if product already has templates
                    var hasTemplates = await _context.ProductMeddicTemplates
                        .AnyAsync(t => t.ProductId == product.Id && !t.IsDeleted);

                    if (hasTemplates)
                    {
                        skippedCount++;
                        continue;
                    }

                    try
                    {
                        // Create default templates for this product
                        await _templateService.CreateDefaultTemplatesForProduct(product.Id, product.CompanyId.Value);
                        processedCount++;
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"Product '{product.ProductName}' (ID: {product.Id}): {ex.Message}");
                    }
                }

                var message = $"Successfully populated {processedCount} product(s) with default templates. " +
                              $"Skipped {skippedCount} product(s) that already have templates.";

                if (errors.Any())
                {
                    message += $" Errors: {string.Join("; ", errors)}";
                }

                return Json(new
                {
                    success = true,
                    message = message,
                    processed = processedCount,
                    skipped = skippedCount,
                    errors = errors
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Error populating templates: " + ex.Message
                });
            }
        }

        // GET: Product/Create - Requires companyId
        public async Task<IActionResult> Create(Guid? companyId)
        {
            if (companyId == null)
            {
                return BadRequest("CompanyId is required to create a product.");
            }

            // Verify company exists
            var companyExists = await _context.Companies.AnyAsync(c => c.Id == companyId);
            if (!companyExists)
            {
                return BadRequest("Invalid company.");
            }

            var product = new Product 
            { 
                Id = Guid.Empty,  // Explicitly set to empty for create form
                CompanyId = companyId.Value 
            };
            
            ViewBag.IsEditMode = false;
            return PartialView("_CreateOrEdit", product);
        }

        // POST: Product/Create - Requires valid companyId
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Product product, string? saveAction)
        {
            // Ensure companyId is provided
            if (product.CompanyId == null || product.CompanyId == Guid.Empty)
            {
                ModelState.AddModelError("", "Company is required.");
                ViewBag.IsEditMode = false;
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return PartialView("_CreateOrEdit", product);
                return PartialView("_CreateOrEdit", product);
            }

            // Verify user has access to this company (Admin users bypass this check)
            var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            if (userRole != "Admin")
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrEmpty(userId) && Guid.TryParse(userId, out Guid userGuid))
                {
                    var hasAccess = await _context.UserCompanies
                        .AnyAsync(uc => uc.UserId == userGuid && 
                                       uc.CompanyId == product.CompanyId && 
                                       uc.IsActive);
                    
                    if (!hasAccess)
                    {
                        TempData["Error"] = "You don't have access to create products for this company.";
                        return RedirectToAction(nameof(Index), new { companyId = product.CompanyId });
                    }
                }
            }

            // Verify company exists
            var companyExists = await _context.Companies.AnyAsync(c => c.Id == product.CompanyId);
            if (!companyExists)
            {
                ModelState.AddModelError("", "Invalid company.");
                ViewBag.IsEditMode = false;
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return PartialView("_CreateOrEdit", product);
                return PartialView("_CreateOrEdit", product);
            }

            // Remove validation errors for navigation properties and inherited properties
            ModelState.Remove("Company");
            ModelState.Remove("Documents");
            ModelState.Remove("Pipelines");
            
            // Remove SubModules collection validation errors
            if (product.SubModules != null)
            {
                for (int i = 0; i < product.SubModules.Count; i++)
                {
                    ModelState.Remove($"SubModules[{i}].Product");
                    ModelState.Remove($"SubModules[{i}].Company");
                    ModelState.Remove($"SubModules[{i}].CompanyId");
                    ModelState.Remove($"SubModules[{i}].ProductId");
                    ModelState.Remove($"SubModules[{i}].DateAdded");
                    ModelState.Remove($"SubModules[{i}].DateUpdated");
                    ModelState.Remove($"SubModules[{i}].DateDeleted");
                    ModelState.Remove($"SubModules[{i}].CreatedByUserId");
                    ModelState.Remove($"SubModules[{i}].UpdatedByUserId");
                    ModelState.Remove($"SubModules[{i}].SubModuleName"); // Remove if empty
                }
            }
            
            // Remove the entire SubModules collection validation if it's empty or null
            ModelState.Remove("SubModules");

            if (ModelState.IsValid)
            {
                try
                {
                    product.Id = Guid.NewGuid();
                    product.DateAdded = DateTime.UtcNow;
                    
                    // Handle submodules - filter out empty ones
                    if (product.SubModules != null && product.SubModules.Any())
                    {
                        var validSubModules = new List<ProductSubModule>();
                        foreach (var subModule in product.SubModules)
                        {
                            // Only add submodules with names
                            if (!string.IsNullOrWhiteSpace(subModule.SubModuleName))
                            {
                                subModule.Id = Guid.NewGuid();
                                subModule.ProductId = product.Id;
                                subModule.CompanyId = product.CompanyId.Value;
                                subModule.DateAdded = DateTime.UtcNow;
                                validSubModules.Add(subModule);
                            }
                        }
                        // Only set submodules if there are valid ones
                        product.SubModules = validSubModules.Any() ? validSubModules : null;
                    }
                    else
                    {
                        // No submodules - set to null
                        product.SubModules = null;
                    }

                    _context.Add(product);
                    await _context.SaveChangesAsync();
                    
                    // Create default activity templates for the new product
                    await _templateService.CreateDefaultTemplatesForProduct(product.Id, product.CompanyId.Value);
                    
                    TempData["Success"] = $"Product '{product.ProductName}' created successfully!";
                    
                    // If "Save & New", return JSON to indicate success and reload form
                    if (saveAction == "saveAndNew")
                    {
                        return Json(new { success = true, action = "saveAndNew", companyId = product.CompanyId });
                    }
                    
                    // Regular save - redirect to Index
                    return RedirectToAction(nameof(Index), new { companyId = product.CompanyId });
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("", $"Error saving product: {ex.Message}");
                    ViewBag.IsEditMode = false;
                    return PartialView("_CreateOrEdit", product);
                }
            }
            
            ViewBag.IsEditMode = false;
            return PartialView("_CreateOrEdit", product);
        }

        // GET: Product/Edit/5 - Requires product to have valid company
        public async Task<IActionResult> Edit(Guid? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var product = await _context.Products
                .Include(p => p.SubModules)
                .Include(p => p.Company)
                .FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted && m.IsActive);
                
            if (product == null)
            {
                return NotFound();
            }

            // Ensure product has valid company
            if (product.CompanyId == null || product.CompanyId == Guid.Empty)
            {
                return BadRequest("Product must be associated with a company.");
            }

            // Verify user has access to this company (Admin users bypass this check)
            var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            if (userRole != "Admin")
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrEmpty(userId) && Guid.TryParse(userId, out Guid userGuid))
                {
                    var hasAccess = await _context.UserCompanies
                        .AnyAsync(uc => uc.UserId == userGuid && 
                                       uc.CompanyId == product.CompanyId && 
                                       uc.IsActive);
                    
                    if (!hasAccess)
                    {
                        TempData["Error"] = "You don't have access to edit products for this company.";
                        return RedirectToAction(nameof(Index), new { companyId = product.CompanyId });
                    }
                }
            }

            ViewBag.IsEditMode = true;
            return PartialView("_CreateOrEdit", product);
        }

        // POST: Product/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Guid id, Product product)
        {
            if (id != product.Id)
            {
                return Json(new { success = false, message = "Invalid product ID." });
            }

            // Load the existing product to get the authoritative CompanyId and verify it exists
            var existingProduct = await _context.Products
                .Include(p => p.SubModules)
                .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted && p.IsActive);

            if (existingProduct == null)
            {
                return Json(new { success = false, message = "Product not found." });
            }

            // Verify user has access to this company (Admin users bypass this check)
            var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            if (userRole != "Admin")
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrEmpty(userId) && Guid.TryParse(userId, out Guid userGuid))
                {
                    var hasAccess = await _context.UserCompanies
                        .AnyAsync(uc => uc.UserId == userGuid && 
                                       uc.CompanyId == existingProduct.CompanyId && // Use DB value
                                       uc.IsActive);
                    
                    if (!hasAccess)
                    {
                        return Json(new { success = false, message = "You don't have access to edit products for this company." });
                    }
                }
            }

            // Remove validation errors for navigation properties
            ModelState.Remove("Company");
            ModelState.Remove("Documents");
            ModelState.Remove("Pipelines");
            
            // Remove SubModules collection validation errors
            if (product.SubModules != null)
            {
                for (int i = 0; i < product.SubModules.Count; i++)
                {
                    ModelState.Remove($"SubModules[{i}].Product");
                    ModelState.Remove($"SubModules[{i}].Company");
                    ModelState.Remove($"SubModules[{i}].CompanyId");
                    ModelState.Remove($"SubModules[{i}].ProductId");
                    ModelState.Remove($"SubModules[{i}].DateAdded");
                    ModelState.Remove($"SubModules[{i}].DateUpdated");
                    ModelState.Remove($"SubModules[{i}].DateDeleted");
                    ModelState.Remove($"SubModules[{i}].CreatedByUserId");
                    ModelState.Remove($"SubModules[{i}].UpdatedByUserId");
                    ModelState.Remove($"SubModules[{i}].SubModuleName");
                }
            }

            ModelState.Remove("SubModules");

            if (ModelState.IsValid)
            {
                try
                {
                    // Update parent properties
                    existingProduct.ProductName = product.ProductName;
                    existingProduct.ProductCode = product.ProductCode;
                    existingProduct.Description = product.Description;
                    existingProduct.Category = product.Category;
                    existingProduct.Price = product.Price;
                    existingProduct.DateUpdated = DateTime.UtcNow;

                    // Get valid submodules from the form
                    var validNewSubModules = product.SubModules?
                        .Where(s => !string.IsNullOrWhiteSpace(s.SubModuleName))
                        .ToList() ?? new List<ProductSubModule>();

                    // Get IDs of submodules that should be kept
                    var newSubModuleIds = validNewSubModules
                        .Where(s => s.Id != Guid.Empty)
                        .Select(s => s.Id)
                        .ToList();

                    // Remove submodules that are no longer in the list
                    var subModulesToRemove = existingProduct.SubModules?
                        .Where(s => !newSubModuleIds.Contains(s.Id))
                        .ToList();
                    
                    if (subModulesToRemove != null && subModulesToRemove.Any())
                    {
                        _context.ProductSubModules.RemoveRange(subModulesToRemove);
                    }

                    // Update or add submodules
                    foreach (var subModule in validNewSubModules)
                    {
                        if (subModule.Id != Guid.Empty)
                        {
                            // Update existing submodule
                            var existingSubModule = existingProduct.SubModules?
                                .FirstOrDefault(s => s.Id == subModule.Id);
                                
                            if (existingSubModule != null)
                            {
                                existingSubModule.SubModuleName = subModule.SubModuleName;
                                existingSubModule.Description = subModule.Description;
                                existingSubModule.DateUpdated = DateTime.UtcNow;
                            }
                        }
                        else
                        {
                            // Add new submodule
                            var newSubModule = new ProductSubModule
                            {
                                Id = Guid.NewGuid(),
                                ProductId = existingProduct.Id,
                                CompanyId = existingProduct.CompanyId.Value,
                                SubModuleName = subModule.SubModuleName,
                                Description = subModule.Description,
                                DateAdded = DateTime.UtcNow,
                                IsActive = true
                            };
                            
                            if (existingProduct.SubModules == null)
                                existingProduct.SubModules = new List<ProductSubModule>();
                                
                            existingProduct.SubModules.Add(newSubModule);
                        }
                    }

                    await _context.SaveChangesAsync();
                    
                    TempData["Success"] = $"Product '{product.ProductName}' updated successfully!";
                    
                    // Return success for AJAX handling
                    return RedirectToAction(nameof(Index), new { companyId = existingProduct.CompanyId });
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ProductExists(product.Id))
                    {
                        return Json(new { success = false, message = "Product no longer exists." });
                    }
                    else
                    {
                        throw;
                    }
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("", $"Error updating product: {ex.Message}");
                    ViewBag.IsEditMode = true;
                    return PartialView("_CreateOrEdit", product);
                }
            }
            ViewBag.IsEditMode = true;
            return PartialView("_CreateOrEdit", product);
        }
        
        // GET: Product/Delete/5 - Requires valid company context
        public async Task<IActionResult> Delete(Guid? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var product = await _context.Products
                .Include(p => p.SubModules)
                .Include(p => p.Company)
                .Include(p => p.Documents)
                .Include(p => p.Pipelines)
                .FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted && m.IsActive);
                
            if (product == null)
            {
                return NotFound();
            }

            // Ensure product has valid company
            if (product.CompanyId == null || product.CompanyId == Guid.Empty)
            {
                TempData["Error"] = "Product must be associated with a company.";
                return RedirectToAction("Index", "Company");
            }
            
            // Check if any pipelines have associated leads
            if (product.Pipelines != null && product.Pipelines.Any())
            {
                var pipelineIds = product.Pipelines.Select(p => p.Id).ToList();
                var leadsCount = await _context.Leads.CountAsync(l => pipelineIds.Contains(l.PipelineId.Value));
                
                if (leadsCount > 0)
                {
                    ViewBag.HasLeads = true;
                    ViewBag.LeadsCount = leadsCount;
                }
            }

            return View(product);
        }

        // POST: Product/DeleteConfirmed
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(Guid id)
        {
            var product = await _context.Products
                .Include(p => p.Documents)
                .Include(p => p.Pipelines)
                .Include(p => p.SubModules)
                .FirstOrDefaultAsync(p => p.Id == id);
            
            Guid? companyId = null;
            
            if (product != null)
            {
                companyId = product.CompanyId;
                
                // Soft delete: Set IsDeleted = true and IsActive = false
                product.IsDeleted = true;
                product.IsActive = false;
                product.DateDeleted = DateTime.UtcNow;
                
                // Soft delete related Documents
                if (product.Documents != null && product.Documents.Any())
                {
                    foreach (var doc in product.Documents)
                    {
                        doc.IsDeleted = true;
                        doc.IsActive = false;
                        doc.DateDeleted = DateTime.UtcNow;
                    }
                }
                
                // Soft delete related Pipelines (only if no active leads)
                if (product.Pipelines != null && product.Pipelines.Any())
                {
                    var pipelineIds = product.Pipelines.Select(p => p.Id).ToList();
                    var hasActiveLeads = await _context.Leads
                        .AnyAsync(l => pipelineIds.Contains(l.PipelineId.Value) && l.IsActive && !l.IsDeleted);
                    
                    if (hasActiveLeads)
                    {
                        TempData["Error"] = $"Cannot delete product '{product.ProductName}' because it has pipelines with active leads. Please remove or reassign the leads first.";
                        return RedirectToAction(nameof(Index), new { companyId = companyId });
                    }
                    
                    foreach (var pipeline in product.Pipelines)
                    {
                        pipeline.IsDeleted = true;
                        pipeline.IsActive = false;
                        pipeline.DateDeleted = DateTime.UtcNow;
                    }
                }
                
                // Soft delete related SubModules
                if (product.SubModules != null && product.SubModules.Any())
                {
                    foreach (var subModule in product.SubModules)
                    {
                        subModule.IsDeleted = true;
                        subModule.IsActive = false;
                        subModule.DateDeleted = DateTime.UtcNow;
                    }
                }
                
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Product '{product.ProductName}' and all related data deleted successfully!";
            }
            else
            {
                TempData["Error"] = "Product not found.";
            }

            return RedirectToAction(nameof(Index), new { companyId = companyId });
        }

        // GET: Product/GetProductDetails/5 - For delete modal
        [HttpGet]
        public async Task<IActionResult> GetProductDetails(Guid id)
        {
            var product = await _context.Products
                .Include(p => p.SubModules)
                .FirstOrDefaultAsync(p => p.Id == id);
                
            if (product == null)
            {
                return NotFound();
            }
            
            return Json(new
            {
                productCode = product.ProductCode,
                description = product.Description,
                subModules = product.SubModules?.Select(s => s.SubModuleName).ToList()
            });
        }
        
        // POST: Product/DeleteSubModule
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteSubModule(Guid subModuleId, Guid productId)
        {
            var subModule = await _context.ProductSubModules.FindAsync(subModuleId);
            var product = await _context.Products.FindAsync(productId);
            
            if (subModule != null)
            {
                _context.ProductSubModules.Remove(subModule);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"SubModule '{subModule.SubModuleName}' deleted successfully!";
            }
            else
            {
                TempData["Error"] = "SubModule not found.";
            }

            return RedirectToAction(nameof(Index), new { companyId = product?.CompanyId });
        }
        
        
        
        
        
        
        
        // GET: Product/ScoringCriteria?productId={guid}
        public async Task<IActionResult> ScoringCriteria(Guid productId)
        {
            var product = await _context.Products
                .Include(p => p.Company)
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null)
            {
                TempData["Error"] = "Product not found.";
                return RedirectToAction("Index", "Company");
            }

            var criteria = await _context.ProductScoringCriteria
                .Where(c => c.ProductId == productId && !c.IsDeleted)
                .OrderBy(c => c.SortOrder)
                .ToListAsync();

            ViewBag.ProductId = productId;
            ViewBag.ProductName = product.ProductName;
            ViewBag.CompanyId = product.CompanyId;
            ViewBag.CompanyName = product.Company?.CompanyName;
            ViewBag.Criteria = criteria;

            return View();
        }

        // POST: Product/SaveScoringCriteria
        [HttpPost]
        public async Task<IActionResult> SaveScoringCriteria([FromBody] SaveScoringCriteriaRequest request)
        {
            try
            {
                var product = await _context.Products.FindAsync(request.ProductId);
                if (product == null)
                {
                    return Json(new { success = false, message = "Product not found" });
                }

                // Validate that scores sum to 100
                var totalScore = request.Criteria.Sum(c => c.Score);
                if (totalScore != 100)
                {
                    return Json(new { success = false, message = $"Total score must equal 100. Current total: {totalScore}" });
                }

                // Delete existing criteria for this product
                var existingCriteria = await _context.ProductScoringCriteria
                    .Where(c => c.ProductId == request.ProductId)
                    .ToListAsync();
                _context.ProductScoringCriteria.RemoveRange(existingCriteria);

                // Add new criteria
                int sortOrder = 1;
                foreach (var criteriaDto in request.Criteria)
                {
                    var criteria = new ProductScoringCriteria
                    {
                        Id = Guid.NewGuid(),
                        ProductId = request.ProductId,
                        CriteriaName = criteriaDto.CriteriaName,
                        Score = criteriaDto.Score,
                        SortOrder = sortOrder++,
                        CompanyId = product.CompanyId ?? Guid.Empty,
                        DateAdded = DateTime.UtcNow,
                        IsActive = true,
                        IsDeleted = false
                    };
                    _context.ProductScoringCriteria.Add(criteria);
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Scoring criteria saved successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error saving criteria: " + ex.Message });
            }
        }

        // GET: Product/GetScoringCriteria?productId={guid}
        [HttpGet]
        public async Task<IActionResult> GetScoringCriteria(Guid productId)
        {
            try
            {
                var product = await _context.Products.FindAsync(productId);
                if (product == null)
                {
                    return Json(new { success = false, message = "Product not found" });
                }

                var criteria = await _context.ProductScoringCriteria
                    .Where(c => c.ProductId == productId && !c.IsDeleted)
                    .OrderBy(c => c.SortOrder)
                    .Select(c => new
                    {
                        criteriaName = c.CriteriaName,
                        score = c.Score
                    })
                    .ToListAsync();

                if (!criteria.Any())
                {
                    return Json(new { success = false, message = "No scoring criteria found for this product" });
                }

                return Json(new
                {
                    success = true,
                    productName = product.ProductName,
                    criteria = criteria
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error loading criteria: " + ex.Message });
            }
        }

        // GET: Product/GetQualificationTemplates?productId={guid}&templateType={Meddic|Bant|Anum|SpinSelling|WhyQuestion}
        [HttpGet]
        public async Task<IActionResult> GetQualificationTemplates(Guid productId, string templateType)
        {
            try
            {
                var product = await _context.Products.FindAsync(productId);
                if (product == null)
                {
                    return Json(new { success = false, message = "Product not found" });
                }

                object templates = null;

                switch (templateType)
                {
                    case "Meddic":
                        templates = await _context.ProductMeddicTemplates
                            .Where(t => t.ProductId == productId && !t.IsDeleted)
                            .OrderBy(t => t.SortOrder)
                            .Select(t => new { t.Category, t.SubCategory })
                            .ToListAsync();
                        break;
                    case "Bant":
                        templates = await _context.ProductBantTemplates
                            .Where(t => t.ProductId == productId && !t.IsDeleted)
                            .OrderBy(t => t.SortOrder)
                            .Select(t => new { t.Category, t.SubCategory })
                            .ToListAsync();
                        break;
                    case "Anum":
                        templates = await _context.ProductAnumTemplates
                            .Where(t => t.ProductId == productId && !t.IsDeleted)
                            .OrderBy(t => t.SortOrder)
                            .Select(t => new { t.Category, t.SubCategory })
                            .ToListAsync();
                        break;
                    case "SpinSelling":
                        templates = await _context.ProductSpinSellingTemplates
                            .Where(t => t.ProductId == productId && !t.IsDeleted)
                            .OrderBy(t => t.SortOrder)
                            .Select(t => new { t.Category, t.SubCategory })
                            .ToListAsync();
                        break;
                    case "WhyQuestion":
                        templates = await _context.ProductWhyQuestionTemplates
                            .Where(t => t.ProductId == productId && !t.IsDeleted)
                            .OrderBy(t => t.SortOrder)
                            .Select(t => new { t.Category, t.SubCategory })
                            .ToListAsync();
                        break;
                    default:
                        return Json(new { success = false, message = "Invalid template type" });
                }

                return Json(new
                {
                    success = true,
                    productName = product.ProductName,
                    templates = templates
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error loading templates: " + ex.Message });
            }
        }

        private bool ProductExists(Guid id)
        {
            return _context.Products.Any(e => e.Id == id);
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Import()
        {
            var file = Request.Form.Files.FirstOrDefault();
            var companyIdStr = Request.Form["companyId"].FirstOrDefault();
            
            if (file == null || file.Length == 0)
            {
                return BadRequest(new { success = false, message = "No file uploaded. Please select a CSV or Excel file." });
            }

            if (string.IsNullOrEmpty(companyIdStr) || !Guid.TryParse(companyIdStr, out Guid companyId) || companyId == Guid.Empty)
            {
                return BadRequest(new { success = false, message = "Company ID is required for product import." });
            }

            try
            {
                var products = new List<Product>();
                var extension = Path.GetExtension(file.FileName).ToLower();

                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);
                    stream.Position = 0;

                    if (extension == ".csv")
                    {
                        products = ParseCsv(stream, companyId);
                    }
                    else if (extension == ".xlsx" || extension == ".xls")
                    {
                        products = ParseExcel(stream, companyId);
                    }
                    else
                    {
                        return BadRequest(new { success = false, message = $"Invalid file format '{extension}'. Only CSV (.csv) and Excel (.xlsx, .xls) files are supported." });
                    }
                }

                if (!products.Any())
                {
                    return BadRequest(new { success = false, message = "No valid products found in the file. Please ensure the file has a header row and at least one data row with Product Name and Product Code." });
                }

                // Validate product code uniqueness
                var productCodes = products.Select(p => p.ProductCode).ToList();
                var existingCodes = await _context.Products
                    .Where(p => p.CompanyId == companyId && productCodes.Contains(p.ProductCode))
                    .Select(p => p.ProductCode)
                    .ToListAsync();

                if (existingCodes.Any())
                {
                    return BadRequest(new { success = false, message = $"The following product codes already exist: {string.Join(", ", existingCodes)}" });
                }

                // Save products to database
                foreach (var product in products)
                {
                    // Ensure product has a new ID
                    product.Id = Guid.NewGuid();
                    product.DateAdded = DateTime.UtcNow;
                    product.DateUpdated = DateTime.UtcNow;
                    
                    // Set IDs for submodules
                    if (product.SubModules != null && product.SubModules.Any())
                    {
                        foreach (var subModule in product.SubModules)
                        {
                            subModule.Id = Guid.NewGuid();
                            subModule.ProductId = product.Id;
                            subModule.CompanyId = product.CompanyId.Value;
                            subModule.DateAdded = DateTime.UtcNow;
                            subModule.DateUpdated = DateTime.UtcNow;
                        }
                    }
                }
                
                await _context.Products.AddRangeAsync(products);
                await _context.SaveChangesAsync();

                // Create default activity templates for each imported product
                foreach (var product in products)
                {
                    await _templateService.CreateDefaultTemplatesForProduct(product.Id, product.CompanyId.Value);
                }

                return Json(new { success = true, message = $"{products.Count} product(s) imported successfully", count = products.Count });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Error importing products", error = ex.Message });
            }
        }

        private List<Product> ParseCsv(Stream stream, Guid companyId)
        {
            var products = new List<Product>();
            
            stream.Position = 0;
            var bom = new byte[2];
            stream.Read(bom, 0, 2);
            stream.Position = 0;
            
            var encoding = Encoding.UTF8;
            if (bom[0] == 0xFF && bom[1] == 0xFE)
            {
                encoding = Encoding.Unicode;
            }
            else if (bom[0] == 0xFE && bom[1] == 0xFF)
            {
                encoding = Encoding.BigEndianUnicode;
            }
            
            using (var reader = new StreamReader(stream, encoding))
            {
                var headerLine = reader.ReadLine();
                
                if (string.IsNullOrEmpty(headerLine)) 
                {
                    return products;
                }

                var headers = ParseCsvLine(headerLine).Select(h => h.Trim().Trim('"').ToLower()).ToArray();

                while (!reader.EndOfStream)
                {
                    var line = reader.ReadLine();
                    
                    if (string.IsNullOrEmpty(line))
                    {
                        continue;
                    }

                    var values = ParseCsvLine(line).Select(v => v.Trim().Trim('"')).ToArray();
                    
                    var product = MapProductFromRow(headers, values, companyId);
                    if (product != null)
                    {
                        products.Add(product);
                    }
                }
            }
            return products;
        }

        private string[] ParseCsvLine(string line)
        {
            int tabCount = line.Count(c => c == '\t');
            int commaCount = line.Count(c => c == ',');
            
            if (tabCount > 0 && tabCount > commaCount)
            {
                return line.Split('\t')
                    .Select(v => v.Trim().Trim('"'))
                    .ToArray();
            }
            
            var values = new List<string>();
            var currentValue = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (c == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (c == ',' && !inQuotes)
                {
                    values.Add(currentValue.ToString());
                    currentValue.Clear();
                }
                else
                {
                    currentValue.Append(c);
                }
            }

            values.Add(currentValue.ToString());
            return values.ToArray();
        }

        private List<Product> ParseExcel(Stream stream, Guid companyId)
        {
            var products = new List<Product>();
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            using (var package = new ExcelPackage(stream))
            {
                var worksheet = package.Workbook.Worksheets[0];
                var rowCount = worksheet.Dimension?.Rows ?? 0;
                var colCount = worksheet.Dimension?.Columns ?? 0;

                if (rowCount < 2) return products;

                var headers = new string[colCount];
                for (int col = 1; col <= colCount; col++)
                {
                    headers[col - 1] = worksheet.Cells[1, col].Text.Trim().ToLower();
                }

                for (int row = 2; row <= rowCount; row++)
                {
                    var values = new string[colCount];
                    for (int col = 1; col <= colCount; col++)
                    {
                        values[col - 1] = worksheet.Cells[row, col].Text.Trim();
                    }

                    var product = MapProductFromRow(headers, values, companyId);
                    if (product != null)
                    {
                        products.Add(product);
                    }
                }
            }

            return products;
        }

        private Product? MapProductFromRow(string[] headers, string[] values, Guid companyId)
        {
            var productName = GetValue(headers, values, "product name", "productname");
            var productCode = GetValue(headers, values, "product code", "productcode");

            if (string.IsNullOrWhiteSpace(productName) || string.IsNullOrWhiteSpace(productCode))
            {
                return null;
            }

            var product = new Product
            {
                CompanyId = companyId,
                ProductName = productName,
                ProductCode = productCode,
                Description = GetValue(headers, values, "description"),
                Category = ParseCategory(GetValue(headers, values, "category", "product category", "productcategory")),
                Price = ParseDecimal(GetValue(headers, values, "price")),
                IsActive = true,
                IsDeleted = false,
                SubModules = new List<ProductSubModule>()
            };

            // Parse SubModules
            var subModuleNames = GetValue(headers, values, "submodule name", "submodulename");
            var subModuleDescriptions = GetValue(headers, values, "submodule description", "submoduledescription");

            if (!string.IsNullOrWhiteSpace(subModuleNames))
            {
                var names = subModuleNames.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(n => n.Trim())
                    .ToList();
                
                var descriptions = string.IsNullOrWhiteSpace(subModuleDescriptions) 
                    ? new List<string>() 
                    : subModuleDescriptions.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(d => d.Trim())
                        .ToList();

                for (int i = 0; i < names.Count; i++)
                {
                    var subModule = new ProductSubModule
                    {
                        CompanyId = companyId,
                        SubModuleName = names[i],
                        Description = i < descriptions.Count ? descriptions[i] : string.Empty,
                        IsActive = true
                    };
                    product.SubModules.Add(subModule);
                }
            }

            return product;
        }

        private string GetValue(string[] headers, string[] values, params string[] possibleNames)
        {
            foreach (var name in possibleNames)
            {
                var index = Array.FindIndex(headers, h => h == name.ToLower());
                if (index >= 0 && index < values.Length)
                {
                    return values[index];
                }
            }
            return string.Empty;
        }
        
        private ProductCategory ParseCategory(string categoryValue)
        {
            if (string.IsNullOrWhiteSpace(categoryValue))
            {
                return ProductCategory.Software; // Default value
            }
            
            if (Enum.TryParse<ProductCategory>(categoryValue, true, out var category))
            {
                return category;
            }
            
            return ProductCategory.Software; // Default value if parsing fails
        }
        
        private decimal? ParseDecimal(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }
            
            if (decimal.TryParse(value, out var result))
            {
                return result;
            }
            
            return null;
        }
    }

    public class SaveScoringCriteriaRequest
    {
        public Guid ProductId { get; set; }
        public List<ScoringCriteriaDto> Criteria { get; set; } = new List<ScoringCriteriaDto>();
    }

    public class ScoringCriteriaDto
    {
        public string CriteriaName { get; set; } = string.Empty;
        public int Score { get; set; }
    }
}
