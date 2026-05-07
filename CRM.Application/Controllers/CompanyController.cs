using CRM.Application.DTOs;
using CRM.Application.Attributes;
using CRM.Application.Services.FileManagement.Interfaces;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO")]
    public class CompanyController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _webHostEnvironment;
        private readonly CRM.DataAccess.Repositories.Interfaces.IUserCompanyRepository _userCompanyRepository;
        private readonly ILogger<CompanyController> _logger;
        private readonly IFolderService _folderService;

        public CompanyController(
            AppDbContext context, 
            IWebHostEnvironment webHostEnvironment,
            CRM.DataAccess.Repositories.Interfaces.IUserCompanyRepository userCompanyRepository,
            ILogger<CompanyController> logger,
            IFolderService folderService)
        {
            _context = context;
            _webHostEnvironment = webHostEnvironment;
            _userCompanyRepository = userCompanyRepository;
            _logger = logger;
            _folderService = folderService;
        }

        // GET: Company
        public async Task<IActionResult> Index()
        {
            var companies = await _context.Companies.Include(c => c.BaseCompany).ToListAsync();
            return View(companies);
        }

        // GET: Company/Details/5
        public async Task<IActionResult> Details(Guid? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var company = await _context.Companies
                .Include(c => c.BaseCompany)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (company == null)
            {
                return NotFound();
            }

            return View(company);
        }

        // GET: Company/Create
        public IActionResult Create()
        {
            ViewData["BaseCompanyId"] = new SelectList(_context.Companies, "Id", "CompanyName");
            return View();
        }

        // POST: Company/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Company company, IFormFile? CompanyLogo, IFormFile? CompanyHeaderLogo, IFormFile? CompanySign)
        {
            if (ModelState.IsValid)
            {
                company.Id = Guid.NewGuid();

                if (CompanyLogo != null)
                {
                    company.CompanyLogoPath = await UploadFile(CompanyLogo);
                }
                if (CompanyHeaderLogo != null)
                {
                    company.CompanyHeaderLogoPath = await UploadFile(CompanyHeaderLogo);
                }
                if (CompanySign != null)
                {
                    company.CompanySignPath = await UploadFile(CompanySign);
                }

                _context.Add(company);
                await _context.SaveChangesAsync();

                // Get user ID for both global folder creation and user company assignment
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

                // Create global shared folder for the new company
                try
                {
                    if (!string.IsNullOrEmpty(userIdClaim))
                    {
                        await _folderService.CreateGlobalFolderAsync(company.Id, userIdClaim);
                        _logger.LogInformation("Global folder created for company: {CompanyId}", company.Id);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error creating global folder for company: {CompanyId}", company.Id);
                    // Don't fail company creation if global folder creation fails
                }

                // Automatically add the current user to the newly created company as Admin
                if (!string.IsNullOrEmpty(userIdClaim) && Guid.TryParse(userIdClaim, out var userId))
                {
                    try
                    {
                        // Check if user already has access to this company
                        var existingAccess = await _userCompanyRepository.GetUserCompanyAsync(userId, company.Id);
                        if (existingAccess == null)
                        {
                            var userCompany = new UserCompany
                            {
                                UserId = userId,
                                CompanyId = company.Id,
                                Role = CRM.Core.Enums.UserRole.Admin, // Creator gets Admin role
                                IsDefault = false, // Don't change default company
                                IsActive = true,
                                DateAdded = DateTime.UtcNow
                            };

                            await _userCompanyRepository.CreateAsync(userCompany);
                            _logger.LogInformation("User {UserId} automatically added to new company {CompanyId} as Admin", userId, company.Id);
                            
                            TempData["SuccessMessage"] = $"Company '{company.CompanyName}' created successfully! You now have access to this company.";
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error adding user to newly created company");
                        // Don't fail the company creation if user association fails
                    }
                }

                return RedirectToAction(nameof(Details), new { id = company.Id });
            }
            ViewData["BaseCompanyId"] = new SelectList(_context.Companies, "Id", "CompanyName", company.BaseCompanyId);
            return View(company);
        }

        // GET: Company/Edit/5
        public async Task<IActionResult> Edit(Guid? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var company = await _context.Companies.FindAsync(id);
            if (company == null)
            {
                return NotFound();
            }
            ViewData["BaseCompanyId"] = new SelectList(_context.Companies, "Id", "CompanyName", company.BaseCompanyId);
            return View(company);
        }

        // POST: Company/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Guid id, Company company, IFormFile? CompanyLogo, IFormFile? CompanyHeaderLogo, IFormFile? CompanySign)
        {
            if (id != company.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    var existingCompany = await _context.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);

                    // Ensure DateAdded is UTC
                    if (company.DateAdded.HasValue)
                    {
                        company.DateAdded = DateTime.SpecifyKind(company.DateAdded.Value, DateTimeKind.Utc);
                    }
                    // Set DateUpdated to UtcNow
                    company.DateUpdated = DateTime.UtcNow;

                    if (CompanyLogo != null)
                    {
                        company.CompanyLogoPath = await UploadFile(CompanyLogo);
                    }
                    else
                    {
                         company.CompanyLogoPath = existingCompany?.CompanyLogoPath;
                    }

                    if (CompanyHeaderLogo != null)
                    {
                        company.CompanyHeaderLogoPath = await UploadFile(CompanyHeaderLogo);
                    }
                     else
                    {
                         company.CompanyHeaderLogoPath = existingCompany?.CompanyHeaderLogoPath;
                    }

                    if (CompanySign != null)
                    {
                        company.CompanySignPath = await UploadFile(CompanySign);
                    }
                     else
                    {
                         company.CompanySignPath = existingCompany?.CompanySignPath;
                    }

                    _context.Update(company);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!CompanyExists(company.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Details), new { id = company.Id });
            }
            ViewData["BaseCompanyId"] = new SelectList(_context.Companies, "Id", "CompanyName", company.BaseCompanyId);
            return View(company);
        }

        // GET: Company/Delete/5
        public async Task<IActionResult> Delete(Guid? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var company = await _context.Companies
                .Include(c => c.BaseCompany)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (company == null)
            {
                return NotFound();
            }

            return View(company);
        }

        // POST: Company/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(Guid id)
        {
            var company = await _context.Companies.FindAsync(id);
            if (company != null)
            {
                _context.Companies.Remove(company);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool CompanyExists(Guid id)
        {
            return _context.Companies.Any(e => e.Id == id);
        }

        private async Task<string> UploadFile(IFormFile file)
        {
            string uploadsFolder = Path.Combine(_webHostEnvironment.WebRootPath, "uploads");
            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }
            string uniqueFileName = Guid.NewGuid().ToString() + "_" + file.FileName;
            string filePath = Path.Combine(uploadsFolder, uniqueFileName);
            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(fileStream);
            }
            return "/uploads/" + uniqueFileName;
        }
    }
}
