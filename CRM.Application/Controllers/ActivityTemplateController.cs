using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CRM.DataAccess.Data;
using CRM.Core.Models;
using CRM.Application.Attributes;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "Manager", "TeamLead")]
    public class ActivityTemplateController : Controller
    {
        private readonly AppDbContext _context;

        public ActivityTemplateController(AppDbContext context)
        {
            _context = context;
        }

        // GET: ActivityTemplate/Index?productId={guid}
        public async Task<IActionResult> Index(Guid productId)
        {
            var product = await _context.Products
                .Include(p => p.Company)
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null)
            {
                return NotFound();
            }

            ViewBag.ProductId = productId;
            ViewBag.ProductName = product.ProductName;
            ViewBag.CompanyId = product.CompanyId;
            ViewBag.CompanyName = product.Company?.CompanyName;

            // Load product-specific templates
            var meddicTemplates = await _context.ProductMeddicTemplates
                .Where(m => m.ProductId == productId && !m.IsDeleted)
                .OrderBy(m => m.SortOrder)
                .ToListAsync();
            
            var whyQuestionTemplates = await _context.ProductWhyQuestionTemplates
                .Where(w => w.ProductId == productId && !w.IsDeleted)
                .OrderBy(w => w.SortOrder)
                .ToListAsync();
            
            var bantTemplates = await _context.ProductBantTemplates
                .Where(b => b.ProductId == productId && !b.IsDeleted)
                .OrderBy(b => b.SortOrder)
                .ToListAsync();
            
            var anumTemplates = await _context.ProductAnumTemplates
                .Where(a => a.ProductId == productId && !a.IsDeleted)
                .OrderBy(a => a.SortOrder)
                .ToListAsync();
            
            var spinSellingTemplates = await _context.ProductSpinSellingTemplates
                .Where(s => s.ProductId == productId && !s.IsDeleted)
                .OrderBy(s => s.SortOrder)
                .ToListAsync();

            ViewBag.Meddics = meddicTemplates;
            ViewBag.WhyQuestions = whyQuestionTemplates;
            ViewBag.Bants = bantTemplates;
            ViewBag.Anums = anumTemplates;
            ViewBag.SpinSellings = spinSellingTemplates;

            return View();
        }

        // GET: ActivityTemplate/Create?productId={guid}&templateType={type}
        public async Task<IActionResult> Create(Guid productId, string templateType)
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null)
            {
                return NotFound();
            }

            ViewBag.ProductId = productId;
            ViewBag.TemplateType = templateType;
            ViewBag.CompanyId = product.CompanyId;
            ViewBag.IsEdit = false;

            return PartialView("_CreateOrEdit");
        }

        // POST: ActivityTemplate/SaveTemplate
        [HttpPost]
        public async Task<IActionResult> SaveTemplate([FromBody] SaveTemplateRequest request)
        {
            try
            {
                var product = await _context.Products.FindAsync(request.ProductId);
                if (product == null) return NotFound();

                var companyId = product.CompanyId ?? Guid.Empty;

                // Delete existing product templates for this template type
                switch (request.TemplateType)
                {
                    case "Meddic":
                        var existingMeddics = _context.ProductMeddicTemplates.Where(m => m.ProductId == request.ProductId);
                        _context.ProductMeddicTemplates.RemoveRange(existingMeddics);
                        break;
                    case "WhyQuestion":
                        var existingWhy = _context.ProductWhyQuestionTemplates.Where(w => w.ProductId == request.ProductId);
                        _context.ProductWhyQuestionTemplates.RemoveRange(existingWhy);
                        break;
                    case "Bant":
                        var existingBant = _context.ProductBantTemplates.Where(b => b.ProductId == request.ProductId);
                        _context.ProductBantTemplates.RemoveRange(existingBant);
                        break;
                    case "Anum":
                        var existingAnum = _context.ProductAnumTemplates.Where(a => a.ProductId == request.ProductId);
                        _context.ProductAnumTemplates.RemoveRange(existingAnum);
                        break;
                    case "SpinSelling":
                        var existingSpin = _context.ProductSpinSellingTemplates.Where(s => s.ProductId == request.ProductId);
                        _context.ProductSpinSellingTemplates.RemoveRange(existingSpin);
                        break;
                }

                // Save new product templates (only structure, no answers/tags)
                int sortOrder = 0;
                foreach (var section in request.Sections)
                {
                    foreach (var item in section.Items)
                    {
                        switch (request.TemplateType)
                        {
                            case "Meddic":
                                _context.ProductMeddicTemplates.Add(new ProductMeddicTemplate
                                {
                                    Id = Guid.NewGuid(),
                                    ProductId = request.ProductId,
                                    CompanyId = companyId,
                                    Category = section.CategoryName,
                                    SubCategory = item.SubCategory,
                                    SortOrder = sortOrder++,
                                    IsActive = true,
                                    IsDeleted = false,
                                    DateAdded = DateTime.UtcNow
                                });
                                break;
                            case "WhyQuestion":
                                _context.ProductWhyQuestionTemplates.Add(new ProductWhyQuestionTemplate
                                {
                                    Id = Guid.NewGuid(),
                                    ProductId = request.ProductId,
                                    CompanyId = companyId,
                                    Category = section.CategoryName,
                                    SubCategory = item.SubCategory,
                                    SortOrder = sortOrder++,
                                    IsActive = true,
                                    IsDeleted = false,
                                    DateAdded = DateTime.UtcNow
                                });
                                break;
                            case "Bant":
                                _context.ProductBantTemplates.Add(new ProductBantTemplate
                                {
                                    Id = Guid.NewGuid(),
                                    ProductId = request.ProductId,
                                    CompanyId = companyId,
                                    Category = section.CategoryName,
                                    SubCategory = item.SubCategory,
                                    SortOrder = sortOrder++,
                                    IsActive = true,
                                    IsDeleted = false,
                                    DateAdded = DateTime.UtcNow
                                });
                                break;
                            case "Anum":
                                _context.ProductAnumTemplates.Add(new ProductAnumTemplate
                                {
                                    Id = Guid.NewGuid(),
                                    ProductId = request.ProductId,
                                    CompanyId = companyId,
                                    Category = section.CategoryName,
                                    SubCategory = item.SubCategory,
                                    SortOrder = sortOrder++,
                                    IsActive = true,
                                    IsDeleted = false,
                                    DateAdded = DateTime.UtcNow
                                });
                                break;
                            case "SpinSelling":
                                _context.ProductSpinSellingTemplates.Add(new ProductSpinSellingTemplate
                                {
                                    Id = Guid.NewGuid(),
                                    ProductId = request.ProductId,
                                    CompanyId = companyId,
                                    Category = section.CategoryName,
                                    SubCategory = item.SubCategory,
                                    SortOrder = sortOrder++,
                                    IsActive = true,
                                    IsDeleted = false,
                                    DateAdded = DateTime.UtcNow
                                });
                                break;
                        }
                    }
                }

                await _context.SaveChangesAsync();
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // POST: ActivityTemplate/UpdateCategoryName
        [HttpPost]
        public async Task<IActionResult> UpdateCategoryName(Guid productId, string templateType, string oldCategoryName, string newCategoryName)
        {
            try
            {
                var product = await _context.Products.FindAsync(productId);
                if (product == null) return Json(new { success = false, message = "Product not found" });

                var companyId = product.CompanyId ?? Guid.Empty;

                // Update category name in TEMPLATE tables based on template type
                switch (templateType)
                {
                    case "Meddic":
                        var meddicTemplates = await _context.ProductMeddicTemplates
                            .Where(m => m.ProductId == productId && m.Category == oldCategoryName)
                            .ToListAsync();
                        foreach (var item in meddicTemplates)
                        {
                            item.Category = newCategoryName;
                        }
                        break;
                    case "WhyQuestion":
                        var whyQuestionTemplates = await _context.ProductWhyQuestionTemplates
                            .Where(w => w.ProductId == productId && w.Category == oldCategoryName)
                            .ToListAsync();
                        foreach (var item in whyQuestionTemplates)
                        {
                            item.Category = newCategoryName;
                        }
                        break;
                    case "Bant":
                        var bantTemplates = await _context.ProductBantTemplates
                            .Where(b => b.ProductId == productId && b.Category == oldCategoryName)
                            .ToListAsync();
                        foreach (var item in bantTemplates)
                        {
                            item.Category = newCategoryName;
                        }
                        break;
                    case "Anum":
                        var anumTemplates = await _context.ProductAnumTemplates
                            .Where(a => a.ProductId == productId && a.Category == oldCategoryName)
                            .ToListAsync();
                        foreach (var item in anumTemplates)
                        {
                            item.Category = newCategoryName;
                        }
                        break;
                    case "SpinSelling":
                        var spinSellingTemplates = await _context.ProductSpinSellingTemplates
                            .Where(s => s.ProductId == productId && s.Category == oldCategoryName)
                            .ToListAsync();
                        foreach (var item in spinSellingTemplates)
                        {
                            item.Category = newCategoryName;
                        }
                        break;
                    default:
                        return Json(new { success = false, message = "Invalid template type" });
                }

                await _context.SaveChangesAsync();
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        public class SaveTemplateRequest
        {
            public Guid ProductId { get; set; }
            public string TemplateType { get; set; } = string.Empty;
            public List<SectionData> Sections { get; set; } = new();
        }

        public class SectionData
        {
            public string CategoryName { get; set; } = string.Empty;
            public List<ItemData> Items { get; set; } = new();
        }

        public class ItemData
        {
            public string SubCategory { get; set; } = string.Empty;
            public List<string> Tags { get; set; } = new();
        }
    }
}
