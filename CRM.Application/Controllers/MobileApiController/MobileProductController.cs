using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers.MobileApi
{
    [ApiController]
    [Route("api/mobile/products")]
    [Produces("application/json")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class MobileProductController : ControllerBase
    {
        private readonly AppDbContext _context;

        public MobileProductController(AppDbContext context)
        {
            _context = context;
        }

        private Guid? GetCompanyId() =>
            Guid.TryParse(User.FindFirst("cid")?.Value, out var id) ? id : null;

        /// <summary>Get all products for current company</summary>
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            try
            {
                var companyId = GetCompanyId();
                if (companyId == null) return Unauthorized(new { success = false, message = "Invalid session" });

                var query = _context.Products
                    .Include(p => p.SubModules)
                    .Where(p => p.CompanyId == companyId && !p.IsDeleted && p.IsActive)
                    .AsQueryable();

                if (!string.IsNullOrEmpty(search))
                    query = query.Where(p => p.ProductName.Contains(search) || p.ProductCode.Contains(search));

                var total = await query.CountAsync();
                var data = await query
                    .OrderByDescending(p => p.DateAdded)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(p => new
                    {
                        p.Id,
                        p.ProductName,
                        p.ProductCode,
                        p.Description,
                        p.Category,
                        p.IsActive,
                        p.DateAdded,
                        subModules = p.SubModules != null
                            ? p.SubModules.Where(s => !s.IsDeleted).Select(s => new { s.Id, s.SubModuleName }).ToList()
                            : new List<object>() as dynamic
                    })
                    .ToListAsync();

                return Ok(new { success = true, total, page, pageSize, data });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get product by ID</summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            try
            {
                var companyId = GetCompanyId();
                var product = await _context.Products
                    .Include(p => p.SubModules)
                    .FirstOrDefaultAsync(p => p.Id == id && p.CompanyId == companyId && !p.IsDeleted);

                if (product == null)
                    return NotFound(new { success = false, message = "Product not found" });

                return Ok(new
                {
                    success = true,
                    data = new
                    {
                        product.Id,
                        product.ProductName,
                        product.ProductCode,
                        product.Description,
                        product.Category,
                        product.IsActive,
                        product.DateAdded,
                        subModules = product.SubModules?
                            .Where(s => !s.IsDeleted)
                            .Select(s => new { s.Id, s.SubModuleName, s.Description })
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get scoring criteria for a product</summary>
        [HttpGet("{id}/scoring-criteria")]
        public async Task<IActionResult> GetScoringCriteria(Guid id)
        {
            try
            {
                var product = await _context.Products.FindAsync(id);
                if (product == null)
                    return NotFound(new { success = false, message = "Product not found" });

                var criteria = await _context.ProductScoringCriteria
                    .Where(c => c.ProductId == id && !c.IsDeleted)
                    .OrderBy(c => c.SortOrder)
                    .Select(c => new { c.CriteriaName, c.Score })
                    .ToListAsync();

                return Ok(new { success = true, productName = product.ProductName, data = criteria });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get qualification templates for a product</summary>
        [HttpGet("{id}/templates/{templateType}")]
        public async Task<IActionResult> GetTemplates(Guid id, string templateType)
        {
            try
            {
                var product = await _context.Products.FindAsync(id);
                if (product == null)
                    return NotFound(new { success = false, message = "Product not found" });

                object? templates = templateType switch
                {
                    "Meddic" => await _context.ProductMeddicTemplates
                        .Where(t => t.ProductId == id && !t.IsDeleted).OrderBy(t => t.SortOrder)
                        .Select(t => new { t.Category, t.SubCategory }).ToListAsync(),
                    "Bant" => await _context.ProductBantTemplates
                        .Where(t => t.ProductId == id && !t.IsDeleted).OrderBy(t => t.SortOrder)
                        .Select(t => new { t.Category, t.SubCategory }).ToListAsync(),
                    "Anum" => await _context.ProductAnumTemplates
                        .Where(t => t.ProductId == id && !t.IsDeleted).OrderBy(t => t.SortOrder)
                        .Select(t => new { t.Category, t.SubCategory }).ToListAsync(),
                    "SpinSelling" => await _context.ProductSpinSellingTemplates
                        .Where(t => t.ProductId == id && !t.IsDeleted).OrderBy(t => t.SortOrder)
                        .Select(t => new { t.Category, t.SubCategory }).ToListAsync(),
                    "WhyQuestion" => await _context.ProductWhyQuestionTemplates
                        .Where(t => t.ProductId == id && !t.IsDeleted).OrderBy(t => t.SortOrder)
                        .Select(t => new { t.Category, t.SubCategory }).ToListAsync(),
                    _ => null
                };

                if (templates == null)
                    return BadRequest(new { success = false, message = "Invalid template type. Valid: Meddic, Bant, Anum, SpinSelling, WhyQuestion" });

                return Ok(new { success = true, productName = product.ProductName, data = templates });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }
}
