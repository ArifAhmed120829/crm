using System.Diagnostics;
using System.Security.Claims;
using CRM.Application.DTOs;
using CRM.Application.Models;
using CRM.Application.Services;
using CRM.Application.Attributes;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using CRM.DataAccess.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers
{
    public class LeadController : Controller
    {
        private readonly ILeadRepository _leadRepository;
        private readonly IWebHostEnvironment _environment;
        private readonly AppDbContext _context;
        private readonly ContactCopyService _contactCopyService;
        private readonly IActivityHistoryService _activityHistoryService;
        private readonly IEmailService _emailService;
        private readonly IConfiguration _config;
        private readonly ILogger<LeadController> _logger;
        private readonly ICrmNotificationService _crmNotificationService;

        public LeadController(ILeadRepository leadRepository, IWebHostEnvironment environment, AppDbContext context, ContactCopyService contactCopyService, IActivityHistoryService activityHistoryService, IConfiguration config, IEmailService emailService, ILogger<LeadController> logger, ICrmNotificationService crmNotificationService)
        {
            _leadRepository = leadRepository;
            _environment = environment;
            _context = context;
            _contactCopyService = contactCopyService;
            _activityHistoryService = activityHistoryService;
            _config = config;
            _emailService = emailService;
            _logger = logger;
            _crmNotificationService = crmNotificationService;
        }

        // Helper method to check if user is SDR
        private bool IsSDR()
        {
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            return userRole == "SDR";
        }

        // Helper method to get current user ID
        private Guid? GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (Guid.TryParse(userIdClaim, out Guid userId))
            {
                return userId;
            }
            return null;
        }

        // Helper method to get current user name
        private string? GetCurrentUserName()
        {
            return User.FindFirst(ClaimTypes.Name)?.Value;
        }

        // Returns true if the current user can modify the given lead (is assigned or privileged role)
        private bool CanModifyLead(CRM.Core.Models.Lead lead)
        {
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "";
            bool isPrivilegedRole = userRole == "Admin" || userRole == "CMO" || userRole == "CSO";
            bool isLeadOwner = !string.IsNullOrEmpty(lead.LeadAssigned)
                && !string.IsNullOrEmpty(GetCurrentUserName())
                && lead.LeadAssigned == GetCurrentUserName();
            return isPrivilegedRole || isLeadOwner;
        }

        private async Task<string> GetLeadStageNameAsync(Guid leadId)
        {
            // Step 1: Fetch only required fields (optimized query)
            var leadData = await _context.Leads
                .Where(l => l.Id == leadId)
                .Select(l => new
                {
                    l.CurrentStage,
                    PipelineStage = l.Pipeline != null ? l.Pipeline.Stage : null
                })
                .FirstOrDefaultAsync();

            // Step 2: Validate Lead existence
            if (leadData == null)
            {
                Console.WriteLine($"Lead not found. LeadId: {leadId}");
                return "Unknown";
            }

            // Step 3: Validate Pipeline Stage string
            if (string.IsNullOrWhiteSpace(leadData.PipelineStage))
            {
                Console.WriteLine($"Pipeline stages missing. LeadId: {leadId}");
                return "Unknown";
            }

            // Step 4: Validate CurrentStage
            if (leadData.CurrentStage == null)
            {
                Console.WriteLine($"CurrentStage is null. LeadId: {leadId}");
                return "Invalid Stage";
            }

            // Step 5: Convert string → array
            var stages = leadData.PipelineStage
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .ToArray();

            // Step 6: Validate index
            if (leadData.CurrentStage < 0 || leadData.CurrentStage >= stages.Length)
            {
                Console.WriteLine(
                    $"Invalid stage index. LeadId: {leadId}, Index: {leadData.CurrentStage}, Max: {stages.Length - 1}");
                return "Invalid Stage";
            }

            // Step 7: Return correct stage
            return stages[leadData.CurrentStage];
        }


        // View: GET /Lead
        public async Task<IActionResult> Index()
        {
            // Get current user's CompanyId from claims
            var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
            if (!string.IsNullOrEmpty(companyIdClaim) && Guid.TryParse(companyIdClaim, out Guid companyId))
            {
                var pipelines = await _context.Pipelines
                    .Where(p => !p.IsDeleted && p.CompanyId == companyId)
                    .OrderBy(p => p.Name)
                    .ToListAsync();
                ViewBag.Pipelines = pipelines;

                var products = await _context.Products
                    .Where(p => !p.IsDeleted && p.CompanyId == companyId)
                    .OrderBy(p => p.ProductName)
                    .Select(p => new ProductDto
                    {
                        Id = p.Id,
                        ProductName = p.ProductName,
                        ProductCode = p.ProductCode,
                        Price = p.Price
                    })
                    .ToListAsync();
                ViewBag.Products = products;

                // Distinct product categories for the filter
                var productCategories = await _context.Products
                    .Where(p => !p.IsDeleted && p.CompanyId == companyId)
                    .Select(p => p.Category.ToString())
                    .Distinct()
                    .OrderBy(c => c)
                    .ToListAsync();
                ViewBag.ProductCategories = productCategories;

                var users = await _context.Users
                    .Where(u => u.CompanyId == companyId && u.IsActive && !u.IsDeleted)
                    .OrderBy(u => u.FullName)
                    .Select(u => new UserDto
                    {
                        Id = u.Id,
                        FullName = u.FullName,
                        ContactEmail = u.ContactEmail
                    })
                    .ToListAsync();
                ViewBag.Users = users;
            }
            else
            {
                ViewBag.Pipelines = new List<CRM.Core.Models.Pipeline>();
                ViewBag.Products = new List<ProductDto>();
                ViewBag.ProductCategories = new List<string>();
                ViewBag.Users = new List<UserDto>();
            }

            return View();
        }

        // View: GET /Lead/LandExpand
        public async Task<IActionResult> LandExpand()
        {
            // Get current user's CompanyId from claims
            var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
            if (!string.IsNullOrEmpty(companyIdClaim) && Guid.TryParse(companyIdClaim, out Guid companyId))
            {
                var pipelines = await _context.Pipelines
                    .Where(p => !p.IsDeleted && p.CompanyId == companyId)
                    .OrderBy(p => p.Name)
                    .ToListAsync();
                ViewBag.Pipelines = pipelines;

                var products = await _context.Products
                    .Where(p => !p.IsDeleted && p.CompanyId == companyId)
                    .OrderBy(p => p.ProductName)
                    .Select(p => new ProductDto
                    {
                        Id = p.Id,
                        ProductName = p.ProductName,
                        ProductCode = p.ProductCode,
                        Price = p.Price
                    })
                    .ToListAsync();
                ViewBag.Products = products;

                var users = await _context.Users
                    .Where(u => u.CompanyId == companyId && u.IsActive && !u.IsDeleted)
                    .OrderBy(u => u.FullName)
                    .Select(u => new UserDto
                    {
                        Id = u.Id,
                        FullName = u.FullName,
                        ContactEmail = u.ContactEmail
                    })
                    .ToListAsync();
                ViewBag.Users = users;
            }
            else
            {
                ViewBag.Pipelines = new List<CRM.Core.Models.Pipeline>();
                ViewBag.Products = new List<ProductDto>();
                ViewBag.Users = new List<UserDto>();
            }

            return View();
        }

        // View: GET /Lead/Pipeline/5
        public async Task<IActionResult> Pipeline(Guid id)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(id);

                if (lead == null)
                {
                    return NotFound();
                }

                // Load the Pipeline with StageConditions for dynamic validation
                if (lead.PipelineId.HasValue)
                {
                    lead.Pipeline = await _context.Pipelines
                        .FirstOrDefaultAsync(p => p.Id == lead.PipelineId.Value && !p.IsDeleted);
                }

                ViewBag.CurrentUserId = GetCurrentUserId()?.ToString();
                ViewBag.IsAdmin = User.IsInRole("Admin");
                ViewBag.CompanyId = lead.CompanyId;

                var currentUserIdStr = GetCurrentUserId()?.ToString();
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "";
                bool isLeadOwner = !string.IsNullOrEmpty(lead.LeadAssigned)
                    && !string.IsNullOrEmpty(GetCurrentUserName())
                    && lead.LeadAssigned == GetCurrentUserName();
                bool isPrivilegedRole = userRole == "Admin" || userRole == "CMO" || userRole == "CSO";

                bool isParticipantOnly = false;
                if (!isPrivilegedRole && !isLeadOwner && !string.IsNullOrEmpty(currentUserIdStr) && Guid.TryParse(currentUserIdStr, out var curUserId))
                {
                    isParticipantOnly = await _context.ActivityParticipants
                        .AnyAsync(p => p.UserId == curUserId && !p.IsDeleted && (
                            _context.Tasks.Any(t => t.Id == p.ActivityId && t.LeadId == id && !t.IsDeleted) ||
                            _context.Meetings.Any(m => m.Id == p.ActivityId && m.LeadId == id && !m.IsDeleted) ||
                            _context.Locations.Any(l => l.Id == p.ActivityId && l.LeadId == id && !l.IsDeleted) ||
                            _context.EmailActivities.Any(e => e.Id == p.ActivityId && e.LeadId == id && !e.IsDeleted)));
                }
                ViewBag.IsParticipantOnly = isParticipantOnly;
                ViewBag.IsViewOnly = !isPrivilegedRole && !isLeadOwner;

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid.TryParse(companyIdClaim, out Guid companyId);

                // Activities — sequential (EF Core DbContext is not thread-safe)
                var meetings  = await _context.Meetings.Include(m => m.Tags).Where(m => m.LeadId == id && !m.IsDeleted).OrderByDescending(m => m.MeetingDate).ToListAsync();
                var calls     = await _context.Calls.Include(c => c.Tags).Where(c => c.LeadId == id && !c.IsDeleted).OrderByDescending(c => c.CallDate).ToListAsync();
                var tasks     = await _context.Tasks.Include(t => t.Tags).Where(t => t.LeadId == id && !t.IsDeleted).OrderByDescending(t => t.StartDate ?? t.DateAdded).ToListAsync();
                var locations = await _context.Locations.Include(l => l.Tags).Where(l => l.LeadId == id && !l.IsDeleted).OrderByDescending(l => l.StartDate ?? l.DateAdded).ToListAsync();
                var emails    = await _context.EmailActivities.Where(e => e.LeadId == id && !e.IsDeleted).OrderByDescending(e => e.DateAdded).ToListAsync();

                // Batch: all activity IDs in one go for downstream queries
                var allActivityIds = meetings.Select(m => m.Id)
                    .Concat(calls.Select(c => c.Id))
                    .Concat(tasks.Select(t => t.Id))
                    .Concat(locations.Select(l => l.Id))
                    .Concat(emails.Select(e => e.Id))
                    .ToList();

                var commentCounts = await _context.ActivityComments
                    .Where(c => allActivityIds.Contains(c.ActivityId) && !c.IsDeleted)
                    .GroupBy(c => c.ActivityId)
                    .Select(g => new { ActivityId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.ActivityId, x => x.Count);

                var activityParticipantRows = await _context.ActivityParticipants
                    .Where(p => allActivityIds.Contains(p.ActivityId) && !p.IsDeleted)
                    .Select(p => new { p.ActivityId, p.UserFullName })
                    .ToListAsync();

                // User lookup for "updated by" — single query for all activities
                var allUserIds = new HashSet<string>();
                foreach (var m in meetings)  if (!string.IsNullOrEmpty(m.UpdatedByUserId))  allUserIds.Add(m.UpdatedByUserId);
                foreach (var c in calls)     if (!string.IsNullOrEmpty(c.UpdatedByUserId))  allUserIds.Add(c.UpdatedByUserId);
                foreach (var t in tasks)     if (!string.IsNullOrEmpty(t.UpdatedByUserId))  allUserIds.Add(t.UpdatedByUserId);
                foreach (var l in locations) if (!string.IsNullOrEmpty(l.UpdatedByUserId))  allUserIds.Add(l.UpdatedByUserId);
                foreach (var e in emails)    if (!string.IsNullOrEmpty(e.UpdatedByUserId))  allUserIds.Add(e.UpdatedByUserId);
                var userGuids = allUserIds.Where(s => Guid.TryParse(s, out _)).Select(Guid.Parse).ToList();
                var userLookup = await _context.Users
                    .Where(u => userGuids.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id.ToString(), u => u.FullName ?? "Unknown");

                var leadProduct = await _context.LeadProducts.FirstOrDefaultAsync(lp => lp.LeadId == id);

                if ((string.IsNullOrEmpty(lead.ProductName) || string.IsNullOrEmpty(lead.ProductCode)) && leadProduct != null)
                {
                    lead.ProductName = leadProduct.ProductName;
                    lead.ProductCode = leadProduct.ProductCode;
                }

                ViewBag.Meetings    = meetings;
                ViewBag.Calls       = calls;
                ViewBag.Tasks       = tasks;
                ViewBag.Locations   = locations;
                ViewBag.Emails      = emails;
                ViewBag.CommentCounts = commentCounts;
                ViewBag.UserLookup  = userLookup;
                ViewBag.ActivityParticipants = activityParticipantRows
                    .GroupBy(p => p.ActivityId)
                    .ToDictionary(g => g.Key, g => g.Select(p => p.UserFullName ?? "").Where(n => n != "").ToList());
                
                // Fetch the latest comment with a next action for each activity
                var activityLastActions = await _context.ActivityComments
                    .Where(c => allActivityIds.Contains(c.ActivityId) && !c.IsDeleted && !string.IsNullOrEmpty(c.NextAction))
                    .OrderByDescending(c => c.DateAdded)
                    .ToListAsync();
                
                ViewBag.ActivityLastActions = activityLastActions
                    .GroupBy(c => c.ActivityId)
                    .ToDictionary(g => g.Key, g => g.First());

                ViewBag.ProductId   = leadProduct?.ProductId;

                ViewBag.ContactPersons = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Lead && cp.EntityId == id && !cp.IsDeleted)
                    .ToListAsync();

                ViewBag.ActiveCommunications = await _context.Communications
                    .Where(c => c.CompanyId == lead.CompanyId && c.IsActive && !c.IsDeleted)
                    .Select(c => c.Name).ToListAsync();

                // Navigation: IDs only — avoids loading full lead objects
                var navIds = await _context.Leads.Where(l => !l.IsDeleted).OrderBy(l => l.DateAdded).Select(l => l.Id).ToListAsync();
                var currentIndex = navIds.IndexOf(id);
                ViewBag.PreviousLeadId = currentIndex > 0 ? navIds[currentIndex - 1] : (Guid?)null;
                ViewBag.NextLeadId     = currentIndex < navIds.Count - 1 ? navIds[currentIndex + 1] : (Guid?)null;

                // Qualification data
                ViewBag.LeadMeddics      = await _context.Meddics.Where(m => m.LeadId == id && !m.IsDeleted).ToListAsync();
                ViewBag.LeadWhyQuestions = await _context.WhyQuestions.Where(w => w.LeadId == id && !w.IsDeleted).ToListAsync();
                ViewBag.LeadBants        = await _context.Bants.Where(b => b.LeadId == id && !b.IsDeleted).ToListAsync();
                ViewBag.LeadAnums        = await _context.Anums.Where(a => a.LeadId == id && !a.IsDeleted).ToListAsync();
                ViewBag.LeadSpinSellings = await _context.SpinSellings.Where(s => s.LeadId == id && !s.IsDeleted).ToListAsync();

                // Dropdowns
                if (companyId != Guid.Empty)
                {
                    ViewBag.Pipelines = await _context.Pipelines.Where(p => !p.IsDeleted && p.CompanyId == companyId).OrderBy(p => p.Name).ToListAsync();
                    ViewBag.Products  = await _context.Products.Where(p => !p.IsDeleted && p.CompanyId == companyId).OrderBy(p => p.ProductName).Select(p => new ProductDto { Id = p.Id, ProductName = p.ProductName, ProductCode = p.ProductCode, Price = p.Price }).ToListAsync();
                    ViewBag.Users     = await _context.Users.Where(u => u.CompanyId == companyId && u.IsActive && !u.IsDeleted).OrderBy(u => u.FullName).Select(u => new UserDto { Id = u.Id, FullName = u.FullName }).ToListAsync();
                    ViewBag.Zones     = await _context.Zones.Where(z => !z.IsDeleted && z.CompanyId == companyId).OrderBy(z => z.Name).ToListAsync();
                    ViewBag.Areas     = await _context.Areas.Where(a => !a.IsDeleted).OrderBy(a => a.Name).ToListAsync();
                }
                else
                {
                    ViewBag.Pipelines = new List<CRM.Core.Models.Pipeline>();
                    ViewBag.Products  = new List<ProductDto>();
                    ViewBag.Users     = new List<UserDto>();
                    ViewBag.Zones     = new List<CRM.Core.Models.Zone>();
                    ViewBag.Areas     = new List<CRM.Core.Models.Area>();
                }

                // Default qualification categories
                ViewBag.MeddicCategories      = new List<string> { "Metrics", "Economic Buyer", "Decision Criteria", "Decision Process", "Identify Pain", "Champion" };
                ViewBag.WhyQuestionCategories = new List<string> { "Budget", "When", "Why Pain", "Incentive Champion" };
                ViewBag.BantCategories        = new List<string> { "Budget", "Authority", "Need", "Timeline" };
                ViewBag.AnumCategories        = new List<string> { "Authority", "Need", "Urgency", "Money" };
                ViewBag.SpinSellingCategories = new List<string> { "Situation", "Problem", "Implication", "Need-Payoff" };

                // Product-specific qualification templates
                if (leadProduct?.ProductId != null)
                {
                    var productId = leadProduct.ProductId;
                    var meddicTpl = await _context.ProductMeddicTemplates.Where(t => t.ProductId == productId && !t.IsDeleted).OrderBy(t => t.SortOrder).ToListAsync();
                    var bantTpl   = await _context.ProductBantTemplates.Where(t => t.ProductId == productId && !t.IsDeleted).OrderBy(t => t.SortOrder).ToListAsync();
                    var anumTpl   = await _context.ProductAnumTemplates.Where(t => t.ProductId == productId && !t.IsDeleted).OrderBy(t => t.SortOrder).ToListAsync();
                    var spinTpl   = await _context.ProductSpinSellingTemplates.Where(t => t.ProductId == productId && !t.IsDeleted).OrderBy(t => t.SortOrder).ToListAsync();
                    var whyTpl    = await _context.ProductWhyQuestionTemplates.Where(t => t.ProductId == productId && !t.IsDeleted).OrderBy(t => t.SortOrder).ToListAsync();

                    if (meddicTpl.Any()) ViewBag.MeddicCategories      = meddicTpl.Select(t => t.Category).Distinct().ToList();
                    if (bantTpl.Any())   ViewBag.BantCategories         = bantTpl.Select(t => t.Category).Distinct().ToList();
                    if (anumTpl.Any())   ViewBag.AnumCategories         = anumTpl.Select(t => t.Category).Distinct().ToList();
                    if (spinTpl.Any())   ViewBag.SpinSellingCategories  = spinTpl.Select(t => t.Category).Distinct().ToList();
                    if (whyTpl.Any())    ViewBag.WhyQuestionCategories  = whyTpl.Select(t => t.Category).Distinct().ToList();

                    ViewBag.ProductMeddicTemplates      = meddicTpl;
                    ViewBag.ProductBantTemplates        = bantTpl;
                    ViewBag.ProductAnumTemplates        = anumTpl;
                    ViewBag.ProductSpinSellingTemplates = spinTpl;
                    ViewBag.ProductWhyQuestionTemplates = whyTpl;
                }

                return View(lead);
            }
            catch (Exception ex)
            {
                return StatusCode(500, "Error loading pipeline view: " + ex.Message);
            }
        }

        // View: GET /Lead/Meddic
        public async Task<IActionResult> Meddic(Guid id)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(id);

                if (lead == null)
                {
                    return NotFound();
                }

                return View(lead);
            }
            catch (Exception ex)
            {
                return StatusCode(500, "Error loading Meddic view: " + ex.Message);
            }
        }

        // API: POST /Lead/SaveMeddicAnswer
        [HttpPost]
        public async Task<IActionResult> SaveMeddicAnswer([FromBody] SaveMeddicAnswerDto dto)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(dto.LeadId);
                
                if (lead == null)
                {
                    return NotFound(new { message = "Lead not found" });
                }

                if (!CanModifyLead(lead)) return Forbid();
                var meddic = new Meddic
                {
                    LeadId = dto.LeadId,
                    Category = dto.Category,
                    SubCategory = dto.SubCategory,
                    Question = dto.Question,
                    Answer = dto.Answer,
                    SortOrder = dto.SortOrder,
                    CompanyId = lead.CompanyId, // Required by BaseMix
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    IsActive = true,
                    IsDeleted = false
                };

                _context.Meddics.Add(meddic);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Meddic answer saved successfully", id = meddic.Id });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error saving Meddic answer", error = ex.Message });
            }
        }

        // API: DELETE /Lead/DeleteMeddicAnswer
        [HttpDelete]
        public async Task<IActionResult> DeleteMeddicAnswer(Guid id)
        {
            try
            {
                var meddic = await _context.Meddics.FindAsync(id);
                
                if (meddic == null)
                {
                    return NotFound(new { message = "Meddic entry not found" });
                }

                var lead = await _leadRepository.GetByIdAsync(meddic.LeadId.Value);
                if (lead == null || !CanModifyLead(lead)) return Forbid();
                meddic.IsDeleted = true;
                meddic.DateDeleted = DateTime.UtcNow;
                _context.Meddics.Update(meddic);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Meddic answer deleted successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error deleting Meddic answer", error = ex.Message });
            }
        }

        // API: POST /Lead/UpdateMeddicSubcategory
        [HttpPost]
        public async Task<IActionResult> UpdateMeddicSubcategory([FromBody] UpdateMeddicSubcategoryDto dto)
        {
            try
            {
                var meddic = await _context.Meddics.FindAsync(dto.Id);
                
                if (meddic == null)
                {
                    return NotFound(new { message = "Meddic entry not found" });
                }

                var lead = await _leadRepository.GetByIdAsync(meddic.LeadId.Value);
                if (lead == null || !CanModifyLead(lead)) return Forbid();

                meddic.SubCategory = dto.NewSubCategory;
                meddic.DateUpdated = DateTime.UtcNow;
                _context.Meddics.Update(meddic);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Subcategory updated successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error updating subcategory", error = ex.Message });
            }
        }

        // API: GET /Lead/GetMeddicData
        [HttpGet]
        public async Task<IActionResult> GetMeddicData(Guid leadId)
        {
            try
            {
                var leadMeddics = await _context.Meddics.Where(m => m.LeadId == leadId && !m.IsDeleted).ToListAsync();
                var leadWhyQuestions = await _context.WhyQuestions.Where(w => w.LeadId == leadId && !w.IsDeleted).ToListAsync();
                var leadBants = await _context.Bants.Where(b => b.LeadId == leadId && !b.IsDeleted).ToListAsync();
                var leadAnums = await _context.Anums.Where(a => a.LeadId == leadId && !a.IsDeleted).ToListAsync();
                var leadSpinSellings = await _context.SpinSellings.Where(s => s.LeadId == leadId && !s.IsDeleted).ToListAsync();

                // Helper function to extract number from "Item N" for proper sorting
                int GetItemNumber(string subCategory)
                {
                    if (string.IsNullOrEmpty(subCategory) || !subCategory.StartsWith("Item "))
                        return int.MaxValue; // Non-item subcategories go to the end
                    
                    var parts = subCategory.Split(' ');
                    if (parts.Length >= 2 && int.TryParse(parts[1], out int number))
                        return number;
                    
                    return int.MaxValue;
                }

                var data = new
                {
                    Meddic = leadMeddics
                        .OrderBy(m => m.Category)
                        .ThenBy(m => GetItemNumber(m.SubCategory))
                        .ThenBy(m => m.SubCategory)
                        .Select(m => new { 
                            id = m.Id, 
                            category = m.Category, 
                            subCategory = m.SubCategory, 
                            answer = m.Answer 
                        }),
                    WhyQuestion = leadWhyQuestions
                        .OrderBy(w => w.Category)
                        .ThenBy(w => GetItemNumber(w.SubCategory))
                        .ThenBy(w => w.SubCategory)
                        .Select(w => new { 
                            id = w.Id, 
                            category = w.Category, 
                            subCategory = w.SubCategory, 
                            answer = w.Answer 
                        }),
                    Bant = leadBants
                        .OrderBy(b => b.Category)
                        .ThenBy(b => GetItemNumber(b.SubCategory))
                        .ThenBy(b => b.SubCategory)
                        .Select(b => new { 
                            id = b.Id, 
                            category = b.Category, 
                            subCategory = b.SubCategory, 
                            answer = b.Answer 
                        }),
                    Anum = leadAnums
                        .OrderBy(a => a.Category)
                        .ThenBy(a => GetItemNumber(a.SubCategory))
                        .ThenBy(a => a.SubCategory)
                        .Select(a => new { 
                            id = a.Id, 
                            category = a.Category, 
                            subCategory = a.SubCategory, 
                            answer = a.Answer 
                        }),
                    SpinSelling = leadSpinSellings
                        .OrderBy(s => s.Category)
                        .ThenBy(s => GetItemNumber(s.SubCategory))
                        .ThenBy(s => s.SubCategory)
                        .Select(s => new { 
                            id = s.Id, 
                            category = s.Category, 
                            subCategory = s.SubCategory, 
                            answer = s.Answer 
                        })
                };

                return Json(new { success = true, data });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error fetching Meddic data", error = ex.Message });
            }
        }

        // ==================== BANT ENDPOINTS ====================
        
        // API: POST /Lead/SaveBantAnswer
        [HttpPost]
        public async Task<IActionResult> SaveBantAnswer([FromBody] SaveQualificationAnswerDto dto)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(dto.LeadId);
                if (lead == null) return NotFound(new { message = "Lead not found" });
                if (!CanModifyLead(lead)) return Forbid();

                var bant = new Bant
                {
                    LeadId = dto.LeadId,
                    Category = dto.Category,
                    SubCategory = dto.SubCategory,
                    Question = dto.Question,
                    Answer = dto.Answer,
                    SortOrder = dto.SortOrder,
                    CompanyId = lead.CompanyId,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    IsActive = true,
                    IsDeleted = false
                };

                _context.Bants.Add(bant);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Bant answer saved successfully", id = bant.Id });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error saving Bant answer", error = ex.Message });
            }
        }

        // API: DELETE /Lead/DeleteBantAnswer
        [HttpDelete]
        public async Task<IActionResult> DeleteBantAnswer(Guid id)
        {
            try
            {
                var bant = await _context.Bants.FindAsync(id);
                if (bant == null) return NotFound(new { message = "Bant entry not found" });

                bant.IsDeleted = true;
                bant.DateDeleted = DateTime.UtcNow;
                _context.Bants.Update(bant);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Bant answer deleted successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error deleting Bant answer", error = ex.Message });
            }
        }

        // API: POST /Lead/UpdateBantSubcategory
        [HttpPost]
        public async Task<IActionResult> UpdateBantSubcategory([FromBody] UpdateQualificationSubcategoryDto dto)
        {
            try
            {
                var bant = await _context.Bants.FindAsync(dto.Id);
                if (bant == null) return NotFound(new { message = "Bant entry not found" });

                bant.SubCategory = dto.NewSubCategory;
                bant.DateUpdated = DateTime.UtcNow;
                _context.Bants.Update(bant);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Subcategory updated successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error updating subcategory", error = ex.Message });
            }
        }

        // ==================== ANUM ENDPOINTS ====================
        
        // API: POST /Lead/SaveAnumAnswer
        [HttpPost]
        public async Task<IActionResult> SaveAnumAnswer([FromBody] SaveQualificationAnswerDto dto)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(dto.LeadId);
                if (lead == null) return NotFound(new { message = "Lead not found" });
                if (!CanModifyLead(lead)) return Forbid();

                var anum = new Anum
                {
                    LeadId = dto.LeadId,
                    Category = dto.Category,
                    SubCategory = dto.SubCategory,
                    Question = dto.Question,
                    Answer = dto.Answer,
                    SortOrder = dto.SortOrder,
                    CompanyId = lead.CompanyId,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    IsActive = true,
                    IsDeleted = false
                };

                _context.Anums.Add(anum);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Anum answer saved successfully", id = anum.Id });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error saving Anum answer", error = ex.Message });
            }
        }

        // API: DELETE /Lead/DeleteAnumAnswer
        [HttpDelete]
        public async Task<IActionResult> DeleteAnumAnswer(Guid id)
        {
            try
            {
                var anum = await _context.Anums.FindAsync(id);
                if (anum == null) return NotFound(new { message = "Anum entry not found" });

                anum.IsDeleted = true;
                anum.DateDeleted = DateTime.UtcNow;
                _context.Anums.Update(anum);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Anum answer deleted successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error deleting Anum answer", error = ex.Message });
            }
        }

        // API: POST /Lead/UpdateAnumSubcategory
        [HttpPost]
        public async Task<IActionResult> UpdateAnumSubcategory([FromBody] UpdateQualificationSubcategoryDto dto)
        {
            try
            {
                var anum = await _context.Anums.FindAsync(dto.Id);
                if (anum == null) return NotFound(new { message = "Anum entry not found" });

                anum.SubCategory = dto.NewSubCategory;
                anum.DateUpdated = DateTime.UtcNow;
                _context.Anums.Update(anum);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Subcategory updated successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error updating subcategory", error = ex.Message });
            }
        }

        // ==================== WHY QUESTION ENDPOINTS ====================
        
        // API: POST /Lead/SaveWhyQuestionAnswer
        [HttpPost]
        public async Task<IActionResult> SaveWhyQuestionAnswer([FromBody] SaveQualificationAnswerDto dto)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(dto.LeadId);
                if (lead == null) return NotFound(new { message = "Lead not found" });

                var whyQuestion = new WhyQuestions
                {
                    LeadId = dto.LeadId,
                    Category = dto.Category,
                    SubCategory = dto.SubCategory,
                    Question = dto.Question,
                    Answer = dto.Answer,
                    SortOrder = dto.SortOrder,
                    CompanyId = lead.CompanyId,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    IsActive = true,
                    IsDeleted = false
                };

                _context.WhyQuestions.Add(whyQuestion);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Why Question answer saved successfully", id = whyQuestion.Id });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error saving Why Question answer", error = ex.Message });
            }
        }

        // API: DELETE /Lead/DeleteWhyQuestionAnswer
        [HttpDelete]
        public async Task<IActionResult> DeleteWhyQuestionAnswer(Guid id)
        {
            try
            {
                var whyQuestion = await _context.WhyQuestions.FindAsync(id);
                if (whyQuestion == null) return NotFound(new { message = "Why Question entry not found" });

                whyQuestion.IsDeleted = true;
                whyQuestion.DateDeleted = DateTime.UtcNow;
                _context.WhyQuestions.Update(whyQuestion);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Why Question answer deleted successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error deleting Why Question answer", error = ex.Message });
            }
        }

        // API: POST /Lead/UpdateWhyQuestionSubcategory
        [HttpPost]
        public async Task<IActionResult> UpdateWhyQuestionSubcategory([FromBody] UpdateQualificationSubcategoryDto dto)
        {
            try
            {
                var whyQuestion = await _context.WhyQuestions.FindAsync(dto.Id);
                if (whyQuestion == null) return NotFound(new { message = "Why Question entry not found" });

                whyQuestion.SubCategory = dto.NewSubCategory;
                whyQuestion.DateUpdated = DateTime.UtcNow;
                _context.WhyQuestions.Update(whyQuestion);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Subcategory updated successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error updating subcategory", error = ex.Message });
            }
        }

        // ==================== SPIN SELLING ENDPOINTS ====================
        
        // API: POST /Lead/SaveSpinSellingAnswer
        [HttpPost]
        public async Task<IActionResult> SaveSpinSellingAnswer([FromBody] SaveQualificationAnswerDto dto)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(dto.LeadId);
                if (lead == null) return NotFound(new { message = "Lead not found" });

                var spinSelling = new SpinSelling
                {
                    LeadId = dto.LeadId,
                    Category = dto.Category,
                    SubCategory = dto.SubCategory,
                    Question = dto.Question,
                    Answer = dto.Answer,
                    SortOrder = dto.SortOrder,
                    CompanyId = lead.CompanyId,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    IsActive = true,
                    IsDeleted = false
                };

                _context.SpinSellings.Add(spinSelling);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "SPIN Selling answer saved successfully", id = spinSelling.Id });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error saving SPIN Selling answer", error = ex.Message });
            }
        }

        // API: DELETE /Lead/DeleteSpinSellingAnswer
        [HttpDelete]
        public async Task<IActionResult> DeleteSpinSellingAnswer(Guid id)
        {
            try
            {
                var spinSelling = await _context.SpinSellings.FindAsync(id);
                if (spinSelling == null) return NotFound(new { message = "SPIN Selling entry not found" });

                spinSelling.IsDeleted = true;
                spinSelling.DateDeleted = DateTime.UtcNow;
                _context.SpinSellings.Update(spinSelling);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "SPIN Selling answer deleted successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error deleting SPIN Selling answer", error = ex.Message });
            }
        }

        // API: POST /Lead/UpdateSpinSellingSubcategory
        [HttpPost]
        public async Task<IActionResult> UpdateSpinSellingSubcategory([FromBody] UpdateQualificationSubcategoryDto dto)
        {
            try
            {
                var spinSelling = await _context.SpinSellings.FindAsync(dto.Id);
                if (spinSelling == null) return NotFound(new { message = "SPIN Selling entry not found" });

                spinSelling.SubCategory = dto.NewSubCategory;
                spinSelling.DateUpdated = DateTime.UtcNow;
                _context.SpinSellings.Update(spinSelling);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Subcategory updated successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error updating subcategory", error = ex.Message });
            }
        }

        // API: POST /Lead/SaveLeadScoring
        [HttpPost]
        public async Task<IActionResult> SaveLeadScoring([FromBody] SaveLeadScoringDto dto)
        {
            try
            {
                var lead = await _context.Leads.FindAsync(dto.LeadId);
                if (lead == null)
                {
                    return Json(new { success = false, message = "Lead not found" });
                }

                lead.ScoringTotal = dto.ScoringTotal;
                lead.ScoringCriteriaIds = dto.ScoringCriteriaIds;

                // Automatically update LeadType based on scoring total
                if (dto.ScoringTotal >= 60)
                {
                    lead.LeadType = CRM.Core.Enums.LeadType.Hot;
                }
                else if (dto.ScoringTotal >= 40)
                {
                    lead.LeadType = CRM.Core.Enums.LeadType.Warm;
                }
                else
                {
                    lead.LeadType = CRM.Core.Enums.LeadType.Cold;
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Lead scoring saved successfully", leadType = lead.LeadType.ToString() });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error saving lead scoring", error = ex.Message });
            }
        }

        // Helper: GET /Lead/SeedDefaultCompany (for development only)
        [HttpGet]
        public async Task<IActionResult> SeedDefaultCompany()
        {
            try
            {
                // Check if company already exists
                var existingCompany = await _context.Companies.FirstOrDefaultAsync();
                if (existingCompany != null)
                {
                    return Json(new { success = true, message = "Company already exists", company = existingCompany.CompanyName });
                }

                // Create default company
                var defaultCompany = new Company
                {
                    Id = Guid.NewGuid(),
                    CompanyName = "Default Company",
                    CompanyShortName = "DEFAULT",
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow
                };

                _context.Companies.Add(defaultCompany);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Default company created successfully", companyId = defaultCompany.Id });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error creating default company", error = ex.Message });
            }
        }

        // API: GET /Lead/GetLeads
        [HttpGet]
        public async Task<IActionResult> GetLeads()
        {
            try
            {
                // Get current user's CompanyId from claims
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                // Build base query with necessary includes
                var query = _context.Leads
                    .Include(l => l.LeadProducts)
                        .ThenInclude(lp => lp.Product)
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId))
                    .AsQueryable();
                
                // SDR users can see leads assigned to them OR leads they created
                if (IsSDR())
                {
                    var currentUserName = GetCurrentUserName();
                    var currentUserId = GetCurrentUserId()?.ToString();
                    if (!string.IsNullOrEmpty(currentUserName) || !string.IsNullOrEmpty(currentUserId))
                    {
                        query = query.Where(l =>
                            l.LeadAssigned == currentUserName ||
                            l.CreatedByUserId == currentUserId);
                    }
                    else
                    {
                        return Json(new List<LeadDto>());
                    }
                }
                
                // Execute query and get lead IDs
                var activeLeads = await query
                    .OrderByDescending(l => l.DateAdded)
                    .ToListAsync();
                
                var leadIds = activeLeads.Select(l => l.Id).ToList();
                
                // Load all related data sequentially (EF Core doesn't support concurrent queries on same context)
                var allContacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Lead && leadIds.Contains(cp.EntityId) && !cp.IsDeleted)
                    .ToListAsync();
                
                var allProposalDocs = await _context.ProposalDocuments
                    .Where(pd => leadIds.Contains(pd.LeadId) && !pd.IsDeleted)
                    .ToListAsync();
                
                var allDeals = (await _context.Deals
                    .Where(d => d.LeadId.HasValue && leadIds.Contains(d.LeadId.Value) && !d.IsDeleted)
                    .Select(d => new { d.LeadId, d.DealNumber })
                    .ToListAsync())
                    .GroupBy(d => d.LeadId!.Value)
                    .ToDictionary(g => g.Key, g => g.First().DealNumber);
                
                var allAccounts = (await _context.Accounts
                    .Where(a => a.LeadId.HasValue && leadIds.Contains(a.LeadId.Value) && !a.IsDeleted)
                    .Select(a => new { a.LeadId, a.AccountNumber })
                    .ToListAsync())
                    .GroupBy(a => a.LeadId!.Value)
                    .ToDictionary(g => g.Key, g => g.First().AccountNumber);

                // Count ALL activities per lead (Tasks + Meetings + Calls + Locations + Emails)
                var taskCounts_raw    = await _context.Tasks.Where(t => leadIds.Contains(t.LeadId) && !t.IsDeleted).GroupBy(t => t.LeadId).Select(g => new { LeadId = g.Key, Count = g.Count() }).ToListAsync();
                var meetingCounts_raw = await _context.Meetings.Where(m => leadIds.Contains(m.LeadId) && !m.IsDeleted).GroupBy(m => m.LeadId).Select(g => new { LeadId = g.Key, Count = g.Count() }).ToListAsync();
                var callCounts_raw    = await _context.Calls.Where(c => leadIds.Contains(c.LeadId) && !c.IsDeleted).GroupBy(c => c.LeadId).Select(g => new { LeadId = g.Key, Count = g.Count() }).ToListAsync();
                var locCounts_raw     = await _context.Locations.Where(l => leadIds.Contains(l.LeadId) && !l.IsDeleted).GroupBy(l => l.LeadId).Select(g => new { LeadId = g.Key, Count = g.Count() }).ToListAsync();
                var emailCounts_raw   = await _context.EmailActivities.Where(e => leadIds.Contains(e.LeadId) && !e.IsDeleted).GroupBy(e => e.LeadId).Select(g => new { LeadId = g.Key, Count = g.Count() }).ToListAsync();

                var activityCountMap = new Dictionary<Guid, int>();
                foreach (var src in new[] { taskCounts_raw, meetingCounts_raw, callCounts_raw, locCounts_raw, emailCounts_raw })
                    foreach (var x in src)
                        activityCountMap[x.LeadId] = activityCountMap.TryGetValue(x.LeadId, out var existing) ? existing + x.Count : x.Count;

                // Build NextAction per lead: the soonest pending activity by due date
                // Collect all pending activities with their due date and type, then pick the earliest per lead
                var pendingMeetings  = await _context.Meetings
                    .Where(m => leadIds.Contains(m.LeadId) && !m.IsDeleted && m.IsActive)
                    .Select(m => new { m.LeadId, Date = (DateTime?)m.MeetingDate, Type = "Meeting" })
                    .ToListAsync();

                var pendingTasks = await _context.Tasks
                    .Where(t => leadIds.Contains(t.LeadId) && !t.IsDeleted && t.IsActive)
                    .Select(t => new { t.LeadId, Date = t.EndDate, Type = "Task" })
                    .ToListAsync();

                var pendingCalls = await _context.Calls
                    .Where(c => leadIds.Contains(c.LeadId) && !c.IsDeleted && c.IsActive)
                    .Select(c => new { c.LeadId, Date = (DateTime?)c.CallDate, Type = "Call" })
                    .ToListAsync();

                var pendingLocations = await _context.Locations
                    .Where(l => leadIds.Contains(l.LeadId) && !l.IsDeleted && l.IsActive)
                    .Select(l => new { l.LeadId, Date = l.StartDate, Type = "Site Visit" })
                    .ToListAsync();

                var pendingEmails = await _context.EmailActivities
                    .Where(e => leadIds.Contains(e.LeadId) && !e.IsDeleted && e.IsActive)
                    .Select(e => new { e.LeadId, Date = e.DateAdded, Type = "Email" })
                    .ToListAsync();

                // Merge all, sort by date ascending, pick the soonest per lead
                var allPending = pendingMeetings
                    .Concat(pendingTasks)
                    .Concat(pendingCalls)
                    .Concat(pendingLocations)
                    .Concat(pendingEmails)
                    .Where(a => a.Date.HasValue)
                    .OrderBy(a => a.Date)
                    .GroupBy(a => a.LeadId)
                    .ToDictionary(g => g.Key, g => g.First().Type);

                var leadNextActionMap = allPending;
                
                var leadDtos = activeLeads.Select(l => {
                    var contacts = allContacts.Where(cp => cp.EntityId == l.Id).ToList();
                    var contactsJson = contacts.Any() 
                        ? System.Text.Json.JsonSerializer.Serialize(contacts.Select(c => new { 
                            name = c.Name, 
                            designation = c.Designation,
                            email = c.Email,
                            phone = c.Phone
                        }))
                        : "";
                    
                    // Create semicolon-separated contact fields for export
                    var contactNames = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Name ?? "")) : "";
                    var contactDesignations = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Designation ?? "")) : "";
                    var contactEmails = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Email ?? "")) : "";
                    var contactPhones = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Phone ?? "")) : "";
                    
                    // Get proposal documents for this lead
                    var proposalDocs = allProposalDocs.Where(pd => pd.LeadId == l.Id).ToList();
                    var proposalDocIds = proposalDocs.Any() ? string.Join("; ", proposalDocs.Select(pd => pd.DocumentId ?? "")) : "";
                    var proposalDocsJson = proposalDocs.Any() 
                        ? System.Text.Json.JsonSerializer.Serialize(proposalDocs.Select(pd => new { 
                            id = pd.Id, 
                            documentId = pd.DocumentId,
                            fileName = pd.OriginalFileName,
                            documentPath = pd.DocumentPath
                        }))
                        : "";
                    
                    var products = l.LeadProducts?.ToList() ?? new List<LeadProduct>();
                    
                    // Get current stage name from pipeline
                    string currentStageName = "";
                    if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                    {
                        var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                        {
                            currentStageName = stages[l.CurrentStage].Trim();
                            
                            // If it's the last stage (Closed) and has closed status, append it
                            if (l.CurrentStage == stages.Length - 1 && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus))
                            {
                                currentStageName = $"{currentStageName} ({l.ClosedStatus})";
                            }
                        }
                    }
                    
                    // Determine NO. field priority: LE- > A- > D- > L-
                    string displayNumber = l.LeadNumber ?? "N/A";
                    
                    // If deal exists, show D- number
                    if (allDeals.ContainsKey(l.Id) && !string.IsNullOrEmpty(allDeals[l.Id]))
                    {
                        displayNumber = allDeals[l.Id];
                    }
                    
                    // If account exists, show A- number (higher priority than deal)
                    if (allAccounts.ContainsKey(l.Id) && !string.IsNullOrEmpty(allAccounts[l.Id]))
                    {
                        displayNumber = allAccounts[l.Id];
                    }
                    
                    // If ClosedWon, show LE- number (highest priority)
                    if (l.LeadStatus == CRM.Core.Enums.LeadStatus.ClosedWon && !string.IsNullOrEmpty(l.LandExpandNumber))
                    {
                        displayNumber = l.LandExpandNumber;
                    }
                    
                    return new LeadDto
                    {
                        Id = l.Id,
                        No = displayNumber,
                        Company = l.CompanyName,
                        OwnerName = l.OwnerName,
                        Date = l.StartDate.HasValue ? l.StartDate.Value.ToString("dd-MMM-yyyy") : "",
                        ProductCode = products.Any() ? products.First().ProductCode : "",
                        Document = l.Document,
                        DocumentOriginalName = l.DocumentOriginalName,
                        LeadSource = l.LeadSource,
                        ProductName = products.Any() ? products.First().ProductName : "",
                        CampaignName = l.CampaignName,
                        Demonstration = l.Demonstration,
                        StartDate = l.StartDate,
                        EndDate = l.EndDate,
                        LeadType = l.LeadType.HasValue ? l.LeadType.ToString() : "",
                        LeadStatus = !string.IsNullOrEmpty(currentStageName) ? currentStageName : "No Stage",
                        TemplateName = l.Pipeline?.Name ?? "",
                        PlatformName = "",
                        Employee = l.Employee,
                        ContactPerson = contacts.Any() ? contacts.First().Name : "",
                        ContactPersonsData = contactsJson,
                        ContactName = contactNames,
                        ContactDesignation = contactDesignations,
                        ContactEmail = contactEmails,
                        ContactPhone = contactPhones,
                        Location = l.Zone,
                        Area = l.Area,
                        ProposalDocuments = proposalDocIds,
                        ProposalDocumentsData = proposalDocsJson,
                        TopPriority = l.TopPriority,
                        ProposalSubmitted = l.ProposalSubmitted,
                        LeadAssigned = l.LeadAssigned,
                        CreatedByUserId = l.CreatedByUserId,
                        FollowUp = l.FollowUp == true ? "Yes" : "No",
                        Query = l.Query,
                        SchemeAttendee = l.SchemeAttendee,
                        Amount = l.Amount,
                        HasAccount = allAccounts.ContainsKey(l.Id),
                        Action = "",
                        TotalTasks = activityCountMap.TryGetValue(l.Id, out var tc) ? tc : 0,
                        DaysInStage = l.CurrentStageEnteredAt.HasValue
                            ? (int)(DateTime.UtcNow - l.CurrentStageEnteredAt.Value).TotalDays
                            : 0,
                        NextAction = leadNextActionMap.TryGetValue(l.Id, out var na) ? na : null,
                        ProductCategory = products.Any() && products.First().Product != null
                            ? products.First().Product!.Category.ToString()
                            : ""
                    };
                }).ToList();

                return Json(leadDtos);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving leads", error = ex.Message });
            }
        }

        // API: GET /Lead/GetWonLeads
        [HttpGet]
        public async Task<IActionResult> GetWonLeads()
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var leads = await _context.Leads
                    .Include(l => l.LeadProducts)
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.LeadStatus == CRM.Core.Enums.LeadStatus.ClosedWon
                        && (companyId == null || l.CompanyId == companyId))
                    .ToListAsync();

                var wonLeads = leads;
                
                // Load all contacts for these leads in one query
                var leadIds = wonLeads.Select(l => l.Id).ToList();
                var allContacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Lead && leadIds.Contains(cp.EntityId) && !cp.IsDeleted)
                    .ToListAsync();
                
                // Load all proposal documents for these leads
                var allProposalDocs = await _context.ProposalDocuments
                    .Where(pd => leadIds.Contains(pd.LeadId) && !pd.IsDeleted)
                    .ToListAsync();
                
                var leadDtos = wonLeads.Select(l => {
                    var contacts = allContacts.Where(cp => cp.EntityId == l.Id).ToList();
                    var contactsJson = contacts.Any() 
                        ? System.Text.Json.JsonSerializer.Serialize(contacts.Select(c => new { 
                            name = c.Name, 
                            designation = c.Designation,
                            email = c.Email,
                            phone = c.Phone
                        }))
                        : "";
                    
                    // Create semicolon-separated contact fields for export
                    var contactNames = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Name ?? "")) : "";
                    var contactDesignations = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Designation ?? "")) : "";
                    var contactEmails = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Email ?? "")) : "";
                    var contactPhones = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Phone ?? "")) : "";
                    
                    // Get proposal documents for this lead
                    var proposalDocs = allProposalDocs.Where(pd => pd.LeadId == l.Id).ToList();
                    var proposalDocIds = proposalDocs.Any() ? string.Join("; ", proposalDocs.Select(pd => pd.DocumentId ?? "")) : "";
                    var proposalDocsJson = proposalDocs.Any() 
                        ? System.Text.Json.JsonSerializer.Serialize(proposalDocs.Select(pd => new { 
                            id = pd.Id, 
                            documentId = pd.DocumentId,
                            fileName = pd.OriginalFileName,
                            documentPath = pd.DocumentPath
                        }))
                        : "";
                    
                    var products = l.LeadProducts?.ToList() ?? new List<LeadProduct>();
                    
                    // Get current stage name from pipeline
                    string currentStageName = "";
                    if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                    {
                        var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                        {
                            currentStageName = stages[l.CurrentStage].Trim();
                            
                            // If it's the last stage (Closed) and has closed status, append it
                            if (l.CurrentStage == stages.Length - 1 && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus))
                            {
                                currentStageName = $"{currentStageName} ({l.ClosedStatus})";
                            }
                        }
                    }
                    
                    return new LeadDto
                    {
                        Id = l.Id,
                        No = l.LeadNumber ?? "N/A",
                        Company = l.CompanyName,
                        OwnerName = l.OwnerName,
                        Date = l.StartDate.HasValue ? l.StartDate.Value.ToString("dd-MMM-yyyy") : "",
                        ProductCode = products.Any() ? products.First().ProductCode : "",
                        Document = l.Document,
                        DocumentOriginalName = l.DocumentOriginalName,
                        LeadSource = l.LeadSource,
                        ProductName = products.Any() ? products.First().ProductName : "",
                        CampaignName = l.CampaignName,
                        Demonstration = l.Demonstration,
                        StartDate = l.StartDate,
                        EndDate = l.EndDate,
                        LeadType = l.LeadType.HasValue ? l.LeadType.ToString() : "",
                        LeadStatus = !string.IsNullOrEmpty(currentStageName) ? currentStageName : "No Stage",
                        TemplateName = l.Pipeline?.Name ?? "",
                        PlatformName = "",
                        Employee = l.Employee,
                        ContactPerson = contacts.Any() ? contacts.First().Name : "",
                        ContactPersonsData = contactsJson,
                        ContactName = contactNames,
                        ContactDesignation = contactDesignations,
                        ContactEmail = contactEmails,
                        ContactPhone = contactPhones,
                        Location = l.Zone,
                        Area = l.Area,
                        ProposalDocuments = proposalDocIds,
                        ProposalDocumentsData = proposalDocsJson,
                        TopPriority = l.TopPriority,
                        ProposalSubmitted = l.ProposalSubmitted,
                        LeadAssigned = l.LeadAssigned,
                        FollowUp = l.FollowUp == true ? "Yes" : "No",
                        Query = l.Query,
                        SchemeAttendee = l.SchemeAttendee,
                        Action = ""
                    };
                }).ToList();

                return Json(leadDtos);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving won leads", error = ex.Message });
            }
        }

        // API: GET /Lead/GetLead/5
        [HttpGet]
        public async Task<IActionResult> GetLead(Guid id)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(id);

                if (lead == null)
                {
                    return NotFound(new { message = "Lead not found" });
                }

                // Load contacts separately
                var contacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Lead && cp.EntityId == id && !cp.IsDeleted)
                    .ToListAsync();

                // Load proposal documents
                var proposalDocs = await _context.ProposalDocuments
                    .Where(pd => pd.LeadId == id && !pd.IsDeleted)
                    .ToListAsync();

                // Map to DTO to avoid circular reference
                var leadDto = new
                {
                    id = lead.Id,
                    companyName = lead.CompanyName,
                    employee = lead.Employee,
                    ownerName = lead.OwnerName,
                    designation = lead.Designation,
                    productName = lead.ProductName,
                    productCode = lead.ProductCode,
                    leadSource = lead.LeadSource,
                    campaignName = lead.CampaignName,
                    demonstration = lead.Demonstration,
                    contactPersons = contacts.Select(cp => new { 
                        name = cp.Name, 
                        designation = cp.Designation,
                        email = cp.Email,
                        phone = cp.Phone
                    }).ToList(),
                    leadProducts = lead.LeadProducts?.Select(lp => new {
                        productId = lp.ProductId,
                        productName = lp.ProductName,
                        productCode = lp.ProductCode
                    }).ToList(),
                    zone = lead.Zone,
                    zoneId = lead.ZoneId,
                    area = lead.Area,
                    areaId = lead.AreaId,
                    topPriority = lead.TopPriority,
                    proposalSubmitted = lead.ProposalSubmitted,
                    leadAssigned = lead.LeadAssigned,
                    leadType = (int?)lead.LeadType,
                    leadStatus = (int?)lead.LeadStatus,
                    followUp = lead.FollowUp,
                    query = lead.Query,
                    schemeAttendee = lead.SchemeAttendee,
                    startDate = lead.StartDate,
                    endDate = lead.EndDate,
                    document = lead.Document,
                    documentOriginalName = lead.DocumentOriginalName,
                    productLogo = lead.ProductLogo,
                    pipelineId = lead.PipelineId,
                    proposalDocuments = proposalDocs.Select(pd => new {
                        id = pd.Id,
                        documentId = pd.DocumentId,
                        documentPath = pd.DocumentPath,
                        originalFileName = pd.OriginalFileName,
                        uploadedDate = pd.UploadedDate
                    }).ToList()
                };

                return Json(leadDto);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving lead", error = ex.Message });
            }
        }

        // API: POST /Lead/Create
        [HttpPost]
        [IgnoreAntiforgeryToken]
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> Create([FromForm] CreateLeadDto dto)
        {
            // Check model state for validation errors
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                Console.WriteLine($"Model validation failed: {string.Join(", ", errors)}");
                return BadRequest(new { success = false, message = "Validation failed", errors = errors });
            }

            try
            {
                // Get current user's company from claims
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                {
                    return BadRequest(new { success = false, message = "User company not found." });
                }

                var company = await _context.Companies.FirstOrDefaultAsync(c => c.Id == companyId);
                if (company == null)
                {
                    return BadRequest(new { success = false, message = "Company not found." });
                }

                // Generate sequential lead number
                var lastLead = await _context.Leads
                    .Where(l => !l.IsDeleted && l.LeadNumber != null)
                    .OrderByDescending(l => l.DateAdded)
                    .FirstOrDefaultAsync();
                
                int nextNumber = 1;
                if (lastLead != null && !string.IsNullOrEmpty(lastLead.LeadNumber))
                {
                    // Extract number from "L-00001" format
                    var numberPart = lastLead.LeadNumber.Replace("L-", "");
                    if (int.TryParse(numberPart, out int lastNumber))
                    {
                        nextNumber = lastNumber + 1;
                    }
                }
                
                string leadNumber = $"L-{nextNumber:D5}"; // Format as L-00001

                // Validate that the ClientCompany exists — no auto-creation
                if (!string.IsNullOrEmpty(dto.CompanyName))
                {
                    var existingClientCompany = await _context.ClientCompanies
                        .FirstOrDefaultAsync(cc => cc.CompName == dto.CompanyName && cc.CompanyId == companyId && !cc.IsDeleted);

                    if (existingClientCompany == null)
                    {
                        return BadRequest(new { success = false, message = $"Company \"{dto.CompanyName}\" does not exist. Please select a company from the list." });
                    }
                }

                var lead = new Lead
                {
                    // BaseMix required properties - use actual company from database
                    CompanyId = company.Id,
                    CreatedByUserId = GetCurrentUserId()?.ToString(),
                    
                    // Lead number
                    LeadNumber = leadNumber,
                    
                    // Lead properties
                    CompanyName = dto.CompanyName,
                    Employee = dto.Employee,
                    OwnerName = dto.OwnerName,
                    Designation = dto.Designation,
                    ProductName = dto.ProductName,
                    ProductCode = dto.ProductCode,
                    LeadSource = dto.LeadSource,
                    Demonstration = dto.Demonstration,
                    CampaignName = dto.CampaignName,
                    Zone = dto.Zone,
                    ZoneId = dto.ZoneId,
                    Area = dto.Area,
                    AreaId = dto.AreaId,
                    TopPriority = dto.TopPriority,
                    ProposalSubmitted = dto.ProposalSubmitted,
                    LeadAssigned = !string.IsNullOrEmpty(dto.LeadAssigned)
                        ? dto.LeadAssigned
                        : null,
                    LeadType = dto.LeadType,
                    LeadStatus = dto.LeadStatus,
                    FollowUp = dto.FollowUp,
                    Query = dto.Query,
                    SchemeAttendee = dto.SchemeAttendee,
                    Amount = dto.Amount,
                    PipelineId = dto.PipelineId,
                    StartDate = dto.StartDate.HasValue ? DateTime.SpecifyKind(dto.StartDate.Value, DateTimeKind.Utc) : null,
                    EndDate = dto.EndDate.HasValue ? DateTime.SpecifyKind(dto.EndDate.Value, DateTimeKind.Utc) : null,
                    
                    // Lead Scoring Fields
                    HasDecisionMakerRole = dto.HasDecisionMakerRole,
                    HasExecutiveRole = dto.HasExecutiveRole,
                    HasManagerRole = dto.HasManagerRole,
                    IsLargeCompany = dto.IsLargeCompany,
                    IsMediumCompany = dto.IsMediumCompany,
                    IsSmallCompany = dto.IsSmallCompany,
                    IndustryFitScore = dto.IndustryFitScore,
                    GeographyScore = dto.GeographyScore,
                    HasBudgetConfirmed = dto.HasBudgetConfirmed,
                    HasProductPageVisit = dto.HasProductPageVisit,
                    HasPricingPageVisit = dto.HasPricingPageVisit,
                    HasEmailReply = dto.HasEmailReply,
                    HasEmailEngagement = dto.HasEmailEngagement,
                    HasDemoAttended = dto.HasDemoAttended,
                    HasIntentSignal = dto.HasIntentSignal,
                    
                    // Initialize stage tracking
                    CurrentStage = 0,
                    CurrentStageEnteredAt = DateTime.UtcNow
                };

                // Handle date range (for backward compatibility)
                if (!string.IsNullOrEmpty(dto.DateRange))
                {
                    var dates = dto.DateRange.Split(" to ");
                    if (dates.Length == 2)
                    {
                        if (DateTime.TryParse(dates[0], out var startDate))
                            lead.StartDate = DateTime.SpecifyKind(startDate, DateTimeKind.Utc);
                        if (DateTime.TryParse(dates[1], out var endDate))
                            lead.EndDate = DateTime.SpecifyKind(endDate, DateTimeKind.Utc);
                    }
                }

                // Handle Product Logo upload
                if (dto.ProductLogoFile != null)
                {
                    lead.ProductLogo = await SaveFileAsync(dto.ProductLogoFile, "logos");
                }

                // Handle Document upload
                if (dto.DocumentFile != null)
                {
                    lead.Document = await SaveFileAsync(dto.DocumentFile, "documents");
                    lead.DocumentOriginalName = dto.DocumentFile.FileName;
                }

                var createdLead = await _leadRepository.CreateAsync(lead);

                // Calculate initial lead score
                int cfs = 0;
                if (createdLead.HasDecisionMakerRole) cfs += 20;
                else if (createdLead.HasExecutiveRole) cfs += 15;
                else if (createdLead.HasManagerRole) cfs += 5;
                if (createdLead.IsLargeCompany) cfs += 15;
                else if (createdLead.IsMediumCompany) cfs += 13;
                else if (createdLead.IsSmallCompany) cfs += 10;
                cfs += Math.Min(Math.Max(createdLead.IndustryFitScore, 0), 5);
                cfs += Math.Min(Math.Max(createdLead.GeographyScore, 0), 5);
                if (createdLead.HasBudgetConfirmed) cfs += 5;
                int cbs = 0;
                if (createdLead.HasProductPageVisit) cbs += 10;
                if (createdLead.HasPricingPageVisit) cbs += 5;
                if (createdLead.HasEmailReply) cbs += 7;
                if (createdLead.HasEmailEngagement) cbs += 5;
                if (createdLead.HasDemoAttended) cbs += 5;
                if (createdLead.HasIntentSignal) cbs += 5;
                createdLead.FirmographicScore = cfs;
                createdLead.BehavioralScore = cbs;
                createdLead.TotalLeadScore = cfs + cbs;
                createdLead.LeadScoreBand = (cfs + cbs) >= 60 ? "HOT" : (cfs + cbs) >= 40 ? "WARM" : "COLD";
                createdLead.LastScoreCalculatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                // Handle ContactPersons from the array (already includes first contact + dynamic ones)
                var contactPersonsList = new List<ContactPerson>();
                
                if (dto.ContactPersons != null && dto.ContactPersons.Any())
                {
                    for (int i = 0; i < dto.ContactPersons.Count; i++)
                    {
                        if (!string.IsNullOrEmpty(dto.ContactPersons[i]))
                        {
                            contactPersonsList.Add(new ContactPerson
                            {
                                EntityType = CRM.Core.Enums.EntityType.Lead,
                                EntityId = createdLead.Id,
                                Name = dto.ContactPersons[i],
                                Designation = dto.ContactDesignations != null && i < dto.ContactDesignations.Count 
                                    ? dto.ContactDesignations[i] 
                                    : null,
                                Email = dto.ContactEmails != null && i < dto.ContactEmails.Count 
                                    ? dto.ContactEmails[i] 
                                    : null,
                                Phone = dto.ContactPhones != null && i < dto.ContactPhones.Count 
                                    ? dto.ContactPhones[i] 
                                    : null
                            });
                        }
                    }
                }
                
                // Save all contact persons
                if (contactPersonsList.Any())
                {
                    _context.ContactPersons.AddRange(contactPersonsList);
                    await _context.SaveChangesAsync();
                }

                // Handle single product
                if (dto.ProductId.HasValue && dto.ProductId.Value != Guid.Empty)
                {
                    var leadProduct = new LeadProduct
                    {
                        LeadId = createdLead.Id,
                        ProductId = dto.ProductId.Value,
                        ProductName = dto.ProductName,
                        ProductCode = dto.ProductCode
                    };
                    
                    _context.LeadProducts.Add(leadProduct);
                    await _context.SaveChangesAsync();
                }

                // Handle Proposal Documents
                if (dto.ProposalDocuments != null && dto.ProposalDocuments.Any())
                {
                    for (int i = 0; i < dto.ProposalDocuments.Count; i++)
                    {
                        var file = dto.ProposalDocuments[i];
                        if (file != null && file.Length > 0)
                        {
                            var documentPath = await SaveFileAsync(file, "proposals");
                            var documentId = dto.ProposalDocumentIds != null && i < dto.ProposalDocumentIds.Count 
                                ? dto.ProposalDocumentIds[i] 
                                : null;
                            
                            var proposalDoc = new ProposalDocument
                            {
                                LeadId = createdLead.Id,
                                DocumentId = documentId,
                                DocumentPath = documentPath,
                                OriginalFileName = file.FileName,
                                UploadedDate = DateTime.UtcNow,
                                CompanyId = company.Id,
                                DateAdded = DateTime.UtcNow,
                                DateUpdated = DateTime.UtcNow,
                                IsActive = true,
                                IsDeleted = false
                            };
                            
                            _context.ProposalDocuments.Add(proposalDoc);
                        }
                    }
                    await _context.SaveChangesAsync();
                }

                // Send notification if lead is assigned to someone
                if (!string.IsNullOrEmpty(dto.LeadAssigned))
                {
                    // Find the user by name
                    var assignedUser = await _context.Users
                        .FirstOrDefaultAsync(u => u.FullName == dto.LeadAssigned && u.CompanyId == company.Id && !u.IsDeleted);
                    
                    if (assignedUser != null)
                    {
                        // Get current user info
                        var currentUserNameClaim = User.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.Name)?.Value;
                        
                        var notification = new Notification
                        {
                            UserId = assignedUser.Id,
                            Title = "New Lead Assigned",
                            Message = $"{currentUserNameClaim ?? "Someone"} has assigned you a new lead: {dto.CompanyName}",
                            Type = "LeadAssignment",
                            RelatedEntityId = createdLead.Id,
                            ActionUrl = $"/Lead/Pipeline/{createdLead.Id}",
                            IsRead = false,
                            CompanyId = company.Id,
                            DateAdded = DateTime.UtcNow,
                            DateUpdated = DateTime.UtcNow,
                            IsActive = true,
                            IsDeleted = false
                        };

                        _context.Notifications.Add(notification);
                        await _context.SaveChangesAsync();
                    }
                }

                return Json(new { success = true, message = "Lead created successfully", leadId = createdLead.Id });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception creating lead: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return Json(new { success = false, message = "Error creating lead", error = ex.Message, stackTrace = ex.StackTrace });
            }
        }

        // API: PUT /Lead/Update/5
        [HttpPut]
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> Update(Guid id, [FromForm] UpdateLeadDto dto)
        {
            if (id != dto.Id)
            {
                return BadRequest(new { message = "ID mismatch" });
            }

            try
            {
                var existingLead = await _leadRepository.GetByIdAsync(id);
                if (existingLead == null)
                {
                    return NotFound(new { message = "Lead not found" });
                }

                // Capture the previous lead assignment for notification comparison
                var previousLeadAssigned = existingLead.LeadAssigned;

                // Server-side ownership check: only the assigned person or privileged roles can update
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "";
                var currentUserName = GetCurrentUserName();
                bool isPrivilegedRole = userRole == "Admin" || userRole == "CMO" || userRole == "CSO";
                bool isLeadOwner = !string.IsNullOrEmpty(existingLead.LeadAssigned)
                    && !string.IsNullOrEmpty(currentUserName)
                    && existingLead.LeadAssigned == currentUserName;

                if (!isPrivilegedRole && !isLeadOwner)
                {
                    return Forbid();
                }
                existingLead.CompanyName = dto.CompanyName;
                existingLead.Employee = dto.Employee;
                existingLead.OwnerName = dto.OwnerName;
                existingLead.Designation = dto.Designation;
                existingLead.ProductName = dto.ProductName;
                existingLead.ProductCode = dto.ProductCode;
                existingLead.LeadSource = dto.LeadSource;
                existingLead.Demonstration = dto.Demonstration;
                existingLead.CampaignName = dto.CampaignName;
                existingLead.Zone = dto.Zone;
                existingLead.ZoneId = dto.ZoneId;
                existingLead.Area = dto.Area;
                existingLead.AreaId = dto.AreaId;
                existingLead.TopPriority = dto.TopPriority;
                existingLead.ProposalSubmitted = dto.ProposalSubmitted;
                // Only overwrite LeadAssigned if a value was actually submitted — prevents stage change auto-save from clearing it
                if (!string.IsNullOrEmpty(dto.LeadAssigned))
                {
                    existingLead.LeadAssigned = dto.LeadAssigned;
                    var assignedUser = await _context.Users
                        .Where(u => u.CompanyId == existingLead.CompanyId && !u.IsDeleted
                                 && (u.FullName == dto.LeadAssigned || u.ContactEmail == dto.LeadAssigned))
                        .Select(u => u.Id)
                        .FirstOrDefaultAsync();
                    if (assignedUser != Guid.Empty)
                        existingLead.LeadAssignedUserId = assignedUser;
                }
                existingLead.LeadType = dto.LeadType;
                existingLead.LeadStatus = dto.LeadStatus;
                existingLead.FollowUp = dto.FollowUp;
                existingLead.Query = dto.Query;
                existingLead.SchemeAttendee = dto.SchemeAttendee;

                // Lock Amount once lead reaches Negotiation stage or beyond
                var leadWithPipeline = await _context.Leads
                    .Include(l => l.Pipeline)
                    .FirstOrDefaultAsync(l => l.Id == id);
                if (leadWithPipeline?.Pipeline != null && !string.IsNullOrEmpty(leadWithPipeline.Pipeline.Stage))
                {
                    var pStages = leadWithPipeline.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    var negIdx = Array.FindIndex(pStages, s => s.Trim().Equals("Negotiation", StringComparison.OrdinalIgnoreCase));
                    if (negIdx < 0 || existingLead.CurrentStage <= negIdx)
                        existingLead.Amount = dto.Amount;
                }
                else
                {
                    existingLead.Amount = dto.Amount;
                }
                existingLead.PipelineId = dto.PipelineId;
                existingLead.StartDate = dto.StartDate.HasValue ? DateTime.SpecifyKind(dto.StartDate.Value, DateTimeKind.Utc) : null;
                existingLead.EndDate = dto.EndDate.HasValue ? DateTime.SpecifyKind(dto.EndDate.Value, DateTimeKind.Utc) : null;

                // Lead Scoring Fields
                existingLead.HasDecisionMakerRole = dto.HasDecisionMakerRole;
                existingLead.HasExecutiveRole = dto.HasExecutiveRole;
                existingLead.HasManagerRole = dto.HasManagerRole;
                existingLead.IsLargeCompany = dto.IsLargeCompany;
                existingLead.IsMediumCompany = dto.IsMediumCompany;
                existingLead.IsSmallCompany = dto.IsSmallCompany;
                existingLead.IndustryFitScore = dto.IndustryFitScore;
                existingLead.GeographyScore = dto.GeographyScore;
                existingLead.HasBudgetConfirmed = dto.HasBudgetConfirmed;
                existingLead.HasProductPageVisit = dto.HasProductPageVisit;
                existingLead.HasPricingPageVisit = dto.HasPricingPageVisit;
                existingLead.HasEmailReply = dto.HasEmailReply;
                existingLead.HasEmailEngagement = dto.HasEmailEngagement;
                existingLead.HasDemoAttended = dto.HasDemoAttended;
                existingLead.HasIntentSignal = dto.HasIntentSignal;

                // Recalculate scores inline
                int fs = 0;
                if (existingLead.HasDecisionMakerRole) fs += 20;
                else if (existingLead.HasExecutiveRole) fs += 15;
                else if (existingLead.HasManagerRole) fs += 5;
                if (existingLead.IsLargeCompany) fs += 15;
                else if (existingLead.IsMediumCompany) fs += 13;
                else if (existingLead.IsSmallCompany) fs += 10;
                fs += Math.Min(Math.Max(existingLead.IndustryFitScore, 0), 5);
                fs += Math.Min(Math.Max(existingLead.GeographyScore, 0), 5);
                if (existingLead.HasBudgetConfirmed) fs += 5;

                int bs = 0;
                if (existingLead.HasProductPageVisit) bs += 10;
                if (existingLead.HasPricingPageVisit) bs += 5;
                if (existingLead.HasEmailReply) bs += 7;
                if (existingLead.HasEmailEngagement) bs += 5;
                if (existingLead.HasDemoAttended) bs += 5;
                if (existingLead.HasIntentSignal) bs += 5;

                existingLead.FirmographicScore = fs;
                existingLead.BehavioralScore = bs;
                existingLead.TotalLeadScore = fs + bs;
                existingLead.LeadScoreBand = (fs + bs) >= 60 ? "HOT" : (fs + bs) >= 40 ? "WARM" : "COLD";
                existingLead.LastScoreCalculatedAt = DateTime.UtcNow;

                // Handle date range (for backward compatibility)
                if (!string.IsNullOrEmpty(dto.DateRange))
                {
                    var dates = dto.DateRange.Split(" to ");
                    if (dates.Length == 2)
                    {
                        if (DateTime.TryParse(dates[0], out var startDate))
                            existingLead.StartDate = DateTime.SpecifyKind(startDate, DateTimeKind.Utc);
                        if (DateTime.TryParse(dates[1], out var endDate))
                            existingLead.EndDate = DateTime.SpecifyKind(endDate, DateTimeKind.Utc);
                    }
                }

                // Handle file uploads
                if (dto.ProductLogoFile != null)
                {
                    existingLead.ProductLogo = await SaveFileAsync(dto.ProductLogoFile, "logos");
                }

                // Handle document update/removal
                if (dto.DocumentFile != null)
                {
                    // New file uploaded
                    existingLead.Document = await SaveFileAsync(dto.DocumentFile, "documents");
                    existingLead.DocumentOriginalName = dto.DocumentFile.FileName;
                }
                else if (string.IsNullOrEmpty(dto.KeepExistingDocument))
                {
                    // Document was removed (keepExistingDocument is empty)
                    existingLead.Document = null;
                    existingLead.DocumentOriginalName = null;
                }
                // else: keep existing document (do nothing)

                // Handle SiteVisit text
                if (dto.SiteVisit != null)
                    existingLead.SiteVisit = dto.SiteVisit;

                // Handle BOQ file uploads (store as semicolon-separated paths)
                if (dto.BOQFiles != null && dto.BOQFiles.Any())
                {
                    var boqPaths = new List<string>();
                    if (!string.IsNullOrEmpty(existingLead.BOQ))
                        boqPaths.AddRange(existingLead.BOQ.Split(';', StringSplitOptions.RemoveEmptyEntries));
                    foreach (var file in dto.BOQFiles)
                    {
                        if (file != null && file.Length > 0 && file.Length <= 2 * 1024 * 1024)
                        {
                            var path = await SaveFileAsync(file, "boq");
                            if (!boqPaths.Contains(path))
                                boqPaths.Add(path);
                        }
                    }
                    existingLead.BOQ = string.Join(";", boqPaths);
                }

                // Handle Architectural Layout Plan file uploads
                if (dto.ArchitecturalLayoutPlanFiles != null && dto.ArchitecturalLayoutPlanFiles.Any())
                {
                    var alpPaths = new List<string>();
                    if (!string.IsNullOrEmpty(existingLead.ArchitecturalLayoutPlan))
                        alpPaths.AddRange(existingLead.ArchitecturalLayoutPlan.Split(';', StringSplitOptions.RemoveEmptyEntries));
                    foreach (var file in dto.ArchitecturalLayoutPlanFiles)
                    {
                        if (file != null && file.Length > 0 && file.Length <= 2 * 1024 * 1024)
                        {
                            var path = await SaveFileAsync(file, "architectural");
                            if (!alpPaths.Contains(path))
                                alpPaths.Add(path);
                        }
                    }
                    existingLead.ArchitecturalLayoutPlan = string.Join(";", alpPaths);
                }

                // Handle ContactPersons update - only update if form submitted contact data
                var hasContactData = dto.ContactPersons != null && dto.ContactPersons.Any(c => !string.IsNullOrEmpty(c));
                if (hasContactData)
                {
                    // Soft delete the old contact persons that belong to this lead
                    var existingContacts = await _context.ContactPersons
                        .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Lead && cp.EntityId == existingLead.Id && !cp.IsDeleted)
                        .ToListAsync();

                    foreach (var contact in existingContacts)
                    {
                        contact.IsDeleted = true;
                        contact.DateDeleted = DateTime.UtcNow;
                    }

                    if (existingContacts.Any())
                    {
                        _context.ContactPersons.UpdateRange(existingContacts);
                        await _context.SaveChangesAsync();
                    }

                    // Add new contact persons
                    var contactPersonsList = new List<ContactPerson>();

                    for (int i = 0; i < dto.ContactPersons!.Count; i++)
                    {
                        if (!string.IsNullOrEmpty(dto.ContactPersons[i]))
                        {
                            contactPersonsList.Add(new ContactPerson
                            {
                                EntityType = CRM.Core.Enums.EntityType.Lead,
                                EntityId = existingLead.Id,
                                Name = dto.ContactPersons[i],
                                Designation = dto.ContactDesignations != null && i < dto.ContactDesignations.Count
                                    ? dto.ContactDesignations[i]
                                    : null,
                                Email = dto.ContactEmails != null && i < dto.ContactEmails.Count
                                    ? dto.ContactEmails[i]
                                    : null,
                                Phone = dto.ContactPhones != null && i < dto.ContactPhones.Count
                                    ? dto.ContactPhones[i]
                                    : null
                            });
                        }
                    }

                    if (contactPersonsList.Any())
                    {
                        _context.ContactPersons.AddRange(contactPersonsList);
                        await _context.SaveChangesAsync();
                    }
                }

                // Handle single product update - only update if a product was actually submitted
                if (dto.ProductId.HasValue && dto.ProductId.Value != Guid.Empty)
                {
                    var existingProductIds = await _context.LeadProducts
                        .Where(lp => lp.LeadId == existingLead.Id)
                        .Select(lp => lp.Id)
                        .ToListAsync();

                    if (existingProductIds.Any())
                    {
                        var productsToDelete = await _context.LeadProducts
                            .Where(lp => existingProductIds.Contains(lp.Id))
                            .ToListAsync();

                        _context.LeadProducts.RemoveRange(productsToDelete);
                        await _context.SaveChangesAsync();
                    }

                    var leadProduct = new LeadProduct
                    {
                        LeadId = existingLead.Id,
                        ProductId = dto.ProductId.Value,
                        ProductName = dto.ProductName,
                        ProductCode = dto.ProductCode
                    };
                    
                    _context.LeadProducts.Add(leadProduct);
                    await _context.SaveChangesAsync();
                }

                // Handle Proposal Documents update
                // First, soft-delete any documents the user removed
                if (dto.DeletedProposalDocumentIds != null && dto.DeletedProposalDocumentIds.Any())
                {
                    var docsToDelete = await _context.ProposalDocuments
                        .Where(pd => dto.DeletedProposalDocumentIds.Contains(pd.Id) && pd.LeadId == existingLead.Id && !pd.IsDeleted)
                        .ToListAsync();
                    foreach (var doc in docsToDelete)
                    {
                        doc.IsDeleted = true;
                        doc.DateUpdated = DateTime.UtcNow;
                    }
                    await _context.SaveChangesAsync();
                }

                // Add new proposal documents
                if (dto.ProposalDocuments != null && dto.ProposalDocuments.Any())
                {
                    var existingDocNames = await _context.ProposalDocuments
                        .Where(pd => pd.LeadId == existingLead.Id && !pd.IsDeleted)
                        .Select(pd => pd.OriginalFileName)
                        .ToListAsync();

                    for (int i = 0; i < dto.ProposalDocuments.Count; i++)
                    {
                        var file = dto.ProposalDocuments[i];
                        if (file != null && file.Length > 0)
                        {
                            // Skip if a doc with the same filename already exists
                            if (existingDocNames.Contains(file.FileName))
                                continue;

                            var documentPath = await SaveFileAsync(file, "proposals");
                            var documentId = dto.ProposalDocumentIds != null && i < dto.ProposalDocumentIds.Count 
                                ? dto.ProposalDocumentIds[i] 
                                : null;
                            
                            var proposalDoc = new ProposalDocument
                            {
                                LeadId = existingLead.Id,
                                DocumentId = documentId,
                                DocumentPath = documentPath,
                                OriginalFileName = file.FileName,
                                UploadedDate = DateTime.UtcNow,
                                CompanyId = existingLead.CompanyId,
                                DateAdded = DateTime.UtcNow,
                                DateUpdated = DateTime.UtcNow,
                                IsActive = true,
                                IsDeleted = false
                            };
                            
                            _context.ProposalDocuments.Add(proposalDoc);
                        }
                    }
                    await _context.SaveChangesAsync();
                }

                await _leadRepository.UpdateAsync(existingLead);

                // Send notification if lead assignment changed
                if (!string.IsNullOrEmpty(dto.LeadAssigned) && dto.LeadAssigned != previousLeadAssigned)
                {
                    // Find the user by name
                    var assignedUser = await _context.Users
                        .FirstOrDefaultAsync(u => u.FullName == dto.LeadAssigned && u.CompanyId == existingLead.CompanyId && !u.IsDeleted);
                    
                    if (assignedUser != null)
                    {
                        // Get current user info
                        var currentUserNameClaim = User.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.Name)?.Value;
                        
                        var notification = new Notification
                        {
                            UserId = assignedUser.Id,
                            Title = "Lead Assigned to You",
                            Message = $"{currentUserNameClaim ?? "Someone"} has assigned you a lead: {dto.CompanyName}",
                            Type = "LeadAssignment",
                            RelatedEntityId = existingLead.Id,
                            ActionUrl = $"/Lead/Pipeline/{existingLead.Id}",
                            IsRead = false,
                            CompanyId = existingLead.CompanyId,
                            DateAdded = DateTime.UtcNow,
                            DateUpdated = DateTime.UtcNow,
                            IsActive = true,
                            IsDeleted = false
                        };

                        _context.Notifications.Add(notification);
                        await _context.SaveChangesAsync();
                    }
                }

                return Json(new { success = true, message = "Lead updated successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error updating lead", error = ex.Message });
            }
        }

        // API: DELETE /Lead/Delete/5
        [HttpDelete]
        [RoleAuthorize("Admin", "CMO", "CSO")]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(id);
                
                if (lead == null)
                {
                    return NotFound(new { message = "Lead not found" });
                }

                // Soft delete
                lead.IsDeleted = true;
                lead.DateDeleted = DateTime.UtcNow;
                await _leadRepository.UpdateAsync(lead);

                return Json(new { success = true, message = "Lead deleted successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error deleting lead", error = ex.Message });
            }
        }

        // API: POST /Lead/BulkDelete
        [HttpPost]
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> BulkDelete([FromBody] List<Guid> leadIds)
        {
            try
            {
                if (leadIds == null || !leadIds.Any())
                {
                    return BadRequest(new { success = false, message = "No leads selected for deletion" });
                }

                int deletedCount = 0;
                foreach (var leadId in leadIds)
                {
                    var lead = await _leadRepository.GetByIdAsync(leadId);
                    if (lead != null && !lead.IsDeleted)
                    {
                        lead.IsDeleted = true;
                        lead.DateDeleted = DateTime.UtcNow;
                        await _leadRepository.UpdateAsync(lead);
                        deletedCount++;
                    }
                }

                return Json(new { success = true, message = $"{deletedCount} lead(s) deleted successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error deleting leads", error = ex.Message });
            }
        }

        // API: POST /Lead/BulkAssign
        [HttpPost]
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> BulkAssign([FromBody] BulkAssignDto dto)
        {
            try
            {
                if (dto.LeadIds == null || !dto.LeadIds.Any())
                {
                    return BadRequest(new { success = false, message = "No leads selected for assignment" });
                }

                if (string.IsNullOrEmpty(dto.AssignedToUserId) || string.IsNullOrEmpty(dto.AssignedToUserName))
                {
                    return BadRequest(new { success = false, message = "User information is required" });
                }

                // Get current user ID from claims
                var currentUserIdClaim = User.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var currentUserNameClaim = User.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.Name)?.Value;
                
                if (string.IsNullOrEmpty(currentUserIdClaim) || !Guid.TryParse(currentUserIdClaim, out Guid currentUserId))
                {
                    return Json(new { success = false, message = "Unable to identify current user" });
                }

                if (!Guid.TryParse(dto.AssignedToUserId, out Guid assignedToUserId))
                {
                    return Json(new { success = false, message = "Invalid user ID" });
                }

                int assignedCount = 0;
                foreach (var leadId in dto.LeadIds)
                {
                    var lead = await _leadRepository.GetByIdAsync(leadId);
                    if (lead != null && !lead.IsDeleted)
                    {
                        // Update lead assignment
                        lead.LeadAssigned = dto.AssignedToUserName;
                        lead.LeadAssignedUserId = assignedToUserId;
                        lead.DateUpdated = DateTime.UtcNow;
                        await _leadRepository.UpdateAsync(lead);

                        // Create lead share record for history
                        var leadShare = new LeadShare
                        {
                            LeadId = leadId,
                            SharedByUserId = currentUserId,
                            SharedByUserName = currentUserNameClaim ?? "Unknown",
                            SharedWithUserId = assignedToUserId,
                            SharedWithUserName = dto.AssignedToUserName,
                            SharedDate = DateTime.UtcNow,
                            Note = dto.Note,
                            CompanyId = lead.CompanyId,
                            DateAdded = DateTime.UtcNow,
                            DateUpdated = DateTime.UtcNow,
                            IsActive = true,
                            IsDeleted = false
                        };
                        _context.LeadShares.Add(leadShare);

                        // Create notification for the assigned user
                        var notification = new Notification
                        {
                            UserId = assignedToUserId,
                            Title = "Leads Assigned to You",
                            Message = $"{currentUserNameClaim ?? "Someone"} has assigned a lead to you: {lead.CompanyName}",
                            Type = "LeadShare",
                            RelatedEntityId = leadId,
                            ActionUrl = $"/Lead/Pipeline/{leadId}",
                            IsRead = false,
                            CompanyId = lead.CompanyId,
                            DateAdded = DateTime.UtcNow,
                            DateUpdated = DateTime.UtcNow,
                            IsActive = true,
                            IsDeleted = false
                        };
                        _context.Notifications.Add(notification);

                        assignedCount++;
                    }
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = $"{assignedCount} lead(s) assigned successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error assigning leads", error = ex.Message });
            }
        }

        // API: POST /Lead/UpdateClosedStatus
        [HttpPost]
        public async Task<IActionResult> UpdateClosedStatus([FromBody] UpdateClosedStatusDto dto)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(dto.LeadId);
                
                if (lead == null)
                {
                    return NotFound(new { message = "Lead not found" });
                }

                if (!CanModifyLead(lead)) return Forbid();

                lead.IsClosed = true;
                lead.ClosedStatus = dto.Status; // "Win" or "Lose"
                lead.ClosedDescription = dto.Description;
                lead.ClosedDate = DateTime.UtcNow;
                
                // Set LeadStatus enum based on Win/Lose
                if (dto.Status == "Win")
                {
                    lead.LeadStatus = CRM.Core.Enums.LeadStatus.ClosedWon;
                    
                    // Generate Land & Expand number if not already set
                    if (string.IsNullOrEmpty(lead.LandExpandNumber))
                    {
                        var lastLandExpand = await _context.Leads
                            .Where(l => !l.IsDeleted && l.LandExpandNumber != null)
                            .OrderByDescending(l => l.DateAdded)
                            .FirstOrDefaultAsync();
                        
                        int nextNumber = 1;
                        if (lastLandExpand != null && !string.IsNullOrEmpty(lastLandExpand.LandExpandNumber))
                        {
                            var numberPart = lastLandExpand.LandExpandNumber.Replace("LE-", "");
                            if (int.TryParse(numberPart, out int lastNumber))
                            {
                                nextNumber = lastNumber + 1;
                            }
                        }
                        
                        lead.LandExpandNumber = $"LE-{nextNumber:D5}";
                    }
                }
                else if (dto.Status == "Lose")
                {
                    lead.LeadStatus = CRM.Core.Enums.LeadStatus.ClosedLost;
                }
                
                // Set CurrentStage to the last stage index
                if (lead.Pipeline != null && !string.IsNullOrEmpty(lead.Pipeline.Stage))
                {
                    var stages = lead.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    lead.CurrentStage = stages.Length - 1; // Last stage index
                }
                
                await _leadRepository.UpdateAsync(lead);

                // #7 Notify deal closed (win/lose) — both SDR and Admin
                try
                {
                    var sdrUserId = lead.LeadAssignedUserId ?? GetCurrentUserId() ?? Guid.Empty;
                    await _crmNotificationService.NotifyDealClosedAsync(
                        lead.Id, lead.CompanyName ?? "Unknown", dto.Status == "Win",
                        lead.Id, sdrUserId, lead.CompanyId);
                }
                catch (Exception notifEx) { _logger.LogError(notifEx, "Failed to send deal closed notification"); }

                return Json(new { success = true, message = "Lead status updated successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error updating lead status", error = ex.Message });
            }
        }

        // API: POST /Lead/RequestStageApproval
        // Called when a non-admin tries to move Proposal → Negotiation
        [HttpPost]
        public async Task<IActionResult> RequestStageApproval([FromBody] UpdateStageDto dto)
        {
            try
            {
                var lead = await _context.Leads.Include(l => l.Pipeline).FirstOrDefaultAsync(l => l.Id == dto.LeadId);
                if (lead == null) return NotFound(new { success = false, message = "Lead not found" });

                var pipelineStages = lead.Pipeline?.Stage?.Split(',', StringSplitOptions.RemoveEmptyEntries);
                var fromStageName = pipelineStages != null && lead.CurrentStage >= 0 && lead.CurrentStage < pipelineStages.Length
                    ? pipelineStages[lead.CurrentStage].Trim() : $"Stage {lead.CurrentStage}";
                var toStageName = pipelineStages != null && dto.Stage >= 0 && dto.Stage < pipelineStages.Length
                    ? pipelineStages[dto.Stage].Trim() : $"Stage {dto.Stage}";

                // Cancel any existing pending request for this lead/transition
                var existing = await _context.StageApprovalRequests
                    .Where(r => r.LeadId == dto.LeadId && r.Status == "Pending" && !r.IsDeleted)
                    .ToListAsync();
                foreach (var r in existing) { r.IsDeleted = true; r.DateUpdated = DateTime.UtcNow; }

                var request = new CRM.Core.Models.StageApprovalRequest
                {
                    LeadId = dto.LeadId,
                    CompanyId = lead.CompanyId,
                    FromStage = lead.CurrentStage,
                    ToStage = dto.Stage,
                    FromStageName = fromStageName,
                    ToStageName = toStageName,
                    RequestedByUserId = GetCurrentUserId()?.ToString(),
                    RequestedByUserName = GetCurrentUserName(),
                    Status = "Pending",
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    IsActive = true,
                    IsDeleted = false
                };
                _context.StageApprovalRequests.Add(request);

                // Notify all Admin / CMO / CSO users in the same company
                var approvers = await _context.Users
                    .Where(u => u.CompanyId == lead.CompanyId && u.IsActive && !u.IsDeleted &&
                                u.Role != null &&
                                ((int)u.Role == (int)CRM.Core.Enums.UserRole.Admin ||
                                 (int)u.Role == (int)CRM.Core.Enums.UserRole.CMO ||
                                 (int)u.Role == (int)CRM.Core.Enums.UserRole.CSO))
                    .ToListAsync();

                foreach (var approver in approvers)
                {
                    _context.Notifications.Add(new CRM.Core.Models.Notification
                    {
                        UserId = approver.Id,
                        CompanyId = lead.CompanyId,
                        Title = "Stage Approval Required",
                        Message = $"{GetCurrentUserName()} wants to move lead \"{lead.CompanyName}\" from {fromStageName} to {toStageName}.",
                        Type = "StageApproval",
                        Category = "Approval",
                        Channel = "InApp",
                        IsDismissed = false,
                        RelatedEntityId = request.Id,
                        ActionUrl = $"/Lead/Pipeline/{lead.Id}",
                        IsRead = false,
                        DateAdded = DateTime.UtcNow,
                        DateUpdated = DateTime.UtcNow,
                        IsActive = true,
                        IsDeleted = false
                    });
                }

                // Notify the requester (SDR) that it is pending
                var sdrId = GetCurrentUserId();
                if (sdrId.HasValue)
                {
                    await _crmNotificationService.NotifyApprovalStatusAsync(
                        lead.Id, lead.CompanyName ?? "Unknown", "Pending", "", sdrId.Value, lead.CompanyId);
                }

                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Approval request sent to management.", requestId = request.Id });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error sending approval request", error = ex.Message });
            }
        }

        // API: POST /Lead/ActOnStageApproval
        [HttpPost]
        public async Task<IActionResult> ActOnStageApproval([FromBody] ActOnStageApprovalDto dto)
        {
            try
            {
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "";
                bool isApprover = userRole == "Admin" || userRole == "CMO" || userRole == "CSO";
                if (!isApprover) return Forbid();

                var request = await _context.StageApprovalRequests
                    .Include(r => r.Lead).ThenInclude(l => l!.Pipeline)
                    .Include(r => r.Lead).ThenInclude(l => l!.LeadProducts)
                    .FirstOrDefaultAsync(r => r.Id == dto.RequestId && !r.IsDeleted);

                if (request == null) return NotFound(new { success = false, message = "Request not found" });
                if (request.Status != "Pending") return BadRequest(new { success = false, message = "Request already actioned" });

                request.Status = dto.Approve ? "Approved" : "Rejected";
                request.ActionedByUserId = GetCurrentUserId()?.ToString();
                request.ActionedByUserName = GetCurrentUserName();
                request.ActionedAt = DateTime.UtcNow;
                request.RejectionReason = dto.Approve ? null : dto.Reason;
                request.DateUpdated = DateTime.UtcNow;

                if (dto.Approve && request.Lead != null)
                {
                    // Perform the actual stage move
                    var lead = request.Lead;
                    var oldStage = lead.CurrentStage;
                    lead.CurrentStage = request.ToStage;
                    lead.CurrentStageEnteredAt = DateTime.UtcNow;
                    lead.StageDurationNotifiedAt = null;

                    var pipelineStages = lead.Pipeline?.Stage?.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    _context.LeadStageHistories.Add(new CRM.Core.Models.LeadStageHistory
                    {
                        LeadId = lead.Id,
                        CompanyId = lead.CompanyId,
                        FromStage = oldStage,
                        ToStage = request.ToStage,
                        FromStageName = request.FromStageName ?? "",
                        ToStageName = request.ToStageName ?? "",
                        ChangedByUserId = GetCurrentUserId()?.ToString(),
                        ChangedByUserName = GetCurrentUserName(),
                        ChangedAt = DateTime.UtcNow
                    });

                    // Handle Negotiation-specific logic (deal creation etc.)
                    if (request.ToStageName?.Equals("Negotiation", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        lead.NegotiationEnteredAt = DateTime.UtcNow;
                        var existingDeal = await _context.Deals.FirstOrDefaultAsync(d => d.LeadId == lead.Id && !d.IsDeleted);
                        if (existingDeal == null)
                        {
                            var lastDeal = await _context.Deals.Where(d => !d.IsDeleted && d.DealNumber != null).OrderByDescending(d => d.DateAdded).FirstOrDefaultAsync();
                            int nextNum = 1;
                            if (lastDeal != null && !string.IsNullOrEmpty(lastDeal.DealNumber))
                            {
                                var np = lastDeal.DealNumber.Replace("D-", "");
                                if (int.TryParse(np, out int ln)) nextNum = ln + 1;
                            }
                            var firstProduct = lead.LeadProducts?.FirstOrDefault();
                            _context.Deals.Add(new Deal
                            {
                                CompanyId = lead.CompanyId,
                                DealNumber = $"D-{nextNum:D5}",
                                CompName = lead.CompanyName,
                                ProductId = firstProduct?.ProductId,
                                LeadId = lead.Id,
                                DateAdded = DateTime.UtcNow,
                                DateUpdated = DateTime.UtcNow,
                                IsActive = true,
                                IsDeleted = false
                            });
                        }
                    }
                }

                // Notify the requester of the decision
                if (!string.IsNullOrEmpty(request.RequestedByUserId) && Guid.TryParse(request.RequestedByUserId, out var requesterId))
                {
                    await _crmNotificationService.NotifyApprovalStatusAsync(
                        request.LeadId, 
                        request.Lead?.CompanyName ?? "Unknown", 
                        dto.Approve ? "Approved" : "Rejected", 
                        dto.Reason ?? "", 
                        requesterId, 
                        request.Lead?.CompanyId ?? Guid.Empty);
                }

                await _context.SaveChangesAsync();
                return Json(new { success = true, approved = dto.Approve, message = dto.Approve ? "Stage move approved." : "Stage move rejected." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error processing approval", error = ex.Message });
            }
        }

        // API: GET /Lead/GetPendingStageApprovals
        [HttpGet]
        public async Task<IActionResult> GetPendingStageApprovals()
        {
            try
            {
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "";
                bool isApprover = userRole == "Admin" || userRole == "CMO" || userRole == "CSO";
                if (!isApprover) return Json(new List<object>());

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid.TryParse(companyIdClaim, out Guid companyId);

                var requests = await _context.StageApprovalRequests
                    .Include(r => r.Lead)
                    .Where(r => r.CompanyId == companyId && r.Status == "Pending" && !r.IsDeleted)
                    .OrderByDescending(r => r.DateAdded)
                    .Select(r => new {
                        r.Id,
                        r.LeadId,
                        companyName = r.Lead != null ? r.Lead.CompanyName : "",
                        r.FromStageName,
                        r.ToStageName,
                        r.RequestedByUserName,
                        requestedAt = r.DateAdded
                    })
                    .ToListAsync();

                return Json(requests);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // API: GET /Lead/GetLeadPendingApproval
        [HttpGet]
        public async Task<IActionResult> GetLeadPendingApproval(Guid leadId)
        {
            try
            {
                var request = await _context.StageApprovalRequests
                    .Where(r => r.LeadId == leadId && r.Status == "Pending" && !r.IsDeleted)
                    .OrderByDescending(r => r.DateAdded)
                    .Select(r => new { r.Id, r.FromStageName, r.ToStageName, r.RequestedByUserName, r.DateAdded })
                    .FirstOrDefaultAsync();

                return Json(new { hasPending = request != null, request });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // API: POST /Lead/UpdateStage
        [HttpPost]
        public async Task<IActionResult> UpdateStage([FromBody] UpdateStageDto dto)
        {
            try
            {
                var lead = await _context.Leads
                    .Include(l => l.Pipeline)
                    .Include(l => l.LeadProducts)
                    .FirstOrDefaultAsync(l => l.Id == dto.LeadId);
                
                if (lead == null)
                {
                    return NotFound(new { message = "Lead not found" });
                }

                // Capture the old stage before updating
                var oldStage = lead.CurrentStage;

                // Server-side ownership check
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "";
                var currentUserName = GetCurrentUserName();
                bool isPrivilegedRole = userRole == "Admin" || userRole == "CMO" || userRole == "CSO";
                bool isLeadOwner = !string.IsNullOrEmpty(lead.LeadAssigned)
                    && !string.IsNullOrEmpty(currentUserName)
                    && lead.LeadAssigned == currentUserName;
                if (!isPrivilegedRole && !isLeadOwner)
                    return Forbid();
                lead.CurrentStage = dto.Stage;

                // Track when lead entered current stage (for stage duration notifications)
                if (oldStage != dto.Stage)
                {
                    lead.CurrentStageEnteredAt = DateTime.UtcNow;
                    lead.StageDurationNotifiedAt = null; // Reset notification flag for new stage

                    // Record stage change history
                    var pipelineStages = lead.Pipeline?.Stage?.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    var fromStageName = pipelineStages != null && oldStage >= 0 && oldStage < pipelineStages.Length
                        ? pipelineStages[oldStage].Trim() : $"Stage {oldStage}";
                    var toStageName = pipelineStages != null && dto.Stage >= 0 && dto.Stage < pipelineStages.Length
                        ? pipelineStages[dto.Stage].Trim() : $"Stage {dto.Stage}";

                    var changedByUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                    var changedByUserName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;

                    _context.LeadStageHistories.Add(new CRM.Core.Models.LeadStageHistory
                    {
                        LeadId = lead.Id,
                        CompanyId = lead.CompanyId,
                        FromStage = oldStage,
                        ToStage = dto.Stage,
                        FromStageName = fromStageName,
                        ToStageName = toStageName,
                        ChangedByUserId = changedByUserId,
                        ChangedByUserName = changedByUserName,
                        ChangedAt = DateTime.UtcNow
                    });
                }

                // Clear NegotiationEnteredAt if leaving Negotiation stage
                if (lead.NegotiationEnteredAt.HasValue)
                {
                    var stages = lead.Pipeline?.Stage?.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    var currentStageName = stages != null && dto.Stage >= 0 && dto.Stage < stages.Length
                        ? stages[dto.Stage].Trim() : string.Empty;
                    if (!currentStageName.Equals("Negotiation", StringComparison.OrdinalIgnoreCase))
                        lead.NegotiationEnteredAt = null;
                }
                
                // Check if lead is moving to Negotiation stage
                if (lead.Pipeline != null && !string.IsNullOrEmpty(lead.Pipeline.Stage))
                {
                    var stages = lead.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    if (dto.Stage >= 0 && dto.Stage < stages.Length)
                    {
                        var stageName = stages[dto.Stage].Trim();
                        
                        // If moving to Negotiation stage, create a Deal
                        if (stageName.Equals("Negotiation", StringComparison.OrdinalIgnoreCase))
                        {
                            // Record when lead entered Negotiation for 15-day expiry check
                            lead.NegotiationEnteredAt = DateTime.UtcNow;
                            // Check if Deal already exists for this Lead
                            var existingDeal = await _context.Deals
                                .FirstOrDefaultAsync(d => d.LeadId == lead.Id && !d.IsDeleted);
                            
                            if (existingDeal == null)
                            {
                                // Generate sequential deal number
                                var lastDeal = await _context.Deals
                                    .Where(d => !d.IsDeleted && d.DealNumber != null)
                                    .OrderByDescending(d => d.DateAdded)
                                    .FirstOrDefaultAsync();
                                
                                int nextNumber = 1;
                                if (lastDeal != null && !string.IsNullOrEmpty(lastDeal.DealNumber))
                                {
                                    var numberPart = lastDeal.DealNumber.Replace("D-", "");
                                    if (int.TryParse(numberPart, out int lastNumber))
                                    {
                                        nextNumber = lastNumber + 1;
                                    }
                                }
                                
                                string dealNumber = $"D-{nextNumber:D5}";
                                
                                // Get product info from LeadProducts if available
                                var firstProduct = lead.LeadProducts?.FirstOrDefault();
                                
                                // Create new Deal from Lead
                                var deal = new Deal
                                {
                                    CompanyId = lead.CompanyId,
                                    DealNumber = dealNumber,
                                    CompName = lead.CompanyName,
                                    ProductId = firstProduct?.ProductId,
                                    ProductName = firstProduct?.ProductName ?? lead.ProductName,
                                    ProductCode = firstProduct?.ProductCode ?? lead.ProductCode,
                                    CampaignName = lead.CampaignName,
                                    LeadSource = lead.LeadSource,
                                    LeadId = lead.Id, // Set foreign key
                                    Stage = stageName,
                                    StartDate = lead.StartDate,
                                    EndDate = lead.EndDate,
                                    // Initialize with default values - can be updated later
                                    Probality = 50, // Default 50% probability for negotiation
                                    ProceedToAccount = false
                                };
                                
                                _context.Deals.Add(deal);
                                await _context.SaveChangesAsync();
                                
                                // Copy contact persons from Lead to Deal using ContactCopyService
                                await _contactCopyService.CopyLeadContactsToDealAsync(lead.Id, deal.Id);
                                
                                Console.WriteLine($"Deal created automatically for Lead {lead.Id} with DealNumber {dealNumber}");
                            }
                        }
                    }
                }
                
                await _leadRepository.UpdateAsync(lead);

                // #4 Stage Change notification — SDR + Admin
                if (oldStage != dto.Stage)
                {
                    try
                    {
                        var pStages = lead.Pipeline?.Stage?.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        var fromName = pStages != null && oldStage >= 0 && oldStage < pStages.Length ? pStages[oldStage].Trim() : $"Stage {oldStage}";
                        var toName = pStages != null && dto.Stage >= 0 && dto.Stage < pStages.Length ? pStages[dto.Stage].Trim() : $"Stage {dto.Stage}";
                        var sdrId = lead.LeadAssignedUserId ?? GetCurrentUserId() ?? Guid.Empty;
                        await _crmNotificationService.NotifyStageChangeAsync(lead.Id, lead.CompanyName ?? "Unknown", fromName, toName, sdrId, lead.CompanyId);
                    }
                    catch (Exception notifEx) { _logger.LogError(notifEx, "Failed to send stage change notification"); }
                }

                // #5 Check if lead is HOT after stage move
                if (lead.LeadScoreBand == "HOT")
                {
                    try
                    {
                        var sdrId = lead.LeadAssignedUserId ?? GetCurrentUserId() ?? Guid.Empty;
                        // Only notify if not already notified (check for existing)
                        var alreadyNotified = await _context.Notifications.AnyAsync(n => n.RelatedEntityId == lead.Id && n.Type == "LeadHot" && !n.IsDeleted);
                        if (!alreadyNotified)
                            await _crmNotificationService.NotifyLeadTurnedHotAsync(lead.Id, lead.CompanyName ?? "Unknown", sdrId, lead.CompanyId);
                    }
                    catch (Exception notifEx) { _logger.LogError(notifEx, "Failed to send HOT lead notification"); }
                }

                return Json(new { success = true, message = "Stage updated successfully" });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating stage: {ex.Message}");
                return Json(new { success = false, message = "Error updating stage", error = ex.Message });
            }
        }

        // Import Leads from CSV or Excel
        [HttpPost]
        [IgnoreAntiforgeryToken]
        [RoleAuthorize("Admin", "CMO", "CSO")]
        public async Task<IActionResult> Import()
        {
            Console.WriteLine("Import endpoint called");
            
            // Check if file exists in request
            var file = Request.Form.Files.FirstOrDefault();
            Console.WriteLine($"File from form: {file?.FileName ?? "null"}");
            
            if (file == null || file.Length == 0)
            {
                Console.WriteLine("No file uploaded or file is empty");
                return BadRequest(new { success = false, message = "No file uploaded. Please select a CSV or Excel file." });
            }

            Console.WriteLine($"File name: {file.FileName}, Size: {file.Length}");

            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                {
                    return BadRequest(new { success = false, message = "Unable to determine your company. Please log in again." });
                }

                var company = await _context.Companies.FirstOrDefaultAsync(c => c.Id == companyId);
                if (company == null)
                {
                    Console.WriteLine("No company found in database");
                    return BadRequest(new { success = false, message = "No company found in the system. Please create a company first in the admin settings." });
                }

                Console.WriteLine($"Company found: {company.Id}");

                var leads = new List<LeadImportResult>();
                var extension = Path.GetExtension(file.FileName).ToLower();
                Console.WriteLine($"File extension: {extension}");

                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);
                    stream.Position = 0;
                    Console.WriteLine($"Stream length: {stream.Length}");

                    if (extension == ".csv")
                    {
                        leads = ParseCsv(stream, company.Id);
                    }
                    else if (extension == ".xlsx" || extension == ".xls")
                    {
                        leads = ParseExcel(stream, company.Id);
                    }
                    else
                    {
                        return BadRequest(new { success = false, message = $"Invalid file format '{extension}'. Only CSV (.csv) and Excel (.xlsx, .xls) files are supported." });
                    }
                }

                Console.WriteLine($"Parsed {leads.Count} leads");

                if (!leads.Any())
                {
                    return BadRequest(new { success = false, message = "No valid leads found in the file. Please ensure the file has a header row and at least one data row with a Company name." });
                }

                // Generate sequential lead numbers for imported leads
                var lastLead = await _context.Leads
                    .Where(l => !l.IsDeleted && l.LeadNumber != null)
                    .OrderByDescending(l => l.DateAdded)
                    .FirstOrDefaultAsync();
                
                int nextNumber = 1;
                if (lastLead != null && !string.IsNullOrEmpty(lastLead.LeadNumber))
                {
                    var numberPart = lastLead.LeadNumber.Replace("L-", "");
                    if (int.TryParse(numberPart, out int lastNumber))
                    {
                        nextNumber = lastNumber + 1;
                    }
                }
                
                // Assign sequential lead numbers to all imported leads
                foreach (var leadResult in leads)
                {
                    leadResult.Lead.LeadNumber = $"L-{nextNumber:D5}";
                    nextNumber++;
                }

                // Create ClientCompanies for unique company names
                var uniqueCompanyNames = leads
                    .Select(l => l.Lead.CompanyName)
                    .Where(name => !string.IsNullOrEmpty(name))
                    .Distinct()
                    .ToList();
                
                foreach (var companyName in uniqueCompanyNames)
                {
                    var existingClientCompany = await _context.ClientCompanies
                        .FirstOrDefaultAsync(cc => cc.CompName == companyName && cc.CompanyId == company.Id && !cc.IsDeleted);
                    
                    if (existingClientCompany == null)
                    {
                        var leadWithCompany = leads.First(l => l.Lead.CompanyName == companyName).Lead;
                        var clientCompany = new ClientCompany
                        {
                            CompanyId = company.Id,
                            CompName = companyName,
                            OwnerName = leadWithCompany.OwnerName,
                            Location = leadWithCompany.Zone
                        };
                        
                        _context.ClientCompanies.Add(clientCompany);
                    }
                }
                
                await _context.SaveChangesAsync();

                // Save leads to database first
                var leadsToAdd = leads.Select(l => l.Lead).ToList();
                await _context.Leads.AddRangeAsync(leadsToAdd);
                await _context.SaveChangesAsync();

                // Now save contacts with proper EntityType and EntityId
                var contactsToAdd = new List<ContactPerson>();
                for (int i = 0; i < leads.Count; i++)
                {
                    var leadResult = leads[i];
                    var lead = leadsToAdd[i];
                    
                    foreach (var contact in leadResult.Contacts)
                    {
                        contact.EntityType = CRM.Core.Enums.EntityType.Lead;
                        contact.EntityId = lead.Id;
                        contactsToAdd.Add(contact);
                    }
                }
                
                if (contactsToAdd.Any())
                {
                    await _context.ContactPersons.AddRangeAsync(contactsToAdd);
                    await _context.SaveChangesAsync();
                }

                // Save lead products
                var leadProductsToAdd = new List<LeadProduct>();
                for (int i = 0; i < leads.Count; i++)
                {
                    var leadResult = leads[i];
                    var lead = leadsToAdd[i];
                    
                    foreach (var product in leadResult.Products)
                    {
                        product.LeadId = lead.Id;
                        leadProductsToAdd.Add(product);
                    }
                }
                
                if (leadProductsToAdd.Any())
                {
                    await _context.LeadProducts.AddRangeAsync(leadProductsToAdd);
                    await _context.SaveChangesAsync();
                }

                Console.WriteLine("Leads saved successfully");
                return Json(new { success = true, message = $"{leadsToAdd.Count} lead(s) imported successfully", count = leadsToAdd.Count });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception importing leads: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"Inner exception: {ex.InnerException.Message}");
                }
                return StatusCode(500, new { success = false, message = "Error importing leads", error = ex.Message });
            }
        }

        // Import Won Leads (for Land & Expand view) - automatically sets LeadStatus to ClosedWon
        [HttpPost]
        [IgnoreAntiforgeryToken]
        [RoleAuthorize("Admin", "CMO", "CSO")]
        public async Task<IActionResult> ImportWonLeads()
        {
            Console.WriteLine("ImportWonLeads endpoint called");
            
            // Check if file exists in request
            var file = Request.Form.Files.FirstOrDefault();
            Console.WriteLine($"File from form: {file?.FileName ?? "null"}");
            
            if (file == null || file.Length == 0)
            {
                Console.WriteLine("No file uploaded or file is empty");
                return BadRequest(new { success = false, message = "No file uploaded. Please select a CSV or Excel file." });
            }

            Console.WriteLine($"File name: {file.FileName}, Size: {file.Length}");

            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                {
                    return BadRequest(new { success = false, message = "Unable to determine your company. Please log in again." });
                }

                var company = await _context.Companies.FirstOrDefaultAsync(c => c.Id == companyId);
                if (company == null)
                {
                    Console.WriteLine("No company found in database");
                    return BadRequest(new { success = false, message = "No company found in the system. Please create a company first in the admin settings." });
                }

                Console.WriteLine($"Company found: {company.Id}");

                var leads = new List<LeadImportResult>();
                var extension = Path.GetExtension(file.FileName).ToLower();
                Console.WriteLine($"File extension: {extension}");

                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);
                    stream.Position = 0;
                    Console.WriteLine($"Stream length: {stream.Length}");

                    if (extension == ".csv")
                    {
                        leads = ParseCsv(stream, company.Id);
                    }
                    else if (extension == ".xlsx" || extension == ".xls")
                    {
                        leads = ParseExcel(stream, company.Id);
                    }
                    else
                    {
                        return BadRequest(new { success = false, message = $"Invalid file format '{extension}'. Only CSV (.csv) and Excel (.xlsx, .xls) files are supported." });
                    }
                }

                Console.WriteLine($"Parsed {leads.Count} leads");

                if (!leads.Any())
                {
                    return BadRequest(new { success = false, message = "No valid leads found in the file. Please ensure the file has a header row and at least one data row with a Company name." });
                }

                // Generate sequential lead numbers and Land & Expand numbers for imported won leads
                var lastLead = await _context.Leads
                    .Where(l => !l.IsDeleted && l.LeadNumber != null)
                    .OrderByDescending(l => l.DateAdded)
                    .FirstOrDefaultAsync();
                
                var lastLandExpand = await _context.Leads
                    .Where(l => !l.IsDeleted && l.LandExpandNumber != null)
                    .OrderByDescending(l => l.DateAdded)
                    .FirstOrDefaultAsync();
                
                int nextLeadNumber = 1;
                if (lastLead != null && !string.IsNullOrEmpty(lastLead.LeadNumber))
                {
                    var numberPart = lastLead.LeadNumber.Replace("L-", "");
                    if (int.TryParse(numberPart, out int lastNumber))
                    {
                        nextLeadNumber = lastNumber + 1;
                    }
                }
                
                int nextLENumber = 1;
                if (lastLandExpand != null && !string.IsNullOrEmpty(lastLandExpand.LandExpandNumber))
                {
                    var numberPart = lastLandExpand.LandExpandNumber.Replace("LE-", "");
                    if (int.TryParse(numberPart, out int lastNumber))
                    {
                        nextLENumber = lastNumber + 1;
                    }
                }
                
                // Assign sequential lead numbers, LE numbers, and set as ClosedWon
                foreach (var leadResult in leads)
                {
                    leadResult.Lead.LeadNumber = $"L-{nextLeadNumber:D5}";
                    leadResult.Lead.LandExpandNumber = $"LE-{nextLENumber:D5}";
                    leadResult.Lead.LeadStatus = CRM.Core.Enums.LeadStatus.ClosedWon;
                    leadResult.Lead.IsClosed = true;
                    leadResult.Lead.ClosedStatus = "Win";
                    leadResult.Lead.ClosedDate = DateTime.UtcNow;
                    nextLeadNumber++;
                    nextLENumber++;
                }

                // Save leads to database
                var leadsToAdd = leads.Select(l => l.Lead).ToList();
                
                await _context.Leads.AddRangeAsync(leadsToAdd);
                await _context.SaveChangesAsync();

                // Now save contacts with proper EntityType and EntityId
                var contactsToAdd = new List<ContactPerson>();
                for (int i = 0; i < leads.Count; i++)
                {
                    var leadResult = leads[i];
                    var lead = leadsToAdd[i];
                    
                    foreach (var contact in leadResult.Contacts)
                    {
                        contact.EntityType = CRM.Core.Enums.EntityType.Lead;
                        contact.EntityId = lead.Id;
                        contactsToAdd.Add(contact);
                    }
                }
                
                if (contactsToAdd.Any())
                {
                    await _context.ContactPersons.AddRangeAsync(contactsToAdd);
                    await _context.SaveChangesAsync();
                }

                // Save lead products
                var leadProductsToAdd = new List<LeadProduct>();
                for (int i = 0; i < leads.Count; i++)
                {
                    var leadResult = leads[i];
                    var lead = leadsToAdd[i];
                    
                    foreach (var product in leadResult.Products)
                    {
                        product.LeadId = lead.Id;
                        leadProductsToAdd.Add(product);
                    }
                }
                
                if (leadProductsToAdd.Any())
                {
                    await _context.LeadProducts.AddRangeAsync(leadProductsToAdd);
                    await _context.SaveChangesAsync();
                }

                Console.WriteLine("Won leads saved successfully");
                return Json(new { success = true, message = $"{leadsToAdd.Count} won lead(s) imported successfully", count = leadsToAdd.Count });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception importing won leads: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"Inner exception: {ex.InnerException.Message}");
                }
                return StatusCode(500, new { success = false, message = "Error importing won leads", error = ex.Message });
            }
        }

        private List<LeadImportResult> ParseCsv(Stream stream, Guid companyId)
        {
            var leads = new List<LeadImportResult>();
            
            // Detect encoding - check for UTF-16 BOM
            stream.Position = 0;
            var bom = new byte[2];
            stream.Read(bom, 0, 2);
            stream.Position = 0;
            
            var encoding = System.Text.Encoding.UTF8;
            if (bom[0] == 0xFF && bom[1] == 0xFE)
            {
                encoding = System.Text.Encoding.Unicode; // UTF-16 LE
                Console.WriteLine("Detected UTF-16 LE encoding");
            }
            else if (bom[0] == 0xFE && bom[1] == 0xFF)
            {
                encoding = System.Text.Encoding.BigEndianUnicode; // UTF-16 BE
                Console.WriteLine("Detected UTF-16 BE encoding");
            }
            else
            {
                Console.WriteLine("Using UTF-8 encoding");
            }
            
            using (var reader = new StreamReader(stream, encoding))
            {
                var headerLine = reader.ReadLine();
                Console.WriteLine($"ParseCsv - Raw header line: '{headerLine}'");
                
                if (string.IsNullOrEmpty(headerLine)) 
                {
                    Console.WriteLine("ParseCsv - Header line is empty");
                    return leads;
                }

                var headers = ParseCsvLine(headerLine).Select(h => h.Trim().Trim('"').ToLower()).ToArray();
                Console.WriteLine($"ParseCsv - Parsed headers ({headers.Length}): [{string.Join("], [", headers)}]");

                int lineNumber = 1;
                while (!reader.EndOfStream)
                {
                    var line = reader.ReadLine();
                    lineNumber++;
                    
                    if (string.IsNullOrEmpty(line))
                    {
                        Console.WriteLine($"ParseCsv - Line {lineNumber} is empty, skipping");
                        continue;
                    }

                    Console.WriteLine($"ParseCsv - Line {lineNumber}: '{line}'");
                    var values = ParseCsvLine(line).Select(v => v.Trim().Trim('"')).ToArray();
                    Console.WriteLine($"ParseCsv - Parsed values ({values.Length}): [{string.Join("], [", values)}]");
                    
                    var lead = MapLeadFromRow(headers, values, companyId);
                    if (lead != null)
                    {
                        Console.WriteLine($"ParseCsv - Line {lineNumber} produced a valid lead");
                        leads.Add(lead);
                    }
                    else
                    {
                        Console.WriteLine($"ParseCsv - Line {lineNumber} did NOT produce a valid lead");
                    }
                }
                
                Console.WriteLine($"ParseCsv - Total leads parsed: {leads.Count}");
            }
            return leads;
        }

        private string[] ParseCsvLine(string line)
        {
            // Check if this is a tab-delimited file by counting tabs vs commas
            // Tab-delimited files typically have many more tabs than commas
            int tabCount = line.Count(c => c == '\t');
            int commaCount = line.Count(c => c == ',');
            
            if (tabCount > 0 && tabCount > commaCount)
            {
                // Tab-delimited file - split by tabs and clean quotes
                return line.Split('\t')
                    .Select(v => v.Trim().Trim('"'))
                    .ToArray();
            }
            
            // CSV file - parse with quote handling
            var values = new List<string>();
            var currentValue = new System.Text.StringBuilder();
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

        private List<LeadImportResult> ParseExcel(Stream stream, Guid companyId)
        {
            var leads = new List<LeadImportResult>();
            
            using (var package = new OfficeOpenXml.ExcelPackage(stream))
            {
                var worksheet = package.Workbook.Worksheets[0];
                var rowCount = worksheet.Dimension?.Rows ?? 0;
                var colCount = worksheet.Dimension?.Columns ?? 0;

                if (rowCount < 2) return leads;

                // Read headers from first row
                var headers = new string[colCount];
                for (int col = 1; col <= colCount; col++)
                {
                    headers[col - 1] = worksheet.Cells[1, col].Value?.ToString()?.Trim().ToLower() ?? "";
                }

                // Read data rows
                for (int row = 2; row <= rowCount; row++)
                {
                    var values = new string[colCount];
                    for (int col = 1; col <= colCount; col++)
                    {
                        values[col - 1] = worksheet.Cells[row, col].Value?.ToString()?.Trim() ?? "";
                    }

                    var lead = MapLeadFromRow(headers, values, companyId);
                    if (lead != null) leads.Add(lead);
                }
            }

            return leads;
        }

        private class LeadImportResult
        {
            public Lead Lead { get; set; }
            public List<ContactPerson> Contacts { get; set; } = new List<ContactPerson>();
            public List<LeadProduct> Products { get; set; } = new List<LeadProduct>();
        }

        private LeadImportResult? MapLeadFromRow(string[] headers, string[] values, Guid companyId)
        {
            if (values.Length != headers.Length) return null;

            var lead = new Lead { CompanyId = companyId };
            var contactNames = new List<string>();
            var contactDesignations = new List<string>();
            var contactEmails = new List<string>();
            var contactPhones = new List<string>();
            var productName = "";
            var productCode = "";
            Guid? productId = null;

            Console.WriteLine($"MapLeadFromRow - Headers: {string.Join(", ", headers)}");
            Console.WriteLine($"MapLeadFromRow - Values: {string.Join(", ", values)}");

            for (int i = 0; i < headers.Length; i++)
            {
                var header = headers[i];
                var value = values[i];

                switch (header)
                {
                    case "company name":
                    case "companyname":
                    case "company":
                    case "company_name":
                        lead.CompanyName = value;
                        Console.WriteLine($"Set CompanyName to: {value}");
                        break;
                    case "employee":
                    case "how_many_employees_do_you_have?":
                    case "__how_many_employees_do_you_have?":
                        // Handle different employee formats
                        if (value.Contains("100-500") || value.Contains("100_500"))
                        {
                            lead.Employee = "100-500";
                        }
                        else if (value.Contains("less_than_100") || value.Contains("< 100") || value.Contains("<100"))
                        {
                            lead.Employee = "Less than 100";
                        }
                        else if (value.Contains("less_than_50") || value.Contains("< 50") || value.Contains("<50"))
                        {
                            lead.Employee = "Less than 50";
                        }
                        else if (!string.IsNullOrEmpty(value))
                        {
                            // Store as-is if it's a number or other format
                            lead.Employee = value;
                        }
                        break;
                    case "template name":
                    case "templatename":
                    case "template":
                        // Try to find pipeline by name
                        var pipeline = _context.Pipelines.FirstOrDefault(p => p.Name.ToLower() == value.ToLower() && !p.IsDeleted);
                        if (pipeline != null)
                        {
                            lead.PipelineId = pipeline.Id;
                        }
                        break;
                    case "zone":
                    case "location":
                    case "city":
                        lead.Zone = value;
                        break;
                    case "area":
                        lead.Area = value;
                        break;
                    case "productname":
                    case "product name":
                    case "product":
                        productName = value;
                        // Try to find product by name
                        var product = _context.Products.FirstOrDefault(p => p.ProductName.ToLower() == value.ToLower() && !p.IsDeleted);
                        if (product != null)
                        {
                            productId = product.Id;
                            productCode = product.ProductCode;
                        }
                        break;
                    case "productcode":
                    case "product code":
                        productCode = value;
                        // Try to find product by code if not already found
                        if (!productId.HasValue)
                        {
                            var productByCode = _context.Products.FirstOrDefault(p => p.ProductCode.ToLower() == value.ToLower() && !p.IsDeleted);
                            if (productByCode != null)
                            {
                                productId = productByCode.Id;
                                productName = productByCode.ProductName;
                            }
                        }
                        break;
                    case "leadsource":
                    case "lead source":
                    case "source":
                        lead.LeadSource = value;
                        break;
                    case "campaignname":
                    case "campaign name":
                    case "campaign":
                    case "campaign_name":
                        lead.CampaignName = value;
                        break;
                    case "demonstration":
                    case "how_would_you_like_the_demonstration?":
                        // Handle different demonstration formats
                        if (value.Contains("online_demonstration") || value.ToLower().Contains("online") || value.ToLower().Contains("via_meeting"))
                        {
                            lead.Demonstration = "Online";
                        }
                        else if (value.Contains("physical_demonstration") || value.ToLower().Contains("physical") || value.ToLower().Contains("in_person"))
                        {
                            lead.Demonstration = "Physical";
                        }
                        else
                        {
                            lead.Demonstration = value;
                        }
                        break;
                    case "startdate":
                    case "start date":
                    case "start_date":
                        if (!string.IsNullOrEmpty(value))
                        {
                            // Try multiple date formats
                            DateTime parsedDate;
                            if (DateTime.TryParseExact(value, new[] { "dd-MMM-yyyy", "dd-MM-yyyy", "dd/MM/yyyy", "yyyy-MM-dd", "MM/dd/yyyy" }, 
                                System.Globalization.CultureInfo.InvariantCulture, 
                                System.Globalization.DateTimeStyles.None, out parsedDate))
                            {
                                lead.StartDate = parsedDate;
                            }
                            else if (DateTime.TryParse(value, out parsedDate))
                            {
                                lead.StartDate = parsedDate;
                            }
                        }
                        break;
                    case "enddate":
                    case "end date":
                    case "end_date":
                        if (!string.IsNullOrEmpty(value))
                        {
                            // Try multiple date formats
                            DateTime parsedDate;
                            if (DateTime.TryParseExact(value, new[] { "dd-MMM-yyyy", "dd-MM-yyyy", "dd/MM/yyyy", "yyyy-MM-dd", "MM/dd/yyyy" }, 
                                System.Globalization.CultureInfo.InvariantCulture, 
                                System.Globalization.DateTimeStyles.None, out parsedDate))
                            {
                                lead.EndDate = parsedDate;
                            }
                            else if (DateTime.TryParse(value, out parsedDate))
                            {
                                lead.EndDate = parsedDate;
                            }
                        }
                        break;
                    case "contactname":
                    case "contact name":
                    case "contactpersonname":
                    case "contact person name":
                    case "contact person":
                    case "full_name":
                        // Split by semicolon or comma for multiple contacts
                        contactNames = value.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(n => n.Trim()).Where(n => !string.IsNullOrEmpty(n)).ToList();
                        break;
                    case "contactdesignation":
                    case "contact designation":
                    case "designation":
                    case "job_title":
                        contactDesignations = value.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(d => d.Trim()).ToList();
                        break;
                    case "contactemail":
                    case "contact email":
                    case "email":
                        contactEmails = value.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(e => e.Trim()).ToList();
                        break;
                    case "contactphone":
                    case "contact phone":
                    case "phone":
                    case "phone_number":
                        // Clean phone numbers - remove "p:" prefix if present
                        var cleanedPhones = value.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(p => p.Trim())
                            .Select(p => p.StartsWith("p:") ? p.Substring(2).Trim() : p)
                            .Where(p => !string.IsNullOrEmpty(p))
                            .ToList();
                        contactPhones = cleanedPhones;
                        break;
                    case "leadassigned":
                    case "lead assigned":
                        lead.LeadAssigned = value;
                        var importAssignedUser = _context.Users.FirstOrDefault(u =>
                            u.CompanyId == companyId && !u.IsDeleted &&
                            (u.FullName == value || u.ContactEmail == value));
                        if (importAssignedUser != null)
                            lead.LeadAssignedUserId = importAssignedUser.Id;
                        break;
                    case "amount":
                        if (decimal.TryParse(value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var amount))
                            lead.Amount = amount;
                        break;
                    case "leadstatus":
                    case "lead status":
                        if (int.TryParse(value, out var leadStatus))
                            lead.LeadStatus = (CRM.Core.Enums.LeadStatus)leadStatus;
                        break;
                    case "followup":
                    case "follow up":
                        lead.FollowUp = value.ToLower() == "yes" || value.ToLower() == "true" || value == "1";
                        break;
                    default:
                        // Ignore unknown columns - they will be skipped
                        break;
                }
            }

            // Validate required fields
            if (string.IsNullOrEmpty(lead.CompanyName))
            {
                Console.WriteLine($"MapLeadFromRow - Returning null because CompanyName is empty");
                return null;
            }

            Console.WriteLine($"MapLeadFromRow - Valid lead found with CompanyName: {lead.CompanyName}");

            // Build ContactPersons list from the parsed data
            var contacts = new List<ContactPerson>();
            if (contactNames.Any())
            {
                for (int i = 0; i < contactNames.Count; i++)
                {
                    var contactPerson = new ContactPerson
                    {
                        Name = contactNames[i],
                        Designation = i < contactDesignations.Count ? contactDesignations[i] : null,
                        Email = i < contactEmails.Count ? contactEmails[i] : null,
                        Phone = i < contactPhones.Count ? contactPhones[i] : null
                    };
                    contacts.Add(contactPerson);
                }
            }

            // Build LeadProducts list
            var products = new List<LeadProduct>();
            if (productId.HasValue)
            {
                products.Add(new LeadProduct
                {
                    ProductId = productId.Value,
                    ProductName = productName,
                    ProductCode = productCode
                });
            }

            return new LeadImportResult { Lead = lead, Contacts = contacts, Products = products };
        }

        // Helper method to save files
        private async Task<string> SaveFileAsync(IFormFile file, string folder)
        {
            var uploadsFolder = Path.Combine(_environment.WebRootPath, "uploads", folder);
            Directory.CreateDirectory(uploadsFolder);

            var originalName = Path.GetFileNameWithoutExtension(file.FileName);
            var extension = Path.GetExtension(file.FileName);
            var uniqueFileName = $"{originalName}{extension}";
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(fileStream);
            }

            return $"~/uploads/{folder}/{uniqueFileName}";
        }

        // POST: Lead/ShareLead - Assign lead to another user
        [HttpPost]
        public async Task<IActionResult> ShareLead([FromBody] ShareLeadDto dto)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(dto.LeadId);
                
                if (lead == null)
                {
                    return Json(new { success = false, message = "Lead not found" });
                }

                // Get current user ID from claims
                var currentUserIdClaim = User.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var currentUserNameClaim = User.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.Name)?.Value;
                
                if (string.IsNullOrEmpty(currentUserIdClaim) || !Guid.TryParse(currentUserIdClaim, out Guid currentUserId))
                {
                    return Json(new { success = false, message = "Unable to identify current user" });
                }

                // Update the lead assignment
                lead.LeadAssigned = dto.AssignedToUserName;
                lead.LeadAssignedUserId = dto.AssignedToUserId;
                lead.DateUpdated = DateTime.UtcNow;

                await _leadRepository.UpdateAsync(lead);

                // Create lead share record
                var leadShare = new LeadShare
                {
                    LeadId = dto.LeadId,
                    SharedByUserId = currentUserId,
                    SharedByUserName = currentUserNameClaim ?? "Unknown",
                    SharedWithUserId = dto.AssignedToUserId,
                    SharedWithUserName = dto.AssignedToUserName,
                    SharedDate = DateTime.UtcNow,
                    Note = dto.Note,
                    CompanyId = lead.CompanyId,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    IsActive = true,
                    IsDeleted = false
                };

                _context.LeadShares.Add(leadShare);
                await _context.SaveChangesAsync();

                // Create notification for the assigned user
                var notification = new Notification
                {
                    UserId = dto.AssignedToUserId,
                    Title = "Lead Shared With You",
                    Message = $"{currentUserNameClaim ?? "Someone"} has shared a lead with you: {lead.CompanyName}",
                    Type = "LeadShare",
                    RelatedEntityId = dto.LeadId,
                    ActionUrl = $"/Lead/Pipeline/{dto.LeadId}",
                    IsRead = false,
                    CompanyId = lead.CompanyId,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    IsActive = true,
                    IsDeleted = false
                };

                _context.Notifications.Add(notification);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = $"Lead successfully assigned to {dto.AssignedToUserName}" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error sharing lead", error = ex.Message });
            }
        }

        // GET: Lead/GetLeadShareHistory - Get assignment history for a lead
        [HttpGet]
        public async Task<IActionResult> GetLeadShareHistory(Guid leadId)
        {
            try
            {
                var history = await _context.LeadShares
                    .Where(ls => ls.LeadId == leadId && !ls.IsDeleted)
                    .OrderByDescending(ls => ls.SharedDate)
                    .Select(ls => new
                    {
                        ls.Id,
                        ls.SharedByUserName,
                        ls.SharedWithUserName,
                        ls.SharedDate,
                        ls.Note
                    })
                    .ToListAsync();

                return Json(new { success = true, history });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error loading history", error = ex.Message });
            }
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        // --- Activity Actions (Moved from PipelineController) ---

        // GET: Lead/Location
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> Location(Guid leadId)
        {
            ViewBag.LeadId = leadId;
            var lead = await _context.Leads.FindAsync(leadId);
            ViewBag.CompanyId = lead?.CompanyId;
            ViewBag.StageName = await GetLeadStageNameAsync(leadId);
            ViewBag.Employees = await GetCompanyUsersAsync(lead?.CompanyId);
            return PartialView("Location", new Location { LeadId = leadId });
        }

        // GET: Lead/Meeting
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> Meeting(Guid leadId)
        {
            ViewBag.LeadId = leadId;
            var lead = await _context.Leads.FindAsync(leadId);
            ViewBag.CompanyId = lead?.CompanyId;
            ViewBag.StageName = await GetLeadStageNameAsync(leadId);
            ViewBag.Employees = await GetCompanyUsersAsync(lead?.CompanyId);
            return PartialView("Meeting", new Meeting { LeadId = leadId });
        }

        // GET: Lead/Email
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> Email(Guid leadId, Guid? activityId = null, Guid? id = null)
        {
            // Supports both /Lead/Email?leadId=... and /Lead/Email/{id} conventional routing.
            if (leadId == Guid.Empty && id.HasValue)
            {
                leadId = id.Value;
            }

            ViewBag.LeadId = leadId;
            var lead = await _context.Leads.FindAsync(leadId);
            ViewBag.CompanyId = lead?.CompanyId;
            ViewBag.StageName = await GetLeadStageNameAsync(leadId);
            ViewBag.Employees = await GetCompanyUsersAsync(lead?.CompanyId);
            ViewBag.MailCraftEmailListId = _config.GetValue<int?>("MailCraft:EmailListId");
            ViewBag.CurrentUserId = GetCurrentUserId()?.ToString();

            EmailActivity model;
            if (activityId.HasValue)
            {
                model = await _context.EmailActivities.FindAsync(activityId.Value) ?? new EmailActivity { LeadId = leadId, Id = Guid.Empty };
            }
            else
            {
                model = new EmailActivity { LeadId = leadId, Id = Guid.Empty };
            }

            // Pipeline loads activities via fetch() with X-Requested-With header; return a true partial for modal injection.
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return PartialView("Email", model);
            }

            // Full page view (same composer)
            return View("EmailPage", model);
        }

        // GET: Lead/NewTask
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> NewTask(Guid leadId)
        {
            ViewBag.LeadId = leadId;
            var lead = await _context.Leads.FindAsync(leadId);
            ViewBag.CompanyId = lead?.CompanyId;
            ViewBag.StageName = await GetLeadStageNameAsync(leadId);
            ViewBag.Employees = await GetCompanyUsersAsync(lead?.CompanyId);
            return PartialView("NewTask", new NewTask { LeadId = leadId });
        }

        // GET: Lead/Recurrence
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public IActionResult Recurrence(Guid leadId)
        {
            ViewBag.LeadId = leadId;
            return PartialView("Recurrence");
        }

        // API: GET /Lead/GetCompanyEmployees?companyId=
        // Remove the explicit route string from HttpGet
[HttpGet] 
[ProducesResponseType(StatusCodes.Status200OK)]
public async Task<IActionResult> GetCompanyEmployees(Guid? companyId) // Make it nullable
{
    if (companyId == null || companyId == Guid.Empty)
    {
        return Json(new { success = false, message = "Invalid Company ID" });
    }

    try
    {
        var users = await _context.Users
            .Where(u => u.CompanyId == companyId && u.IsActive && !u.IsDeleted)
            .OrderBy(u => u.FullName)
            // Explicitly naming them to ensure predictability
            .Select(u => new { 
                id = u.Id, 
                fullName = u.FullName, 
                email = u.ContactEmail 
            })
            .ToListAsync();
            
        return Json(new { success = true, users });
    }
    catch (Exception ex)
    {
        return Json(new { success = false, message = ex.Message });
    }
}

        // API: GET /Lead/GetLeadContactPersons?leadId=
        [HttpGet]
        public async Task<IActionResult> GetLeadContactPersons(Guid leadId)
        {
            try
            {
                var lead = await _context.Leads
                    .Where(l => l.Id == leadId && !l.IsDeleted)
                    .FirstOrDefaultAsync();

                if (lead == null)
                {
                    return Json(new { success = false, message = "Lead not found" });
                }

                var contactPersons = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Lead 
                              && cp.EntityId == leadId 
                              && cp.IsActive 
                              && !cp.IsDeleted)
                    .OrderBy(cp => cp.Name)
                    .Select(cp => new { 
                        id = cp.Id, 
                        name = cp.Name, 
                        designation = cp.Designation,
                        email = cp.Email,
                        phone = cp.Phone
                    })
                    .ToListAsync();

                return Json(new { success = true, contactPersons });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // API: GET /Lead/GetActivityParticipants?type=Meeting|Task|Location|Email&id={guid}
        [HttpGet("GetActivityParticipants")]
[ProducesResponseType(StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetActivityParticipants(string type, Guid id)
        {
            try
            {
                var participants = await _context.ActivityParticipants
                    .Where(p => p.ActivityId == id && p.ActivityType == type && !p.IsDeleted)
                    .OrderBy(p => p.UserFullName)
                    .Select(p => new { userId = p.UserId, fullName = p.UserFullName })
                    .ToListAsync();
                return Json(new { success = true, participants });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // POST: Lead/SaveLocation
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveLocation(Location model, List<Guid> selectedTags, List<Guid>? participantIds)
        {
            try
            {
                var lead = await _context.Leads.FindAsync(model.LeadId);
                if (lead == null)
                {
                    TempData["Error"] = "Lead not found.";
                    return RedirectToAction("Pipeline", "Lead", new { id = model.LeadId });
                }

                model.Id = Guid.NewGuid();
                model.CompanyId = lead.CompanyId;
                model.DateAdded = DateTime.UtcNow;
                model.DateUpdated = DateTime.UtcNow;
                model.IsDeleted = false;
                model.IsActive = true;
                model.CreatedByUserId = GetCurrentUserId()?.ToString();
                model.UpdatedByUserId = GetCurrentUserId()?.ToString();
                
                // Ensure StartDate and EndDate are set and stored in Dhaka time (matching NewTask behavior)
                // The form sends EndDate in Dhaka time (UTC+6), treat it as unspecified and store as-is
                var dhakaTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Bangladesh Standard Time");
                if (model.StartDate == null || model.StartDate == default(DateTime))
                {
                    // Default to today in Dhaka timezone
                    model.StartDate = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, dhakaTimeZone);
                }
                else
                {
                    // Ensure the date is treated as Dhaka local time (not UTC)
                    model.StartDate = DateTime.SpecifyKind(model.StartDate.Value, DateTimeKind.Unspecified);
                }
                
                if (model.EndDate.HasValue)
                {
                    // Ensure the date is treated as Dhaka local time (not UTC)
                    model.EndDate = DateTime.SpecifyKind(model.EndDate.Value, DateTimeKind.Unspecified);
                }

                if (selectedTags != null && selectedTags.Any())
                    model.Tags = await _context.Tags.Where(t => selectedTags.Contains(t.Id)).ToListAsync();

                model.StageName = await GetLeadStageNameAsync(model.LeadId);
                _context.Locations.Add(model);

                // Save participants
                await SaveActivityParticipantsAsync(model.Id, "Location", participantIds, lead.CompanyId);

                if (model.IsReminderSet && model.ReminderTime.HasValue)
                    await CreateReminderNotification(model.LeadId, "Site Visit Reminder", $"Reminder for site visit: {model.LocationName}", model.ReminderTime, model.Id, "Location");

                await _context.SaveChangesAsync();

                // Notify admin + SDR + participants
                await CreateActivityNotificationsAsync(model.Id, "Location", model.LocationName ?? "Site Visit", model.LeadId, participantIds, lead.CompanyId);

                TempData["Success"] = "Location activity saved successfully.";
                return RedirectToAction("Pipeline", "Lead", new { id = model.LeadId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Failed to save Location activity: " + ex.Message;
                return RedirectToAction("Pipeline", "Lead", new { id = model.LeadId });
            }
        }

        // POST: Lead/SaveMeeting
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveMeeting(Meeting model, List<Guid> selectedTags, List<Guid>? participantIds)
        {
            try
            {
                var lead = await _context.Leads.FindAsync(model.LeadId);
                if (lead == null)
                {
                    TempData["Error"] = "Lead not found.";
                    return RedirectToAction("Pipeline", "Lead", new { id = model.LeadId });
                }

                model.Id = Guid.NewGuid();
                model.CompanyId = lead.CompanyId;
                model.DateAdded = DateTime.UtcNow;
                model.DateUpdated = DateTime.UtcNow;
                model.IsDeleted = false;
                model.IsActive = true;
                model.CreatedByUserId = GetCurrentUserId()?.ToString();
                model.UpdatedByUserId = GetCurrentUserId()?.ToString();
                
                // Ensure Subject has a value
                if (string.IsNullOrWhiteSpace(model.Subject))
                {
                    model.Subject = "Meeting";
                }
                
                // Ensure MeetingDate is set and stored in Dhaka time (matching NewTask behavior)
                // The form sends date in Dhaka time (UTC+6), treat it as unspecified and store as-is
                if (model.MeetingDate == default(DateTime))
                {
                    // Default to today in Dhaka timezone
                    var dhakaTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Bangladesh Standard Time");
                    model.MeetingDate = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, dhakaTimeZone);
                }
                else
                {
                    // Ensure the date is treated as Dhaka local time (not UTC)
                    // The form sends "YYYY-MM-DDTHH:mm" which gets parsed as Unspecified
                    // We want to keep it as-is (Dhaka local time) for filtering to work correctly
                    model.MeetingDate = DateTime.SpecifyKind(model.MeetingDate, DateTimeKind.Unspecified);
                }

                if (selectedTags != null && selectedTags.Any())
                    model.Tags = await _context.Tags.Where(t => selectedTags.Contains(t.Id)).ToListAsync();

                model.StageName = await GetLeadStageNameAsync(model.LeadId);
                _context.Meetings.Add(model);

                // Save participants
                await SaveActivityParticipantsAsync(model.Id, "Meeting", participantIds, lead.CompanyId);

                if (model.IsReminderSet && model.ReminderTime.HasValue)
                    await CreateReminderNotification(model.LeadId, "Meeting Reminder", $"Reminder for meeting: {model.Subject}", model.ReminderTime, model.Id, "Meeting");

                await _context.SaveChangesAsync();

                // Notify admin + SDR + participants
                await CreateActivityNotificationsAsync(model.Id, "Meeting", model.Subject ?? "Meeting", model.LeadId, participantIds, lead.CompanyId);

                TempData["Success"] = "Meeting activity saved successfully.";
                return RedirectToAction("Pipeline", "Lead", new { id = model.LeadId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Failed to save Meeting activity: " + ex.Message;
                return RedirectToAction("Pipeline", "Lead", new { id = model.LeadId });
            }
        }

        // GET: Lead/Call
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> Call(Guid leadId)
        {
            ViewBag.LeadId = leadId;
            var lead = await _context.Leads.FindAsync(leadId);
            ViewBag.CompanyId = lead?.CompanyId;
            ViewBag.StageName = await GetLeadStageNameAsync(leadId);
            ViewBag.Employees = await GetCompanyUsersAsync(lead?.CompanyId);
            return PartialView("Call", new Call { LeadId = leadId });
        }

        // POST: Lead/SaveCall
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveCall(Call model, List<Guid> selectedTags, List<Guid>? participantIds)
        {
            try
            {
                var lead = await _context.Leads.FindAsync(model.LeadId);
                if (lead == null)
                {
                    TempData["Error"] = "Lead not found.";
                    return RedirectToAction("Pipeline", "Lead", new { id = model.LeadId });
                }

                model.Id = Guid.NewGuid();
                model.CompanyId = lead.CompanyId;
                model.DateAdded = DateTime.UtcNow;
                model.DateUpdated = DateTime.UtcNow;
                model.IsDeleted = false;
                model.IsActive = true;
                model.CreatedByUserId = GetCurrentUserId()?.ToString();
                model.UpdatedByUserId = GetCurrentUserId()?.ToString();
                
                // Ensure Subject has a value
                if (string.IsNullOrWhiteSpace(model.Subject))
                {
                    model.Subject = "Call";
                }
                
                // Ensure CallDate is set and stored in Dhaka time (matching NewTask behavior)
                // The form sends date in Dhaka time (UTC+6), treat it as unspecified and store as-is
                if (model.CallDate == default(DateTime))
                {
                    // Default to today in Dhaka timezone
                    var dhakaTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Bangladesh Standard Time");
                    model.CallDate = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, dhakaTimeZone);
                }
                else
                {
                    // Ensure the date is treated as Dhaka local time (not UTC)
                    // The form sends "YYYY-MM-DDTHH:mm" which gets parsed as Unspecified
                    // We want to keep it as-is (Dhaka local time) for filtering to work correctly
                    model.CallDate = DateTime.SpecifyKind(model.CallDate, DateTimeKind.Unspecified);
                }

                if (selectedTags != null && selectedTags.Any())
                    model.Tags = await _context.Tags.Where(t => selectedTags.Contains(t.Id)).ToListAsync();

                model.StageName = await GetLeadStageNameAsync(model.LeadId);
                _context.Calls.Add(model);

                // Save participants
                await SaveActivityParticipantsAsync(model.Id, "Call", participantIds, lead.CompanyId);

                if (model.IsReminderSet && model.ReminderTime.HasValue)
                    await CreateReminderNotification(model.LeadId, "Call Reminder", $"Reminder for call: {model.Subject}", model.ReminderTime, model.Id, "Call");

                await _context.SaveChangesAsync();

                // Notify admin + SDR + participants
                await CreateActivityNotificationsAsync(model.Id, "Call", model.Subject ?? "Call", model.LeadId, participantIds, lead.CompanyId);

                TempData["Success"] = "Call activity saved successfully.";
                return RedirectToAction("Pipeline", "Lead", new { id = model.LeadId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Failed to save Call activity: " + ex.Message;
                return RedirectToAction("Pipeline", "Lead", new { id = model.LeadId });
            }
        }

        // POST: Lead/SaveEmail
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEmail(EmailActivity model, List<Guid>? participantIds)
        {
            try
            {
                Console.WriteLine($"=== SaveEmail STARTED for LeadId: {model.LeadId}, Id: {model.Id} ===");
                var lead = await _context.Leads.FindAsync(model.LeadId);
                if (lead == null)
                {
                    Console.WriteLine("=== SaveEmail: Lead not found ===");
                    return Json(new { success = false, message = "Lead not found." });
                }

                bool isNew = model.Id == Guid.Empty;
                Console.WriteLine($"=== SaveEmail: isNew = {isNew} ===");

                EmailActivity entity;
                if (isNew)
                {
                    entity = new EmailActivity
                    {
                        Id = Guid.NewGuid(),
                        LeadId = model.LeadId,
                        DateAdded = DateTime.UtcNow,
                        CreatedByUserId = GetCurrentUserId()?.ToString(),
                        IsActive = true,
                        IsDeleted = false,
                    };
                    _context.EmailActivities.Add(entity);
                    Console.WriteLine($"=== SaveEmail: Adding new entity with Id {entity.Id} ===");
                }
                else
                {
                    entity = await _context.EmailActivities.FindAsync(model.Id);
                    if (entity == null)
                    {
                        // It was treated as an update but doesn't exist. Add it.
                        entity = new EmailActivity { Id = model.Id, LeadId = model.LeadId, DateAdded = DateTime.UtcNow, CreatedByUserId = GetCurrentUserId()?.ToString(), IsActive = true, IsDeleted = false };
                        _context.EmailActivities.Add(entity);
                    }
                    if (entity.LeadId == Guid.Empty) entity.LeadId = model.LeadId;
                }

                // Apply submitted fields onto the tracked entity
                entity.Subject = model.Subject;
                entity.BodyHtml = model.BodyHtml;
                entity.Recipients = model.Recipients;
                entity.CcRecipients = model.CcRecipients;
                entity.CompanyId = lead.CompanyId;
                entity.DateUpdated = DateTime.UtcNow;
                entity.UpdatedByUserId = GetCurrentUserId()?.ToString();
                entity.StageName = await GetLeadStageNameAsync(model.LeadId);

                // Save participants
                await SaveActivityParticipantsAsync(entity.Id, "Email", participantIds, lead.CompanyId);

                await _context.SaveChangesAsync();
                Console.WriteLine($"=== SaveEmail: SaveChangesAsync completed ===");

                // Attempt email send via MailCraft or SMTP
                try
                {
                    if (!string.IsNullOrWhiteSpace(entity.Recipients))
                    {
                        var sendResult = await _emailService.SendEmailAsync(
                            entity.Recipients,
                            entity.Subject ?? "(No Subject)",
                            entity.BodyHtml ?? "",
                            entity.CcRecipients,
                            GetCurrentUserId(),
                            lead.CompanyId
                        );

                        // Store MailCraft campaign ID if email was sent via MailCraft
                        if (sendResult.UsedMailCraft && !string.IsNullOrEmpty(sendResult.MailCraftCampaignId))
                        {
                            entity.MailCraftCampaignId = sendResult.MailCraftCampaignId;
                            await _context.SaveChangesAsync();
                            _logger.LogInformation("Stored MailCraft campaign ID {CampaignId} for email activity {ActivityId}", 
                                sendResult.MailCraftCampaignId, entity.Id);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Email send failed for email activity {Id} — activity was saved.", entity.Id);
                }

                // Notify admin + SDR + participants
                await CreateActivityNotificationsAsync(entity.Id, "Email", entity.Subject ?? "Email", entity.LeadId, participantIds, lead.CompanyId);

                return Json(new { success = true, activityId = entity.Id, message = isNew ? "Email sent successfully!" : "Email updated successfully!" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving email activity");
                return Json(new { success = false, message = "Failed to save email activity: " + ex.Message });
            }
        }

        // POST: Lead/SaveNewTask
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveNewTask(NewTask model, List<Guid> selectedTags, List<Guid>? participantIds)
        {
            try
            {
                var lead = await _context.Leads.FindAsync(model.LeadId);
                if (lead == null)
                {
                    TempData["Error"] = "Lead not found.";
                    return RedirectToAction("Pipeline", "Lead", new { id = model.LeadId });
                }

                model.Id = Guid.NewGuid();
                model.CompanyId = lead.CompanyId;
                model.DateAdded = DateTime.UtcNow;
                model.DateUpdated = DateTime.UtcNow;
                model.StartDate = DateTime.UtcNow;
                model.IsDeleted = false;
                model.IsActive = true;
                model.CreatedByUserId = GetCurrentUserId()?.ToString();
                model.UpdatedByUserId = GetCurrentUserId()?.ToString();

                if (selectedTags != null && selectedTags.Any())
                    model.Tags = await _context.Tags.Where(t => selectedTags.Contains(t.Id)).ToListAsync();

                model.StageName = await GetLeadStageNameAsync(model.LeadId);
                _context.Tasks.Add(model);

                // Save participants
                await SaveActivityParticipantsAsync(model.Id, "Task", participantIds, lead.CompanyId);

                if (model.IsReminderSet && model.ReminderTime.HasValue)
                    await CreateReminderNotification(model.LeadId, "Task Reminder", $"Reminder for task: {model.TaskName ?? model.Subject}", model.ReminderTime, model.Id, "Task");

                await _context.SaveChangesAsync();

                // Notify admin + SDR + participants
                await CreateActivityNotificationsAsync(model.Id, "Task", model.Subject ?? model.TaskName ?? "Task", model.LeadId, participantIds, lead.CompanyId);

                TempData["Success"] = "Task activity saved successfully.";
                return RedirectToAction("Pipeline", "Lead", new { id = model.LeadId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Failed to save Task activity: " + ex.Message;
                return RedirectToAction("Pipeline", "Lead", new { id = model.LeadId });
            }
        }

        // API: POST /Lead/ConvertDealToAccount/5
        [HttpPost]
        public async Task<IActionResult> ConvertDealToAccount(Guid id)
        {
            try
            {
                var lead = await _context.Leads
                    .Include(l => l.LeadProducts)
                    .FirstOrDefaultAsync(l => l.Id == id);
                    
                if (lead == null)
                {
                    return NotFound(new { success = false, message = "Lead not found" });
                }

                // Note: Removed status check - checkbox only shows for Negotiation status in UI
                // if (lead.LeadStatus != CRM.Core.Enums.LeadStatus.Negotiation)
                // {
                //     return BadRequest(new { success = false, message = "Only leads with Negotiation status can be converted to accounts" });
                // }

                lead.DateUpdated = DateTime.UtcNow;

                // Get product information from LeadProducts if available, otherwise use Lead fields
                string productName = lead.ProductName;
                string productCode = lead.ProductCode;
                Guid? productId = null;
                
                Console.WriteLine($"Lead ProductName: {lead.ProductName}, ProductCode: {lead.ProductCode}");
                Console.WriteLine($"LeadProducts count: {lead.LeadProducts?.Count ?? 0}");
                
                if (lead.LeadProducts != null && lead.LeadProducts.Any())
                {
                    var firstProduct = lead.LeadProducts.First();
                    productName = firstProduct.ProductName;
                    productCode = firstProduct.ProductCode;
                    productId = firstProduct.ProductId;
                    Console.WriteLine($"Using LeadProduct - Name: {productName}, Code: {productCode}, Id: {productId}");
                }
                else if (!string.IsNullOrEmpty(lead.ProductCode))
                {
                    // Try to find product by code
                    var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductCode == lead.ProductCode);
                    if (product != null)
                    {
                        productId = product.Id;
                        productName = product.ProductName;
                        productCode = product.ProductCode;
                        Console.WriteLine($"Found product by code - Name: {productName}, Code: {productCode}, Id: {productId}");
                    }
                }
                
                Console.WriteLine($"Final values - ProductName: {productName}, ProductCode: {productCode}, ProductId: {productId}");

                // Check if account already exists for this lead (including soft-deleted)
                var existingAccount = await _context.Accounts
                    .FirstOrDefaultAsync(a => a.LeadId == lead.Id);

                if (existingAccount == null)
                {
                    // Get contact persons from lead
                    var leadContacts = await _context.ContactPersons
                        .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Lead && cp.EntityId == lead.Id && !cp.IsDeleted)
                        .ToListAsync();
                    
                    // Generate sequential account number
                    var lastAccount = await _context.Accounts
                        .Where(a => !a.IsDeleted && a.AccountNumber != null)
                        .OrderByDescending(a => a.DateAdded)
                        .FirstOrDefaultAsync();
                    
                    int nextNumber = 1;
                    if (lastAccount != null && !string.IsNullOrEmpty(lastAccount.AccountNumber))
                    {
                        // Extract number from "A-00001" format
                        var numberPart = lastAccount.AccountNumber.Replace("A-", "");
                        if (int.TryParse(numberPart, out int lastNumber))
                        {
                            nextNumber = lastNumber + 1;
                        }
                    }
                    
                    string accountNumber = $"A-{nextNumber:D5}"; // Format as A-00001
                    
                    // Create new Account linked to this Lead
                    var account = new Account
                    {
                        AccountNumber = accountNumber,
                        LeadId = lead.Id,
                        AccountName = lead.CompanyName,
                        ProductId = productId,
                        ProductName = productName,
                        ProductCode = productCode,
                        Email = leadContacts.FirstOrDefault()?.Email,
                        PhoneNumber = leadContacts.FirstOrDefault()?.Phone,
                        StartDate = lead.StartDate,
                        EndDate = lead.EndDate,
                        Status = "Active",
                        CompanyId = lead.CompanyId,
                        DateAdded = DateTime.UtcNow,
                        IsActive = true,
                        IsDeleted = false
                    };

                    _context.Accounts.Add(account);
                    await _context.SaveChangesAsync();

                    // Copy contact persons to the account
                    foreach (var leadContact in leadContacts)
                    {
                        var accountContact = new ContactPerson
                        {
                            EntityType = CRM.Core.Enums.EntityType.Account,
                            EntityId = account.Id,
                            Name = leadContact.Name,
                            Designation = leadContact.Designation,
                            Email = leadContact.Email,
                            Phone = leadContact.Phone,
                            IsActive = true,
                            IsDeleted = false,
                            DateAdded = DateTime.UtcNow
                        };
                        _context.ContactPersons.Add(accountContact);
                    }
                }
                else
                {
                    // Get contact persons from lead to sync
                    var leadContacts = await _context.ContactPersons
                        .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Lead && cp.EntityId == lead.Id && !cp.IsDeleted)
                        .ToListAsync();
                    
                    // Account exists, restore it if it was soft-deleted
                    if (existingAccount.IsDeleted)
                    {
                        existingAccount.IsDeleted = false;
                        existingAccount.DateDeleted = null;
                        existingAccount.DateUpdated = DateTime.UtcNow;
                        existingAccount.IsActive = true;
                        
                        // Update dates and product info from lead
                        existingAccount.StartDate = lead.StartDate;
                        existingAccount.EndDate = lead.EndDate;
                        existingAccount.ProductId = productId;
                        existingAccount.ProductName = productName;
                        existingAccount.ProductCode = productCode;
                        
                        // Restore the contact persons that belong to this account
                        var accountContacts = await _context.ContactPersons
                            .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Account && cp.EntityId == existingAccount.Id && cp.IsDeleted)
                            .ToListAsync();
                        
                        foreach (var contact in accountContacts)
                        {
                            contact.IsDeleted = false;
                            contact.DateDeleted = null;
                            contact.IsActive = true;
                        }
                        
                        if (accountContacts.Any())
                        {
                            _context.ContactPersons.UpdateRange(accountContacts);
                        }
                    }
                    else
                    {
                        // Account exists and is active, update dates and product info from lead
                        existingAccount.StartDate = lead.StartDate;
                        existingAccount.EndDate = lead.EndDate;
                        existingAccount.ProductId = productId;
                        existingAccount.ProductName = productName;
                        existingAccount.ProductCode = productCode;
                        existingAccount.DateUpdated = DateTime.UtcNow;
                    }
                    
                    // Sync contact persons from lead to account (for both restored and active accounts)
                    // First, soft-delete existing account contacts
                    var existingAccountContacts = await _context.ContactPersons
                        .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Account && cp.EntityId == existingAccount.Id && !cp.IsDeleted)
                        .ToListAsync();
                    
                    foreach (var contact in existingAccountContacts)
                    {
                        contact.IsDeleted = true;
                        contact.DateDeleted = DateTime.UtcNow;
                        contact.IsActive = false;
                    }
                    
                    if (existingAccountContacts.Any())
                    {
                        _context.ContactPersons.UpdateRange(existingAccountContacts);
                    }
                    
                    // Then, copy fresh contacts from lead
                    foreach (var leadContact in leadContacts)
                    {
                        var accountContact = new ContactPerson
                        {
                            EntityType = CRM.Core.Enums.EntityType.Account,
                            EntityId = existingAccount.Id,
                            Name = leadContact.Name,
                            Designation = leadContact.Designation,
                            Email = leadContact.Email,
                            Phone = leadContact.Phone,
                            IsActive = true,
                            IsDeleted = false,
                            DateAdded = DateTime.UtcNow
                        };
                        _context.ContactPersons.Add(accountContact);
                    }
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Lead converted to Account successfully" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Error converting lead to account", error = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> DownloadProposalDocument(Guid id)
        {
            try
            {
                var proposalDoc = await _context.ProposalDocuments
                    .FirstOrDefaultAsync(pd => pd.Id == id && !pd.IsDeleted);

                if (proposalDoc == null || string.IsNullOrEmpty(proposalDoc.DocumentPath))
                {
                    return NotFound(new { success = false, message = "Document not found" });
                }

                var filePath = Path.Combine(_environment.WebRootPath, proposalDoc.DocumentPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));

                if (!System.IO.File.Exists(filePath))
                {
                    return NotFound(new { success = false, message = "File not found on server" });
                }

                var contentType = GetContentType(proposalDoc.OriginalFileName ?? "document");
                var fileName = proposalDoc.OriginalFileName ?? $"proposal_{proposalDoc.DocumentId}.pdf";

                return PhysicalFile(filePath, contentType, fileName);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Error downloading document", error = ex.Message });
            }
        }

        private async Task<List<object>> GetCompanyUsersAsync(Guid? companyId)
        {
            if (!companyId.HasValue) return new List<object>();
            return await _context.Users
                .Where(u => u.CompanyId == companyId.Value && u.IsActive && !u.IsDeleted)
                .OrderBy(u => u.FullName)
                .Select(u => (object)new { id = u.Id, fullName = u.FullName })
                .ToListAsync();
        }

        /// <summary>Persists ActivityParticipant rows for a new or updated activity.</summary>
        private async Task SaveActivityParticipantsAsync(Guid activityId, string activityType, List<Guid>? participantIds, Guid companyId)
        {
            if (participantIds == null || !participantIds.Any()) return;

            // Deduplicate
            var distinct = participantIds.Distinct().ToList();

            // Load user names in one query
            var users = await _context.Users
                .Where(u => distinct.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName })
                .ToListAsync();

            var userMap = users.ToDictionary(u => u.Id, u => u.FullName);

            foreach (var uid in distinct)
            {
                _context.ActivityParticipants.Add(new ActivityParticipant
                {
                    Id = Guid.NewGuid(),
                    ActivityId = activityId,
                    ActivityType = activityType,
                    UserId = uid,
                    UserFullName = userMap.TryGetValue(uid, out var name) ? name : null,
                    CompanyId = companyId,
                    DateAdded = DateTime.UtcNow,
                    IsDeleted = false
                });
            }
        }

        /// <summary>Sends ActivityAssigned notifications to admins, primary SDR, and all participants.</summary>
        private async Task CreateActivityNotificationsAsync(
            Guid activityId, string activityType, string subject,
            Guid leadId, List<Guid>? participantIds, Guid companyId)
        {
            var now = DateTime.UtcNow;
            var lead = await _context.Leads.FindAsync(leadId);
            string actionUrl = $"/Lead/Pipeline/{leadId}?activityId={activityId}";

            var recipientIds = new HashSet<Guid>();

            // Current user (creator) — excluded from notifications (no self-notify)
            var userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            Guid.TryParse(userIdStr, out var creatorId);

            // 1. All company admins except the creator
            var admins = await _context.Users
                .Where(u => u.CompanyId == companyId && u.IsActive && !u.IsDeleted
                            && (u.Role != null && u.Role.ToString() == "Admin"))
                .Select(u => u.Id)
                .ToListAsync();
            foreach (var a in admins)
                if (a != creatorId) recipientIds.Add(a);

            // 2. Additional participants except the creator
            if (participantIds != null)
                foreach (var pid in participantIds)
                    if (pid != creatorId) recipientIds.Add(pid);

            // Get creator's name for the notification message
            var creatorName = (await _context.Users.FindAsync(creatorId))?.FullName ?? "Someone";

            // Get all recipient users with their emails
            var recipients = await _context.Users
                .Where(u => recipientIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName, u.ContactEmail })
                .ToListAsync();

            // Build notifications and send emails
            foreach (var recipient in recipients)
            {
                // Create in-app notification
                _context.Notifications.Add(new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = recipient.Id,
                    Title = $"{activityType} Assigned: {subject}",
                    Message = $"{creatorName} assigned a {activityType.ToLower()} activity to you: {subject}",
                    Type = "ActivityAssigned",
                    RelatedEntityId = activityId,
                    ActionUrl = actionUrl,
                    IsRead = false,
                    DateAdded = now,
                    IsActive = true,
                    CompanyId = companyId
                });

                // Send email notification
                if (!string.IsNullOrEmpty(recipient.ContactEmail))
                {
                    try
                    {
                        var emailSubject = $"{activityType} Assigned: {subject}";
                        var emailBody = $@"
                            <html>
                            <body style='font-family: Arial, sans-serif;'>
                                <h2 style='color: #333;'>New {activityType} Activity Assigned</h2>
                                <p>Hi {recipient.FullName},</p>
                                <p><strong>{creatorName}</strong> has assigned a {activityType.ToLower()} activity to you:</p>
                                <div style='background: #f5f5f5; padding: 15px; border-left: 4px solid #4CAF50; margin: 20px 0;'>
                                    <h3 style='margin: 0 0 10px 0; color: #333;'>{subject}</h3>
                                    <p style='margin: 0; color: #666;'>Lead: {lead?.CompanyName ?? "N/A"}</p>
                                </div>
                                <p>
                                    <a href='{_config["ApplicationSettings:BaseUrl"]}{actionUrl}' 
                                       style='background: #4CAF50; color: white; padding: 10px 20px; text-decoration: none; border-radius: 5px; display: inline-block;'>
                                        View Activity
                                    </a>
                                </p>
                                <p style='color: #999; font-size: 12px; margin-top: 30px;'>
                                    This is an automated notification from your CRM system.
                                </p>
                            </body>
                            </html>";

                        await _emailService.SendNotificationEmailAsync(
                            recipient.ContactEmail,
                            emailSubject,
                            emailBody,
                            recipient.Id,
                            companyId
                        );
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, $"Failed to send activity assignment email to {recipient.ContactEmail}");
                        // Continue with other notifications even if one email fails
                    }
                }
            }

            await _context.SaveChangesAsync();
        }

        /// <summary>Gets the LeadId for an activity given its type and ID, used during edit participant replacement.</summary>
        private async Task<Guid?> GetLeadIdForActivityAsync(string type, Guid activityId)
        {
            return type?.ToLower() switch
            {
                "meeting" => (await _context.Meetings.AsNoTracking().FirstOrDefaultAsync(m => m.Id == activityId))?.LeadId,
                "task"    => (await _context.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == activityId))?.LeadId,
                "location"=> (await _context.Locations.AsNoTracking().FirstOrDefaultAsync(l => l.Id == activityId))?.LeadId,
                "email"   => (await _context.EmailActivities.AsNoTracking().FirstOrDefaultAsync(e => e.Id == activityId))?.LeadId,
                "call"    => (await _context.Calls.AsNoTracking().FirstOrDefaultAsync(c => c.Id == activityId))?.LeadId,
                _         => null
            };
        }

        private async Task CreateReminderNotification(Guid leadId, string title, string message, DateTime? reminderTime, Guid relatedEntityId, string activityType = "")
        {
            if (!reminderTime.HasValue) return;

            var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdClaim)) return;

            var creatorId = Guid.Parse(userIdClaim);
            var companyId = (await _context.Leads.FindAsync(leadId))?.CompanyId ?? Guid.Empty;
            var actionUrl = $"/Lead/Pipeline/{leadId}?activityId={relatedEntityId}";
            var now = DateTime.UtcNow;

            // Convert reminder time from BD local time (UTC+6) to UTC for ScheduledAt comparison
            // The reminderTime comes from the form as BD local time
            DateTime scheduledAtUtc;
            try
            {
                var bdTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Bangladesh Standard Time");
                // Treat the incoming time as BD local time and convert to UTC
                var reminderAsLocal = DateTime.SpecifyKind(reminderTime.Value, DateTimeKind.Unspecified);
                scheduledAtUtc = TimeZoneInfo.ConvertTimeToUtc(reminderAsLocal, bdTimeZone);
            }
            catch
            {
                // Fallback: subtract 6 hours manually
                scheduledAtUtc = reminderTime.Value.AddHours(-6);
            }

            // DEBUG: Log the conversion
            Console.WriteLine($"[REMINDER DEBUG] Input time: {reminderTime.Value}, Converted UTC: {scheduledAtUtc}, Current UTC: {now}");

            // Collect all recipients: creator + participants
            var recipientIds = new HashSet<Guid> { creatorId };

            if (!string.IsNullOrEmpty(activityType))
            {
                var participantIds = await _context.ActivityParticipants
                    .Where(p => p.ActivityId == relatedEntityId && p.ActivityType == activityType && !p.IsDeleted)
                    .Select(p => p.UserId)
                    .ToListAsync();

                foreach (var pid in participantIds)
                    recipientIds.Add(pid);
                
                Console.WriteLine($"[REMINDER DEBUG] Found {participantIds.Count} participants for activity {relatedEntityId}");
            }

            Console.WriteLine($"[REMINDER DEBUG] Creating {recipientIds.Count} reminder notifications");

            foreach (var uid in recipientIds)
            {
                await _context.Notifications.AddAsync(new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = uid,
                    Title = title,
                    Message = message,
                    Type = "Reminder",
                    RelatedEntityId = relatedEntityId,
                    ActionUrl = actionUrl,
                    ScheduledAt = scheduledAtUtc,
                    IsRead = false,
                    DateAdded = now,
                    IsActive = true,
                    CompanyId = companyId
                });
            }
        }

        private string GetContentType(string fileName)
        {
            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            return extension switch
            {
                ".pdf" => "application/pdf",
                ".doc" => "application/msword",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".xls" => "application/vnd.ms-excel",
                ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                ".txt" => "text/plain",
                _ => "application/octet-stream"
            };
        }
        // ==================== ACTIVITY EDIT ENDPOINTS ====================

        // API: GET /Lead/GetActivityData?type=Meeting|Task|Location|Email&id={guid}
        [HttpGet("GetActivityData")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetActivityData(string type, Guid id)
        {
            try
            {
                var userName = GetCurrentUserName();
                object? data = null;

                switch (type?.ToLower())
                {
                    case "meeting":
                        var meeting = await _context.Meetings
                            .Include(m => m.Tags)
                            .FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted);
                        if (meeting == null) return Json(new { success = false, message = "Meeting not found" });

                        string? meetingUpdaterName = null;
                        if (!string.IsNullOrEmpty(meeting.UpdatedByUserId) && Guid.TryParse(meeting.UpdatedByUserId, out var muid))
                            meetingUpdaterName = (await _context.Users.FindAsync(muid))?.FullName;

                        var meetingParticipants = await _context.ActivityParticipants
                            .Where(p => p.ActivityId == id && p.ActivityType == "Meeting" && !p.IsDeleted)
                            .Select(p => new { userId = p.UserId, fullName = p.UserFullName })
                            .ToListAsync();

                        data = new
                        {
                            id = meeting.Id,
                            type = "Meeting",
                            subject = meeting.Subject,
                            description = meeting.Comments,
                            startDate = meeting.MeetingDate,
                            endDate = meeting.MeetingDate,
                            tags = meeting.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                            tagIds = meeting.Tags?.Select(t => t.Id).ToList() ?? new List<Guid>(),
                            isReminderSet = meeting.IsReminderSet,
                            reminderTime = meeting.ReminderTime,
                            contactPersonId = meeting.ContactPersonId,
                            contactPersonName = meeting.ContactPersonName,
                            dateUpdated = meeting.DateUpdated,
                            updatedByName = meetingUpdaterName,
                            createdByUserId = meeting.CreatedByUserId,
                            participants = meetingParticipants
                        };
                        break;

                    case "call":
                        var call = await _context.Calls
                            .Include(c => c.Tags)
                            .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
                        if (call == null) return Json(new { success = false, message = "Call not found" });

                        string? callUpdaterName = null;
                        if (!string.IsNullOrEmpty(call.UpdatedByUserId) && Guid.TryParse(call.UpdatedByUserId, out var cuid))
                            callUpdaterName = (await _context.Users.FindAsync(cuid))?.FullName;

                        var callParticipants = await _context.ActivityParticipants
                            .Where(p => p.ActivityId == id && p.ActivityType == "Call" && !p.IsDeleted)
                            .Select(p => new { userId = p.UserId, fullName = p.UserFullName })
                            .ToListAsync();

                        data = new
                        {
                            id = call.Id,
                            type = "Call",
                            subject = call.Subject,
                            description = call.Comments,
                            startDate = call.CallDate,
                            endDate = call.CallDate,
                            tags = call.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                            tagIds = call.Tags?.Select(t => t.Id).ToList() ?? new List<Guid>(),
                            isReminderSet = call.IsReminderSet,
                            reminderTime = call.ReminderTime,
                            contactPersonId = call.ContactPersonId,
                            contactPersonName = call.ContactPersonName,
                            dateUpdated = call.DateUpdated,
                            updatedByName = callUpdaterName,
                            createdByUserId = call.CreatedByUserId,
                            participants = callParticipants
                        };
                        break;

                    case "task":
                        var task = await _context.Tasks
                            .Include(t => t.Tags)
                            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);
                        if (task == null) return Json(new { success = false, message = "Task not found" });

                        string? taskUpdaterName = null;
                        if (!string.IsNullOrEmpty(task.UpdatedByUserId) && Guid.TryParse(task.UpdatedByUserId, out var tuid))
                            taskUpdaterName = (await _context.Users.FindAsync(tuid))?.FullName;

                        var taskParticipants = await _context.ActivityParticipants
                            .Where(p => p.ActivityId == id && p.ActivityType == "Task" && !p.IsDeleted)
                            .Select(p => new { userId = p.UserId, fullName = p.UserFullName })
                            .ToListAsync();

                        data = new
                        {
                            id = task.Id,
                            type = "Task",
                            subject = task.Subject ?? task.TaskName,
                            description = task.Description,
                            startDate = task.StartDate,
                            endDate = task.EndDate,
                            tags = task.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                            tagIds = task.Tags?.Select(t => t.Id).ToList() ?? new List<Guid>(),
                            isReminderSet = task.IsReminderSet,
                            reminderTime = task.ReminderTime,
                            recurrenceRule = task.RecurrenceRule,
                            contactPersonId = task.ContactPersonId,
                            contactPersonName = task.ContactPersonName,
                            dateUpdated = task.DateUpdated,
                            updatedByName = taskUpdaterName,
                            createdByUserId = task.CreatedByUserId,
                            participants = taskParticipants
                        };
                        break;

                    case "location":
                        var location = await _context.Locations
                            .Include(l => l.Tags)
                            .FirstOrDefaultAsync(l => l.Id == id && !l.IsDeleted);
                        if (location == null) return Json(new { success = false, message = "Location not found" });

                        string? locUpdaterName = null;
                        if (!string.IsNullOrEmpty(location.UpdatedByUserId) && Guid.TryParse(location.UpdatedByUserId, out var luid))
                            locUpdaterName = (await _context.Users.FindAsync(luid))?.FullName;

                        var locationParticipants = await _context.ActivityParticipants
                            .Where(p => p.ActivityId == id && p.ActivityType == "Location" && !p.IsDeleted)
                            .Select(p => new { userId = p.UserId, fullName = p.UserFullName })
                            .ToListAsync();

                        data = new
                        {
                            id = location.Id,
                            type = "Location",
                            subject = location.LocationName,
                            description = location.Description,
                            startDate = location.StartDate,
                            endDate = location.EndDate,
                            tags = location.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                            tagIds = location.Tags?.Select(t => t.Id).ToList() ?? new List<Guid>(),
                            isReminderSet = location.IsReminderSet,
                            reminderTime = location.ReminderTime,
                            contactPersonId = location.ContactPersonId,
                            contactPersonName = location.ContactPersonName,
                            dateUpdated = location.DateUpdated,
                            updatedByName = locUpdaterName,
                            createdByUserId = location.CreatedByUserId,
                            participants = locationParticipants
                        };
                        break;

                    case "email":
                        var email = await _context.EmailActivities
                            .FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted);
                        if (email == null) return Json(new { success = false, message = "Email not found" });

                        string? emailUpdaterName = null;
                        if (!string.IsNullOrEmpty(email.UpdatedByUserId) && Guid.TryParse(email.UpdatedByUserId, out var euid))
                            emailUpdaterName = (await _context.Users.FindAsync(euid))?.FullName;

                        var emailParticipants = await _context.ActivityParticipants
                            .Where(p => p.ActivityId == id && p.ActivityType == "Email" && !p.IsDeleted)
                            .Select(p => new { userId = p.UserId, fullName = p.UserFullName })
                            .ToListAsync();

                        data = new
                        {
                            id = email.Id,
                            type = "Email",
                            subject = email.Subject,
                            description = $"To: {email.Recipients}",
                            startDate = email.DateAdded,
                            endDate = email.DateAdded,
                            tags = new List<string>(),
                            dateUpdated = email.DateUpdated,
                            updatedByName = emailUpdaterName,
                            createdByUserId = email.CreatedByUserId,
                            participants = emailParticipants
                        };
                        break;

                    default:
                        return Json(new { success = false, message = "Invalid activity type" });
                }

                return Json(new { success = true, data });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error fetching activity data", error = ex.Message });
            }
        }

        // API: POST /Lead/UpdateActivity
        [HttpPost]
        public async Task<IActionResult> UpdateActivity([FromBody] UpdateActivityDto dto)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userId, out var userGuid))
                    return Json(new { success = false, message = "User not authenticated" });

                var now = DateTime.UtcNow;
                List<FieldChange> changes = new();

                switch (dto.Type?.ToLower())
                {
                    case "meeting":
                        var meeting = await _context.Meetings.Include(m => m.Tags).FirstOrDefaultAsync(m => m.Id == dto.Id);
                        if (meeting == null) return Json(new { success = false, message = "Meeting not found" });
                        
                        // Detect changes before updating
                        changes = await _activityHistoryService.DetectChangesAsync(meeting, dto, "Meeting");
                        
                        // Apply updates
                        meeting.Subject = dto.Subject;
                        meeting.Comments = dto.Description;
                        if (dto.StartDate.HasValue) meeting.MeetingDate = dto.StartDate.Value;
                        meeting.IsReminderSet = dto.IsReminderSet;
                        meeting.ReminderTime = dto.IsReminderSet ? dto.ReminderTime : null;
                        meeting.ContactPersonId = dto.ContactPersonId;
                        meeting.ContactPersonName = dto.ContactPersonName;
                        if (dto.TagIds != null) {
                            meeting.Tags = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).ToListAsync();
                        }
                        meeting.DateUpdated = now;
                        meeting.UpdatedByUserId = userId;
                        _context.Meetings.Update(meeting);
                        break;

                    case "task":
                        var task = await _context.Tasks.Include(t => t.Tags).FirstOrDefaultAsync(t => t.Id == dto.Id);
                        if (task == null) return Json(new { success = false, message = "Task not found" });
                        
                        // Detect changes before updating
                        changes = await _activityHistoryService.DetectChangesAsync(task, dto, "Task");
                        
                        // Apply updates
                        task.Subject = dto.Subject;
                        task.Description = dto.Description;
                        task.StartDate = dto.StartDate;
                        task.EndDate = dto.EndDate;
                        task.IsReminderSet = dto.IsReminderSet;
                        task.ReminderTime = dto.IsReminderSet ? dto.ReminderTime : null;
                        task.RecurrenceRule = dto.RecurrenceRule;
                        task.ContactPersonId = dto.ContactPersonId;
                        task.ContactPersonName = dto.ContactPersonName;
                        if (dto.TagIds != null) {
                            task.Tags = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).ToListAsync();
                        }
                        task.DateUpdated = now;
                        task.UpdatedByUserId = userId;
                        _context.Tasks.Update(task);
                        break;

                    case "location":
                        var location = await _context.Locations.Include(l => l.Tags).FirstOrDefaultAsync(l => l.Id == dto.Id);
                        if (location == null) return Json(new { success = false, message = "Location not found" });
                        
                        // Detect changes before updating
                        changes = await _activityHistoryService.DetectChangesAsync(location, dto, "Location");
                        
                        // Apply updates
                        location.LocationName = dto.Subject;
                        location.Description = dto.Description;
                        location.StartDate = dto.StartDate;
                        location.EndDate = dto.EndDate;
                        location.IsReminderSet = dto.IsReminderSet;
                        location.ReminderTime = dto.IsReminderSet ? dto.ReminderTime : null;
                        location.ContactPersonId = dto.ContactPersonId;
                        location.ContactPersonName = dto.ContactPersonName;
                        if (dto.TagIds != null) {
                            location.Tags = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).ToListAsync();
                        }
                        location.DateUpdated = now;
                        location.UpdatedByUserId = userId;
                        _context.Locations.Update(location);
                        break;

                    case "email":
                        var email = await _context.EmailActivities.FindAsync(dto.Id);
                        if (email == null) return Json(new { success = false, message = "Email not found" });
                        
                        // Detect changes before updating
                        changes = await _activityHistoryService.DetectChangesAsync(email, dto, "Email");
                        
                        // Apply updates
                        email.Subject = dto.Subject;
                        email.DateUpdated = now;
                        email.UpdatedByUserId = userId;
                        _context.EmailActivities.Update(email);
                        break;

                    case "call":
                        var call = await _context.Calls.Include(c => c.Tags).FirstOrDefaultAsync(c => c.Id == dto.Id);
                        if (call == null) return Json(new { success = false, message = "Call not found" });
                        
                        // Detect changes before updating
                        changes = await _activityHistoryService.DetectChangesAsync(call, dto, "Call");
                        
                        // Apply updates
                        call.Subject = dto.Subject;
                        call.Comments = dto.Description;
                        if (dto.StartDate.HasValue) call.CallDate = dto.StartDate.Value;
                        call.IsReminderSet = dto.IsReminderSet;
                        call.ReminderTime = dto.IsReminderSet ? dto.ReminderTime : null;
                        call.ContactPersonId = dto.ContactPersonId;
                        call.ContactPersonName = dto.ContactPersonName;
                        if (dto.TagIds != null) {
                            call.Tags = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).ToListAsync();
                        }
                        call.DateUpdated = now;
                        call.UpdatedByUserId = userId;
                        _context.Calls.Update(call);
                        break;

                    default:
                        return Json(new { success = false, message = "Invalid activity type" });
                }

                // Record history if there are changes
                if (changes.Any())
                {
                    await _activityHistoryService.RecordHistoryAsync(dto.Id, dto.Type, changes, userGuid);
                }

                await _context.SaveChangesAsync();

                // Update reminder notifications when reminder settings change
                // 1. Delete existing reminder notifications for this activity
                var existingReminders = await _context.Notifications
                    .Where(n => n.RelatedEntityId == dto.Id && n.Type == "Reminder" && !n.IsDeleted)
                    .ToListAsync();
                foreach (var reminder in existingReminders)
                {
                    reminder.IsDeleted = true;
                }

                // 2. Create new reminder notifications if reminder is set
                if (dto.IsReminderSet && dto.ReminderTime.HasValue)
                {
                    var leadId = await GetLeadIdForActivityAsync(dto.Type, dto.Id);
                    if (leadId.HasValue)
                    {
                        string reminderTitle = dto.Type switch
                        {
                            "Meeting" => "Meeting Reminder",
                            "Task" => "Task Reminder",
                            "Location" => "Site Visit Reminder",
                            "Call" => "Call Reminder",
                            _ => "Activity Reminder"
                        };
                        string reminderMessage = $"Reminder for {dto.Type.ToLower()}: {dto.Subject}";
                        
                        await CreateReminderNotification(leadId.Value, reminderTitle, reminderMessage, dto.ReminderTime, dto.Id, dto.Type);
                    }
                }

                await _context.SaveChangesAsync();

                // Replace participants if provided
                if (dto.ParticipantIds != null)
                {
                    // Resolve the activity's CompanyId
                    Guid actCompanyId = Guid.Empty;
                    var anyExisting = await _context.ActivityParticipants
                        .FirstOrDefaultAsync(p => p.ActivityId == dto.Id && !p.IsDeleted);
                    if (anyExisting != null) actCompanyId = anyExisting.CompanyId;
                    else
                    {
                        // Try to get from lead via one of the activity records
                        var leadIdForActivity = await GetLeadIdForActivityAsync(dto.Type, dto.Id);
                        if (leadIdForActivity.HasValue)
                        {
                            var lead = await _context.Leads.FindAsync(leadIdForActivity.Value);
                            if (lead != null) actCompanyId = lead.CompanyId;
                        }
                    }

                    // Soft-delete existing participants
                    var existing = await _context.ActivityParticipants
                        .Where(p => p.ActivityId == dto.Id && p.ActivityType == dto.Type && !p.IsDeleted)
                        .ToListAsync();
                    foreach (var p in existing) { p.IsDeleted = true; }

                    // Re-add
                    await SaveActivityParticipantsAsync(dto.Id, dto.Type, dto.ParticipantIds, actCompanyId);
                    await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();

                // Resolve updatedByName for response
                string? updaterName = null;
                if (!string.IsNullOrEmpty(userId) && Guid.TryParse(userId, out var uid))
                    updaterName = (await _context.Users.FindAsync(uid))?.FullName;

                return Json(new { success = true, message = "Activity updated successfully", dateUpdated = now, updatedByName = updaterName });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return Json(new { success = false, message = "Error updating activity", error = ex.Message });
            }
        }

        // API: GET /Lead/GetActivityHistory
        [HttpGet]
        public async Task<IActionResult> GetActivityHistory(Guid activityId, string activityType)
        {
            try
            {
                var history = await _activityHistoryService.GetActivityHistoryAsync(activityId, activityType);
                
                // Return as JSON with proper content type
                return Ok(new { success = true, history });
            }
            catch (Exception ex)
            {
                // Return detailed error information for debugging
                return Ok(new { success = false, message = "Error retrieving activity history", error = ex.Message });
            }
        }

        // API: POST /Lead/CopyActivity
        [HttpPost]
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> CopyActivity([FromBody] CopyActivityDto dto)
        {
            try
            {
                Guid activityId = dto.ActivityId;
                string activityType = dto.ActivityType;

                switch (activityType?.ToLower())
                {
                    case "meeting":
                        var originalMeeting = await _context.Meetings
                            .Include(m => m.Tags)
                            .FirstOrDefaultAsync(m => m.Id == activityId && !m.IsDeleted);
                        
                        if (originalMeeting == null)
                            return Json(new { success = false, message = "Meeting not found" });

                        var lead = await _context.Leads.FindAsync(originalMeeting.LeadId);
                        if (lead == null)
                            return Json(new { success = false, message = "Lead not found" });

                        var newMeeting = new Meeting
                        {
                            Id = Guid.NewGuid(),
                            LeadId = originalMeeting.LeadId,
                            CompanyId = originalMeeting.CompanyId,
                            Subject = originalMeeting.Subject + " (Copy)",
                            Comments = originalMeeting.Comments,
                            MeetingDate = originalMeeting.MeetingDate,
                            RecurrenceRule = originalMeeting.RecurrenceRule,
                            IsReminderSet = originalMeeting.IsReminderSet,
                            ReminderTime = originalMeeting.ReminderTime,
                            DateAdded = DateTime.UtcNow,
                            DateUpdated = DateTime.UtcNow,
                            IsDeleted = false,
                            IsActive = true,
                            CreatedByUserId = GetCurrentUserId()?.ToString(),
                            UpdatedByUserId = GetCurrentUserId()?.ToString(),
                            StageName = await GetLeadStageNameAsync(originalMeeting.LeadId)
                        };

                        if (originalMeeting.Tags != null && originalMeeting.Tags.Any())
                            newMeeting.Tags = originalMeeting.Tags.ToList();

                        _context.Meetings.Add(newMeeting);
                        await _context.SaveChangesAsync();

                        return Json(new { success = true, message = "Meeting copied successfully" });

                    case "task":
                        var originalTask = await _context.Tasks
                            .Include(t => t.Tags)
                            .FirstOrDefaultAsync(t => t.Id == activityId && !t.IsDeleted);
                        
                        if (originalTask == null)
                            return Json(new { success = false, message = "Task not found" });

                        var taskLead = await _context.Leads.FindAsync(originalTask.LeadId);
                        if (taskLead == null)
                            return Json(new { success = false, message = "Lead not found" });

                        var newTask = new NewTask
                        {
                            Id = Guid.NewGuid(),
                            LeadId = originalTask.LeadId,
                            CompanyId = originalTask.CompanyId,
                            Subject = (originalTask.Subject ?? originalTask.TaskName) + " (Copy)",
                            TaskName = (originalTask.TaskName ?? originalTask.Subject) + " (Copy)",
                            Description = originalTask.Description,
                            StartDate = originalTask.StartDate,
                            EndDate = originalTask.EndDate,
                            RecurrenceRule = originalTask.RecurrenceRule,
                            IsReminderSet = originalTask.IsReminderSet,
                            ReminderTime = originalTask.ReminderTime,
                            DateAdded = DateTime.UtcNow,
                            DateUpdated = DateTime.UtcNow,
                            IsDeleted = false,
                            IsActive = true,
                            CreatedByUserId = GetCurrentUserId()?.ToString(),
                            UpdatedByUserId = GetCurrentUserId()?.ToString(),
                            StageName = await GetLeadStageNameAsync(originalTask.LeadId)
                        };

                        if (originalTask.Tags != null && originalTask.Tags.Any())
                            newTask.Tags = originalTask.Tags.ToList();

                        _context.Tasks.Add(newTask);
                        await _context.SaveChangesAsync();

                        return Json(new { success = true, message = "Task copied successfully" });

                    case "location":
                    case "site visit":
                        var originalLocation = await _context.Locations
                            .Include(l => l.Tags)
                            .FirstOrDefaultAsync(l => l.Id == activityId && !l.IsDeleted);
                        
                        if (originalLocation == null)
                            return Json(new { success = false, message = "Location not found" });

                        var locationLead = await _context.Leads.FindAsync(originalLocation.LeadId);
                        if (locationLead == null)
                            return Json(new { success = false, message = "Lead not found" });

                        var newLocation = new Location
                        {
                            Id = Guid.NewGuid(),
                            LeadId = originalLocation.LeadId,
                            CompanyId = originalLocation.CompanyId,
                            LocationName = originalLocation.LocationName + " (Copy)",
                            Description = originalLocation.Description,
                            StartDate = originalLocation.StartDate,
                            EndDate = originalLocation.EndDate,
                            RecurrenceRule = originalLocation.RecurrenceRule,
                            IsReminderSet = originalLocation.IsReminderSet,
                            ReminderTime = originalLocation.ReminderTime,
                            DateAdded = DateTime.UtcNow,
                            DateUpdated = DateTime.UtcNow,
                            IsDeleted = false,
                            IsActive = true,
                            CreatedByUserId = GetCurrentUserId()?.ToString(),
                            UpdatedByUserId = GetCurrentUserId()?.ToString(),
                            StageName = await GetLeadStageNameAsync(originalLocation.LeadId)
                        };

                        if (originalLocation.Tags != null && originalLocation.Tags.Any())
                            newLocation.Tags = originalLocation.Tags.ToList();

                        _context.Locations.Add(newLocation);
                        await _context.SaveChangesAsync();

                        return Json(new { success = true, message = "Location copied successfully" });

                    case "email":
                        var originalEmail = await _context.EmailActivities
                            .FirstOrDefaultAsync(e => e.Id == activityId && !e.IsDeleted);
                        
                        if (originalEmail == null)
                            return Json(new { success = false, message = "Email not found" });

                        var emailLead = await _context.Leads.FindAsync(originalEmail.LeadId);
                        if (emailLead == null)
                            return Json(new { success = false, message = "Lead not found" });

                        var newEmail = new EmailActivity
                        {
                            Id = Guid.NewGuid(),
                            LeadId = originalEmail.LeadId,
                            CompanyId = originalEmail.CompanyId,
                            Subject = originalEmail.Subject + " (Copy)",
                            BodyHtml = originalEmail.BodyHtml,
                            Recipients = originalEmail.Recipients,
                            DateAdded = DateTime.UtcNow,
                            DateUpdated = DateTime.UtcNow,
                            IsDeleted = false,
                            IsActive = true,
                            CreatedByUserId = GetCurrentUserId()?.ToString(),
                            UpdatedByUserId = GetCurrentUserId()?.ToString(),
                            StageName = await GetLeadStageNameAsync(originalEmail.LeadId)
                        };

                        _context.EmailActivities.Add(newEmail);
                        await _context.SaveChangesAsync();

                        return Json(new { success = true, message = "Email copied successfully" });

                    case "call":
                        var originalCall = await _context.Calls
                            .Include(c => c.Tags)
                            .FirstOrDefaultAsync(c => c.Id == activityId && !c.IsDeleted);
                        
                        if (originalCall == null)
                            return Json(new { success = false, message = "Call not found" });

                        var callLead = await _context.Leads.FindAsync(originalCall.LeadId);
                        if (callLead == null)
                            return Json(new { success = false, message = "Lead not found" });

                        var newCall = new Call
                        {
                            Id = Guid.NewGuid(),
                            LeadId = originalCall.LeadId,
                            CompanyId = originalCall.CompanyId,
                            Subject = originalCall.Subject + " (Copy)",
                            Comments = originalCall.Comments,
                            CallDate = originalCall.CallDate,
                            RecurrenceRule = originalCall.RecurrenceRule,
                            IsReminderSet = originalCall.IsReminderSet,
                            ReminderTime = originalCall.ReminderTime,
                            DateAdded = DateTime.UtcNow,
                            DateUpdated = DateTime.UtcNow,
                            IsDeleted = false,
                            IsActive = true,
                            CreatedByUserId = GetCurrentUserId()?.ToString(),
                            UpdatedByUserId = GetCurrentUserId()?.ToString(),
                            StageName = await GetLeadStageNameAsync(originalCall.LeadId)
                        };

                        if (originalCall.Tags != null && originalCall.Tags.Any())
                            newCall.Tags = originalCall.Tags.ToList();

                        _context.Calls.Add(newCall);
                        await _context.SaveChangesAsync();

                        return Json(new { success = true, message = "Call copied successfully" });

                    default:
                        return Json(new { success = false, message = "Invalid activity type" });
                }
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error copying activity", error = ex.Message });
            }
        }

        // ==================== BULK NEW TASK ====================

        // API: POST /Lead/BulkCreateTask
        [HttpPost]
        public async Task<IActionResult> BulkCreateTask([FromBody] BulkCreateTaskDto dto)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                    return Json(new { success = false, message = "Company not found" });

                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var now = DateTime.UtcNow;
                int created = 0;

                // Pre-load tags once
                var tags = (dto.TagIds != null && dto.TagIds.Any())
                    ? await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).ToListAsync()
                    : null;

                foreach (var leadId in dto.LeadIds)
                {
                    var lead = await _context.Leads.FindAsync(leadId);
                    if (lead == null || lead.IsDeleted) continue;

                    var stageName = await GetLeadStageNameAsync(leadId);
                    var taskId = Guid.NewGuid();

                    var newTask = new NewTask
                    {
                        Id = taskId,
                        LeadId = leadId,
                        TaskName = dto.TaskName,
                        Subject = dto.TaskName,
                        Description = dto.Description,
                        StartDate = now,
                        EndDate = dto.EndDate,
                        StageName = stageName,
                        CompanyId = companyId,
                        CreatedByUserId = userId,
                        UpdatedByUserId = userId,
                        DateAdded = now,
                        DateUpdated = now,
                        IsActive = true,
                        IsDeleted = false,
                        Tags = tags
                    };

                    _context.Tasks.Add(newTask);

                    // Save participants per task
                    await SaveActivityParticipantsAsync(taskId, "Task", dto.ParticipantIds, companyId);

                    // Notify admin + creator + participants for each task
                    await CreateActivityNotificationsAsync(taskId, "Task", dto.TaskName ?? "Task", leadId, dto.ParticipantIds, companyId);

                    created++;
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = $"{created} task(s) created successfully", created });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error creating bulk tasks", error = ex.Message });
            }
        }

        // ==================== ACTIVITY COMMENT THREAD ====================

        // API: GET /Lead/GetActivityComments?activityId={guid}&activityType={string}
        [HttpGet("GetActivityComments")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetActivityComments(Guid activityId, string activityType)
        {
            try
            {
                var comments = await _context.ActivityComments
                    .Where(c => c.ActivityId == activityId && c.ActivityType == activityType && !c.IsDeleted)
                    .OrderBy(c => c.DateAdded)
                    .Select(c => new
                    {
                        id = c.Id,
                        message = c.Message,
                        senderName = c.SenderName,
                        senderRole = c.SenderRole,
                        senderUserId = c.SenderUserId,
                        dateAdded = c.DateAdded,
                        nextAction = c.NextAction,
                        nextActionDate = c.NextActionDate
                    })
                    .ToListAsync();

                return Json(new { success = true, data = comments });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error fetching comments", error = ex.Message });
            }
        }

        // API: POST /Lead/AddActivityComment
        [HttpPost("AddActivityComment")]
[ProducesResponseType(StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> AddActivityComment([FromBody] AddActivityCommentDto dto)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                    return Json(new { success = false, message = "Company not found" });

                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var userName = GetCurrentUserName();
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "User";

                if (string.IsNullOrWhiteSpace(dto.Message))
                    return Json(new { success = false, message = "Message cannot be empty" });

                // Validate Next Action and Date for SDR users (mandatory)
                if (userRole == "SDR")
                {
                    if (string.IsNullOrWhiteSpace(dto.NextAction))
                        return Json(new { success = false, message = "Next Action is required for SDR users" });
                    
                    if (!dto.NextActionDate.HasValue)
                        return Json(new { success = false, message = "Next Action Date is required for SDR users" });
                }

                var comment = new ActivityComment
                {
                    Id = Guid.NewGuid(),
                    ActivityId = dto.ActivityId,
                    ActivityType = dto.ActivityType,
                    Message = dto.Message.Trim(),
                    SenderUserId = userId,
                    SenderName = userName,
                    SenderRole = userRole,
                    CompanyId = companyId,
                    DateAdded = DateTime.UtcNow,
                    IsDeleted = false,
                    NextAction = dto.NextAction,
                    NextActionDate = dto.NextActionDate
                };

                _context.ActivityComments.Add(comment);
                await _context.SaveChangesAsync();

                // Notify counterpart
                try
                {
                    Guid? leadId = null;
                    string? activityName = null;
                    
                    switch (dto.ActivityType.ToLower())
                    {
                        case "meeting":
                            var m = await _context.Meetings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dto.ActivityId);
                            leadId = m?.LeadId; activityName = m?.Subject;
                            break;
                        case "call":
                            var c = await _context.Calls.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dto.ActivityId);
                            leadId = c?.LeadId; activityName = c?.Subject;
                            break;
                        case "task":
                            var t = await _context.Tasks.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dto.ActivityId);
                            leadId = t?.LeadId; activityName = t?.Subject;
                            break;
                        case "location":
                            var l = await _context.Locations.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dto.ActivityId);
                            leadId = l?.LeadId; activityName = l?.LocationName;
                            break;
                        case "email":
                            var e = await _context.EmailActivities.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dto.ActivityId);
                            leadId = e?.LeadId; activityName = e?.Subject;
                            break;
                    }

                    if (leadId.HasValue)
                    {
                        await _crmNotificationService.NotifyCommentAddedAsync(
                            dto.ActivityId, dto.ActivityType, activityName ?? "Activity",
                            userName ?? "User", userRole, leadId.Value, companyId);
                    }
                }
                catch (Exception) { /* notification failed, don't break the comment save */ }

                return Json(new
                {
                    success = true,
                    data = new
                    {
                        id = comment.Id,
                        message = comment.Message,
                        senderName = comment.SenderName,
                        senderRole = comment.SenderRole,
                        senderUserId = comment.SenderUserId,
                        dateAdded = comment.DateAdded,
                        nextAction = comment.NextAction,
                        nextActionDate = comment.NextActionDate
                    }
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error adding comment", error = ex.Message });
            }
        }

    }
}
