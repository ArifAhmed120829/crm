using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers.MobileApi
{
    [ApiController]
    [Route("api/mobile/documents")]
    [Produces("application/json")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class MobileDocumentController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public MobileDocumentController(AppDbContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

        private Guid? GetCompanyId() =>
            Guid.TryParse(User.FindFirst("cid")?.Value, out var id) ? id : null;

        /// <summary>Get all documents for current company</summary>
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] Guid? productId = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            try
            {
                var companyId = GetCompanyId();
                if (companyId == null) return Unauthorized(new { success = false, message = "Invalid session" });

                var query = _context.Documents
                    .Include(d => d.Product)
                    .Where(d => d.CompanyId == companyId && !d.IsDeleted)
                    .AsQueryable();

                if (productId.HasValue)
                    query = query.Where(d => d.ProductId == productId);

                var total = await query.CountAsync();
                var data = await query
                    .OrderByDescending(d => d.DateAdded)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(d => new
                    {
                        d.Id,
                        d.Title,
                        d.DocumentCode,
                        d.Link,
                        d.IsActive,
                        d.DateAdded,
                        productId = d.ProductId,
                        productName = d.Product != null ? d.Product.ProductName : null
                    })
                    .ToListAsync();

                return Ok(new { success = true, total, page, pageSize, data });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get document by ID</summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            try
            {
                var companyId = GetCompanyId();
                var document = await _context.Documents
                    .Include(d => d.Product)
                    .FirstOrDefaultAsync(d => d.Id == id && d.CompanyId == companyId && !d.IsDeleted);

                if (document == null)
                    return NotFound(new { success = false, message = "Document not found" });

                return Ok(new
                {
                    success = true,
                    data = new
                    {
                        document.Id,
                        document.Title,
                        document.DocumentCode,
                        document.Link,
                        document.IsActive,
                        document.DateAdded,
                        productId = document.ProductId,
                        productName = document.Product?.ProductName
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Upload a new document (with file)</summary>
        [HttpPost]
        public async Task<IActionResult> Create([FromForm] MobileCreateDocumentRequest dto, IFormFile? file)
        {
            try
            {
                var companyId = GetCompanyId();
                if (companyId == null) return Unauthorized(new { success = false, message = "Invalid session" });

                if (dto.ProductId == null)
                    return BadRequest(new { success = false, message = "ProductId is required" });

                string? filePath = null;
                if (file != null && file.Length > 0)
                {
                    var uploadsFolder = Path.Combine(_environment.WebRootPath, "uploads", "documents");
                    Directory.CreateDirectory(uploadsFolder);
                    var uniqueFileName = $"{Guid.NewGuid()}_{Path.GetFileName(file.FileName)}";
                    var fullPath = Path.Combine(uploadsFolder, uniqueFileName);
                    using var stream = new FileStream(fullPath, FileMode.Create);
                    await file.CopyToAsync(stream);
                    filePath = "/uploads/documents/" + uniqueFileName;
                }

                var document = new CRM.Core.Models.Document
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId.Value,
                    ProductId = dto.ProductId,
                    Title = dto.Title,
                    DocumentCode = dto.DocumentCode,
                    Link = filePath ?? dto.Link,
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                };

                _context.Documents.Add(document);
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Document created", data = new { document.Id, document.Title } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Delete a document</summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                var companyId = GetCompanyId();
                var document = await _context.Documents
                    .FirstOrDefaultAsync(d => d.Id == id && d.CompanyId == companyId && !d.IsDeleted);

                if (document == null)
                    return NotFound(new { success = false, message = "Document not found" });

                document.IsDeleted = true;
                document.DateDeleted = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Document deleted" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }

    public class MobileCreateDocumentRequest
    {
        public string Title { get; set; } = string.Empty;
        public string? DocumentCode { get; set; }
        public Guid? ProductId { get; set; }
        public string? Link { get; set; }
    }
}
