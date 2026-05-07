using CRM.Application.Models;
using CRM.Application.DTOs;
using CRM.DataAccess.Repositories;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using CRM.Core.Models;

namespace CRM.Application.Controllers
{
    public class PreScanLeadController : Controller
    {
        private readonly ICampaignRepository _campaignRepository;
        private readonly IPreScanLeadRepository _preScanLeadRepository;
        private readonly ILeadRepository _leadRepository;
        private readonly AppDbContext _context;
        private readonly ILogger<PreScanLeadController> _logger;

        public PreScanLeadController(ICampaignRepository campaignRepository, IPreScanLeadRepository preScanLeadRepository, ILeadRepository leadRepository, AppDbContext context, ILogger<PreScanLeadController> logger)
        {
            _campaignRepository = campaignRepository;
            _preScanLeadRepository = preScanLeadRepository;
            _leadRepository = leadRepository;
            _context = context;
            _logger = logger;
        }


        public IActionResult Index(Guid? campaignId)
        {
            return View();
        }

        public async Task<IActionResult> ExtraData(Guid id)
        {
            var preScanLead = await _preScanLeadRepository.GetByIdAsync(id);
            if (preScanLead == null)
            {
                return NotFound();
            }
            return View(preScanLead);
        }

        [HttpGet]
        public async Task<IActionResult> GetByCampaign(Guid campaignId)
        {
            var campaign = await _campaignRepository.GetByIdAsync(campaignId);
            if (campaign == null) return NotFound("Campaign not found");

            // Get leads with AssignedUser relationship
            var leads = await _context.PreScanLeads
                .Where(psl => psl.CampaignId == campaignId && !psl.IsDeleted)
                .Include(psl => psl.AssignedUser)
                .ToListAsync();

            // Get assignment information for all leads
            var leadIds = leads.Select(l => l.Id).ToList();
            var assignments = await _context.PreScanLeadAssignments
                .Where(a => leadIds.Contains(a.PreScanLeadId) && !a.IsDeleted)
                .Include(a => a.AssignedToUser)
                .ToListAsync();

            return Json(leads.Select(l => {
                // Use PreScanLeadAssignment if it exists, otherwise use direct AssignedUser
                var assignment = assignments.FirstOrDefault(a => a.PreScanLeadId == l.Id);
                var assignedUserId = assignment?.AssignedToUserId ?? l.AssignedToUserId;
                var assignedUserName = assignment?.AssignedToUser?.FullName ?? l.AssignedUser?.FullName;

                return new
                {
                    id = l.Id,
                    no = l.Id.ToString().Substring(0, 8),
                    campaignId = l.CampaignId,
                    campaignName = campaign.CampaignName, 
                    companyName = l.CompanyName,
                    productName = l.ProductName,
                    productCode = l.ProductCode,
                    contactPerson = l.ContactPerson,
                    designation = l.Designation,
                    email = l.Email,
                    phone = l.Phone,
                    employee = l.Employee,
                    leadSource = l.LeadSource,
                    demonstration = l.Demonstration,
                    zone = l.Zone,
                    area = l.Area,
                    query = l.Query,
                    startDate = l.StartDate,
                    endDate = l.EndDate,
                    extraData = l.ExtraData,
                    remarks = l.Remarks,
                    dateAdded = l.DateAdded,
                    isConverted = l.IsConverted,
                    assignedToUserId = assignedUserId,
                    assignedToUserName = assignedUserName
                };
            }));
        }

        [HttpPost]
        public async Task<IActionResult> Update([FromBody] PreScanLead leadData)
        {
            if (leadData == null || leadData.Id == Guid.Empty) return BadRequest("Invalid data.");

            var lead = await _preScanLeadRepository.GetByIdAsync(leadData.Id);
            if (lead == null) return NotFound();

            // Update standard properties
            lead.ContactPerson = leadData.ContactPerson;
            lead.Designation = leadData.Designation;
            lead.CompanyName = leadData.CompanyName;
            lead.ProductName = leadData.ProductName;
            lead.Email = leadData.Email;
            lead.Phone = leadData.Phone;
            lead.LeadSource = leadData.LeadSource;
            lead.Demonstration = leadData.Demonstration;
            lead.Zone = leadData.Zone;
            lead.Area = leadData.Area;
            // lead.Query = leadData.Query;
            lead.StartDate = leadData.StartDate;
            lead.EndDate = leadData.EndDate;
            lead.Remarks = leadData.Remarks;
            
            // IMPORTANT: Update the JSON data
            lead.ExtraData = leadData.ExtraData; 

            var success = await _preScanLeadRepository.UpdateAsync(lead);
            return Json(new { success });
        }

[HttpPost]
public async Task<IActionResult> Create([FromBody] PreScanLead lead)
{
    if (lead == null) return BadRequest("Lead data is null");

    if (lead.Id == Guid.Empty) lead.Id = Guid.NewGuid();
    lead.DateAdded = DateTime.UtcNow;

    // --- FIX: Assign a valid CompanyId ---
    if (lead.CompanyId == Guid.Empty)
    {
        if (lead.CampaignId != Guid.Empty)
        {
            var campaign = await _campaignRepository.GetByIdAsync(lead.CampaignId);
            if (campaign != null)
            {
                lead.CompanyId = campaign.CompanyId;
            }
        }
        
        if (lead.CompanyId == Guid.Empty)
        {
            var company = await _context.Companies.FirstOrDefaultAsync();
            if (company != null)
            {
                lead.CompanyId = company.Id;
            }
        }
    }

    try {
        bool success = await _preScanLeadRepository.AddAsync(lead);
        return Json(new { success });
    } catch (Exception ex) {
        _logger.LogError(ex, "Error creating PreScanLead");
        return StatusCode(500, ex.Message);
    }
}

        [HttpPost]
        public async Task<IActionResult> Delete(Guid id)
        {
            var success = await _preScanLeadRepository.DeleteAsync(id);
            return Json(new { success });
        }

        // API: POST /PreScanLead/BulkDelete
        [HttpPost]
        public async Task<IActionResult> BulkDelete([FromBody] List<Guid> preScanLeadIds)
        {
            try
            {
                if (preScanLeadIds == null || !preScanLeadIds.Any())
                {
                    return BadRequest(new { success = false, message = "No leads selected for deletion" });
                }

                int deletedCount = 0;
                foreach (var preScanLeadId in preScanLeadIds)
                {
                    var result = await _preScanLeadRepository.DeleteAsync(preScanLeadId);
                    if (result)
                    {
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

        [HttpPost]
        public async Task<IActionResult> ConvertToLead(Guid id)
        {
            _logger.LogInformation($"ConvertToLead called for PreScanLead ID: {id}");
            
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Fetch and validate PreScanLead
                var preScanLead = await _preScanLeadRepository.GetByIdAsync(id);
                if (preScanLead == null)
                {
                    _logger.LogWarning($"PreScanLead not found: {id}");
                    return NotFound(new { message = "PreScanLead not found" });
                }

                _logger.LogInformation($"PreScanLead found. ContactPerson: {preScanLead.ContactPerson}, Email: {preScanLead.Email}, Phone: {preScanLead.Phone}");

                // 2. Check if already converted (duplicate conversion prevention)
                if (preScanLead.IsConverted)
                {
                    _logger.LogWarning($"PreScanLead already converted: {id}");
                    return BadRequest(new { message = "PreScanLead already converted" });
                }

                var campaign = await _campaignRepository.GetByIdAsync(preScanLead.CampaignId);
                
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
                _logger.LogInformation($"Generated LeadNumber: {leadNumber}");
                
                // 3. Create Lead entity
                var newLead = new Lead
                {
                    Id = preScanLead.Id,
                    OriginalPreScanId = preScanLead.Id,
                    LeadNumber = leadNumber,
                    CampaignId = preScanLead.CampaignId,
                    CampaignName = campaign?.CampaignName,
                    CompanyName = preScanLead.CompanyName ?? "Unknown Company",
                    ProductName = preScanLead.ProductName,
                    ProductCode = preScanLead.ProductCode,
                    ProductLogo = preScanLead.ProductLogo,
                    Employee = preScanLead.Employee?.ToString(),
                    OwnerName = preScanLead.OwnerName,
                    Designation = preScanLead.Designation,
                    LeadSource = preScanLead.LeadSource,
                    Demonstration = preScanLead.Demonstration,
                    Zone = preScanLead.Zone,
                    Area = preScanLead.Area,
                    LeadAssigned = preScanLead.LeadAssigned,
                    LeadType = preScanLead.LeadType,
                    StartDate = preScanLead.StartDate,
                    EndDate = preScanLead.EndDate,
                    Document = preScanLead.Document,
                    DocumentOriginalName = preScanLead.DocumentOriginalName,
                    LeadStatus = CRM.Core.Enums.LeadStatus.New, 
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    IsActive = true,
                    IsDeleted = false,
                    CompanyId = campaign?.CompanyId ?? Guid.Empty,
                    LeadProducts = campaign != null ? new List<LeadProduct> 
                    { 
                        new LeadProduct 
                        { 
                            ProductId = campaign.ProductId,
                            ProductName = preScanLead.ProductName,
                            ProductCode = preScanLead.ProductCode
                        } 
                    } : null
                };

                // 4. Create ContactPerson if name is non-empty after trimming
                var contactPersonName = preScanLead.ContactPerson?.Trim();
                _logger.LogInformation($"ContactPerson name after trim: '{contactPersonName}', IsNullOrEmpty: {string.IsNullOrEmpty(contactPersonName)}");
                
                if (!string.IsNullOrEmpty(contactPersonName))
                {
                    // Validate email format if provided
                    var email = preScanLead.Email?.Trim();
                    if (!string.IsNullOrEmpty(email) && !IsValidEmail(email))
                    {
                        _logger.LogWarning($"Invalid email format for PreScanLead {id}: {email}");
                        // Continue with invalid email but log warning
                    }
                    
                    var contact = new ContactPerson
                    {
                        Id = Guid.NewGuid(),
                        EntityType = CRM.Core.Enums.EntityType.Lead,
                        EntityId = newLead.Id,
                        Name = contactPersonName,
                        Designation = preScanLead.Designation?.Trim(),
                        Email = email,
                        Phone = preScanLead.Phone?.Trim(),
                        DateAdded = DateTime.UtcNow,
                        IsActive = true,
                        IsDeleted = false
                    };
                    
                    _logger.LogInformation($"Creating ContactPerson: Name={contact.Name}, Email={contact.Email}, Phone={contact.Phone}, EntityId={contact.EntityId}");
                    _context.ContactPersons.Add(contact);
                }
                else
                {
                    _logger.LogInformation($"Skipping ContactPerson creation - name is empty");
                }

                // 5. Add Lead directly to context (don't use repository to avoid premature SaveChanges)
                _context.Leads.Add(newLead);
                _logger.LogInformation($"Lead added to context with ID: {newLead.Id}");

                // 6. Update PreScanLead status
                preScanLead.IsConverted = true;
                preScanLead.ConvertedLeadId = newLead.Id;
                preScanLead.Status = CRM.Core.Enums.PreScanLeadStatus.Qualified;
                await _preScanLeadRepository.UpdateAsync(preScanLead);

                // 7. Save all changes and commit transaction (this saves Lead and ContactPerson together)
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                _logger.LogInformation($"Transaction committed successfully for PreScanLead {id}");
                return Json(new { success = true, message = "Lead converted successfully", leadId = newLead.Id });
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, $"Database error converting PreScanLead {id} to Lead: {ex.Message}");
                return Json(new { success = false, message = "Database error during conversion" });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, $"Error converting PreScanLead {id} to Lead: {ex.Message}");
                return Json(new { success = false, message = "Error converting lead: " + ex.Message });
            }
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        [HttpGet]
        public async Task<IActionResult> GetShareFormData()
        {
            var currentUserIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            Guid? currentUserId = null;
            if (Guid.TryParse(currentUserIdStr, out var parsedId))
            {
                currentUserId = parsedId;
            }

            // Get current user's CompanyId to filter employees by company
            var currentUser = await _context.Users.FindAsync(currentUserId);
            if (currentUser == null)
            {
                return Json(new { employees = new List<object>() });
            }
            var currentUserCompanyId = currentUser.CompanyId;

            var employees = await _context.Users
                .Where(u => !u.IsDeleted && u.IsActive && u.Id != currentUserId && u.CompanyId == currentUserCompanyId)
                .Select(u => new { id = u.Id, name = u.FullName })
                .ToListAsync();

            return Json(new { employees });
        }

        [HttpPost]
        public async Task<IActionResult> SharePreScanLead([FromBody] PreScanLeadAssignmentDto dto)
        {
            if (dto == null || dto.PreScanLeadId == Guid.Empty || dto.AssignedToUserIds == null || !dto.AssignedToUserIds.Any())
            {
                return BadRequest("Invalid sharing data. Please select at least one user.");
            }

            var preScanLead = await _preScanLeadRepository.GetByIdAsync(dto.PreScanLeadId);
            if (preScanLead == null)
            {
                return BadRequest("PreScanLead not found.");
            }

            // Get current user ID
            var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            Guid? assignedByUserId = null;
            if (!string.IsNullOrEmpty(currentUserId) && Guid.TryParse(currentUserId, out var userId))
            {
                assignedByUserId = userId;
            }

            // Create assignments for each selected user
            var assignments = new List<PreScanLeadAssignment>();
            var sharedAt = DateTime.UtcNow;
            
            // Parse Date Range if provided
            DateTime? startDate = null;
            DateTime? endDate = null;
            if (!string.IsNullOrEmpty(dto.DateRange))
            {
                var dates = dto.DateRange.Split(new[] { " to " }, StringSplitOptions.None);
                if (DateTime.TryParse(dates[0], out var start))
                {
                    startDate = DateTime.SpecifyKind(start, DateTimeKind.Utc);
                }
                if (dates.Length > 1 && DateTime.TryParse(dates[1], out var end))
                {
                    endDate = DateTime.SpecifyKind(end, DateTimeKind.Utc);
                }
            }
            
            foreach (var assignedToUserId in dto.AssignedToUserIds)
            {
                // Validation: Check if the Campaign is already shared with this user
                var alreadySharedViaCampaign = await _context.CampaignAssignments
                    .AnyAsync(ca => ca.CampaignId == preScanLead.CampaignId && ca.AssignedToUserId == assignedToUserId && !ca.IsDeleted);

                if (alreadySharedViaCampaign)
                {
                    continue; // Skip explicit sharing as they already have access via Campaign
                }

                var assignment = new PreScanLeadAssignment
                {
                    PreScanLeadId = dto.PreScanLeadId,
                    AssignedToUserId = assignedToUserId,
                    AssignedByUserId = assignedByUserId,
                    CompanyId = preScanLead.CompanyId,
                    StartDate = startDate,
                    EndDate = endDate,
                    IsActive = true,
                    DateAdded = sharedAt,
                    SharedAt = sharedAt
                };
                assignments.Add(assignment);
            }

            if (assignments.Any())
            {
                _context.PreScanLeadAssignments.AddRange(assignments);
                await _context.SaveChangesAsync();
            }

            return Json(new { success = true, count = assignments.Count });
        }

        private bool IsValidEmail(string email)
        {
            try
            {
                var addr = new System.Net.Mail.MailAddress(email);
                return addr.Address == email;
            }
            catch
            {
                return false;
            }
        }

        [HttpPost]
        public async Task<IActionResult> BulkAssign([FromBody] BulkAssignDto dto)
        {
            if (dto == null || dto.LeadIds == null || !dto.LeadIds.Any() || string.IsNullOrEmpty(dto.AssignedToUserId))
            {
                return BadRequest("Invalid assignment data.");
            }

            if (!Guid.TryParse(dto.AssignedToUserId, out Guid assignedToUserId))
            {
                return BadRequest("Invalid user ID.");
            }

            var currentUserIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            Guid? assignedByUserId = null;
            if (Guid.TryParse(currentUserIdStr, out var parsedId))
            {
                assignedByUserId = parsedId;
            }

            var assignments = new List<PreScanLeadAssignment>();
            var now = DateTime.UtcNow;

            foreach (var preScanLeadId in dto.LeadIds)
            {
                var preScanLead = await _context.PreScanLeads.FindAsync(preScanLeadId);
                if (preScanLead == null) continue;

                // Validation: Check if the Campaign is already shared with this user
                var alreadySharedViaCampaign = await _context.CampaignAssignments
                    .AnyAsync(ca => ca.CampaignId == preScanLead.CampaignId && ca.AssignedToUserId == assignedToUserId && !ca.IsDeleted);

                if (alreadySharedViaCampaign) continue;

                // Remove existing assignment
                var existing = await _context.PreScanLeadAssignments
                    .FirstOrDefaultAsync(a => a.PreScanLeadId == preScanLeadId && !a.IsDeleted);
                if (existing != null)
                {
                    existing.IsDeleted = true;
                    existing.DateDeleted = now;
                    _context.PreScanLeadAssignments.Update(existing);
                }

                var assignment = new PreScanLeadAssignment
                {
                    PreScanLeadId = preScanLeadId,
                    AssignedToUserId = assignedToUserId,
                    AssignedByUserId = assignedByUserId,
                    CompanyId = preScanLead.CompanyId,
                    SharedAt = now,
                    DateAdded = now,
                    DateUpdated = now,
                    IsActive = true,
                    IsDeleted = false
                };
                assignments.Add(assignment);
            }

            if (assignments.Any())
            {
                _context.PreScanLeadAssignments.AddRange(assignments);
                await _context.SaveChangesAsync();
            }

            return Json(new { success = true, count = assignments.Count });
        }

        // API: POST /PreScanLead/AssignPreScanLead
        [HttpPost]
        public async Task<IActionResult> AssignPreScanLead([FromBody] AssignPreScanLeadDto dto)
        {
            if (dto == null || dto.PreScanLeadId == Guid.Empty || dto.AssignedToUserId == Guid.Empty)
            {
                return BadRequest("Invalid assignment data. Please select a user.");
            }

            var preScanLead = await _context.PreScanLeads.FindAsync(dto.PreScanLeadId);
            if (preScanLead == null)
            {
                return BadRequest("PreScanLead not found.");
            }

            // Get current user ID
            var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            Guid? assignedByUserId = null;
            if (!string.IsNullOrEmpty(currentUserId) && Guid.TryParse(currentUserId, out var userId))
            {
                assignedByUserId = userId;
            }

            // Validation: Check if the Campaign is already shared with this user
            var alreadySharedViaCampaign = await _context.CampaignAssignments
                .AnyAsync(ca => ca.CampaignId == preScanLead.CampaignId && ca.AssignedToUserId == dto.AssignedToUserId && !ca.IsDeleted);

            if (alreadySharedViaCampaign)
            {
                return BadRequest("This user already has access to this lead via Campaign assignment.");
            }

            // Remove existing assignment if any
            var existingAssignment = await _context.PreScanLeadAssignments
                .FirstOrDefaultAsync(a => a.PreScanLeadId == dto.PreScanLeadId && !a.IsDeleted);
            
            if (existingAssignment != null)
            {
                existingAssignment.IsDeleted = true;
                existingAssignment.DateDeleted = DateTime.UtcNow;
                _context.PreScanLeadAssignments.Update(existingAssignment);
            }

            // Create new assignment
            var assignment = new PreScanLeadAssignment
            {
                PreScanLeadId = dto.PreScanLeadId,
                AssignedToUserId = dto.AssignedToUserId,
                AssignedByUserId = assignedByUserId,
                CompanyId = preScanLead.CompanyId,
                SharedAt = DateTime.UtcNow,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow,
                IsActive = true,
                IsDeleted = false
            };

            _context.PreScanLeadAssignments.Add(assignment);
            await _context.SaveChangesAsync();

            // Get assigned user name for response
            var assignedUser = await _context.Users.FindAsync(dto.AssignedToUserId);
            var assignedUserName = assignedUser?.FullName ?? "Unknown User";

            return Json(new { success = true, assignedTo = assignedUserName });
        }

        // API: POST /PreScanLead/UnassignPreScanLead
        [HttpPost]
        public async Task<IActionResult> UnassignPreScanLead([FromBody] Guid preScanLeadId)
        {
            if (preScanLeadId == Guid.Empty)
            {
                return BadRequest("Invalid PreScanLead ID.");
            }

            var assignment = await _context.PreScanLeadAssignments
                .FirstOrDefaultAsync(a => a.PreScanLeadId == preScanLeadId && !a.IsDeleted);
            
            if (assignment != null)
            {
                assignment.IsDeleted = true;
                assignment.DateDeleted = DateTime.UtcNow;
                _context.PreScanLeadAssignments.Update(assignment);
                await _context.SaveChangesAsync();
            }

            return Json(new { success = true });
        }
    }
}