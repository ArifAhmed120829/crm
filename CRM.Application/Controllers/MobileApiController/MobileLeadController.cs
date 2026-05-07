using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Security.Claims;
using CRM.Application.DTOs;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using CRM.DataAccess.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers.MobileApi
{
    [ApiController]
    [Route("api/mobile/leads")]
    [Produces("application/json")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class MobileLeadController : ControllerBase
    {
        private readonly ILeadRepository _leadRepository;
        private readonly AppDbContext _context;

        public MobileLeadController(ILeadRepository leadRepository, AppDbContext context)
        {
            _leadRepository = leadRepository;
            _context = context;
        }

        private Guid? GetCurrentUserId() =>
            Guid.TryParse(User.FindFirst("uid")?.Value
                ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
                out var id) ? id : null;

        private string? GetCurrentUserName() =>
            User.FindFirst("name")?.Value
            ?? User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;

        private string GetUserRole() =>
            User.FindFirst("role")?.Value
            ?? User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value
            ?? "";

        private bool IsSDR() => GetUserRole() == "SDR";

        private bool CanModifyLead(Lead lead)
        {
            var role = GetUserRole();
            bool privileged = role == "Admin" || role == "CMO" || role == "CSO";
            bool owner = !string.IsNullOrEmpty(lead.LeadAssigned) && lead.LeadAssigned == GetCurrentUserName();
            return privileged || owner;
        }

        /// <summary>Get all leads for current company</summary>
        [HttpGet]
        public async Task<IActionResult> GetLeads(
            [FromQuery] string? search = null,
            [FromQuery] string? leadType = null,
            [FromQuery] string? leadAssigned = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            try
            {
                var companyIdClaim = User.FindFirst("cid")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var query = _context.Leads
                    .Include(l => l.LeadProducts)
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId))
                    .AsQueryable();

                if (IsSDR())
                {
                    var userName = GetCurrentUserName();
                    var userId = GetCurrentUserId()?.ToString();
                    query = query.Where(l => l.LeadAssigned == userName || l.CreatedByUserId == userId);
                }

                if (!string.IsNullOrEmpty(search))
                    query = query.Where(l => l.CompanyName!.Contains(search) || l.OwnerName!.Contains(search));

                if (!string.IsNullOrEmpty(leadAssigned))
                    query = query.Where(l => l.LeadAssigned == leadAssigned);

                var total = await query.CountAsync();
                var leads = await query
                    .OrderByDescending(l => l.DateAdded)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                var leadIds = leads.Select(l => l.Id).ToList();
                var contacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Lead && leadIds.Contains(cp.EntityId) && !cp.IsDeleted)
                    .ToListAsync();

                var result = leads.Select(l =>
                {
                    var lContacts = contacts.Where(c => c.EntityId == l.Id).ToList();
                    var products = l.LeadProducts?.ToList() ?? new();
                    string stageName = "";
                    if (l.Pipeline?.Stage != null)
                    {
                        var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                            stageName = stages[l.CurrentStage].Trim();
                    }
                    return new
                    {
                        id = l.Id,
                        leadNumber = l.LeadNumber,
                        companyName = l.CompanyName,
                        ownerName = l.OwnerName,
                        leadAssigned = l.LeadAssigned,
                        leadType = l.LeadType?.ToString(),
                        leadStatus = l.LeadStatus?.ToString(),
                        currentStage = stageName,
                        pipelineName = l.Pipeline?.Name,
                        amount = l.Amount,
                        startDate = l.StartDate,
                        endDate = l.EndDate,
                        topPriority = l.TopPriority,
                        followUp = l.FollowUp,
                        zone = l.Zone,
                        area = l.Area,
                        totalLeadScore = l.TotalLeadScore,
                        leadScoreBand = l.LeadScoreBand,
                        isClosed = l.IsClosed,
                        closedStatus = l.ClosedStatus,
                        dateAdded = l.DateAdded,
                        products = products.Select(p => new { p.ProductName, p.ProductCode }),
                        contacts = lContacts.Select(c => new { c.Name, c.Designation, c.Email, c.Phone })
                    };
                });

                return Ok(new { success = true, total, page, pageSize, data = result });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get single lead by ID</summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetLead(Guid id)
        {
            try
            {
                var lead = await _context.Leads
                    .Include(l => l.LeadProducts)
                    .Include(l => l.Pipeline)
                    .FirstOrDefaultAsync(l => l.Id == id && !l.IsDeleted);

                if (lead == null)
                    return NotFound(new { success = false, message = "Lead not found" });

                var contacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Lead && cp.EntityId == id && !cp.IsDeleted)
                    .ToListAsync();

                var proposalDocs = await _context.ProposalDocuments
                    .Where(pd => pd.LeadId == id && !pd.IsDeleted)
                    .ToListAsync();

                string stageName = "";
                if (lead.Pipeline?.Stage != null)
                {
                    var stages = lead.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    if (lead.CurrentStage >= 0 && lead.CurrentStage < stages.Length)
                        stageName = stages[lead.CurrentStage].Trim();
                }

                return Ok(new
                {
                    success = true,
                    data = new
                    {
                        id = lead.Id,
                        leadNumber = lead.LeadNumber,
                        companyName = lead.CompanyName,
                        ownerName = lead.OwnerName,
                        designation = lead.Designation,
                        employee = lead.Employee,
                        leadAssigned = lead.LeadAssigned,
                        leadType = lead.LeadType?.ToString(),
                        leadStatus = lead.LeadStatus?.ToString(),
                        currentStage = stageName,
                        currentStageIndex = lead.CurrentStage,
                        pipelineId = lead.PipelineId,
                        pipelineName = lead.Pipeline?.Name,
                        pipelineStages = lead.Pipeline?.Stage?.Split(',').Select(s => s.Trim()),
                        amount = lead.Amount,
                        startDate = lead.StartDate,
                        endDate = lead.EndDate,
                        leadSource = lead.LeadSource,
                        campaignName = lead.CampaignName,
                        demonstration = lead.Demonstration,
                        topPriority = lead.TopPriority,
                        proposalSubmitted = lead.ProposalSubmitted,
                        followUp = lead.FollowUp,
                        query = lead.Query,
                        schemeAttendee = lead.SchemeAttendee,
                        zone = lead.Zone,
                        area = lead.Area,
                        isClosed = lead.IsClosed,
                        closedStatus = lead.ClosedStatus,
                        closedDate = lead.ClosedDate,
                        landExpandNumber = lead.LandExpandNumber,
                        totalLeadScore = lead.TotalLeadScore,
                        firmographicScore = lead.FirmographicScore,
                        behavioralScore = lead.BehavioralScore,
                        leadScoreBand = lead.LeadScoreBand,
                        dateAdded = lead.DateAdded,
                        products = lead.LeadProducts?.Select(p => new { p.ProductId, p.ProductName, p.ProductCode }),
                        contacts = contacts.Select(c => new { c.Id, c.Name, c.Designation, c.Email, c.Phone }),
                        proposalDocuments = proposalDocs.Select(d => new { d.Id, d.DocumentId, d.OriginalFileName, d.UploadedDate })
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Create a new lead</summary>
        [HttpPost]
        public async Task<IActionResult> CreateLead([FromBody] MobileCreateLeadRequest dto)
        {
            try
            {
                var companyIdClaim = User.FindFirst("cid")?.Value;
                if (!Guid.TryParse(companyIdClaim, out Guid companyId))
                    return BadRequest(new { success = false, message = "Company not found" });

                var lastLead = await _context.Leads
                    .Where(l => !l.IsDeleted && l.LeadNumber != null)
                    .OrderByDescending(l => l.DateAdded)
                    .FirstOrDefaultAsync();

                int nextNum = 1;
                if (lastLead?.LeadNumber != null && int.TryParse(lastLead.LeadNumber.Replace("L-", ""), out int last))
                    nextNum = last + 1;

                var lead = new Lead
                {
                    CompanyId = companyId,
                    LeadNumber = $"L-{nextNum:D5}",
                    CreatedByUserId = GetCurrentUserId()?.ToString(),
                    CompanyName = dto.CompanyName,
                    OwnerName = dto.OwnerName,
                    Designation = dto.Designation,
                    Employee = dto.Employee,
                    LeadSource = dto.LeadSource,
                    CampaignName = dto.CampaignName,
                    Demonstration = dto.Demonstration,
                    Zone = dto.Zone,
                    Area = dto.Area,
                    TopPriority = dto.TopPriority,
                    LeadAssigned = dto.LeadAssigned,
                    LeadType = dto.LeadType,
                    LeadStatus = dto.LeadStatus,
                    FollowUp = dto.FollowUp,
                    Query = dto.Query,
                    Amount = dto.Amount,
                    PipelineId = dto.PipelineId,
                    StartDate = dto.StartDate,
                    EndDate = dto.EndDate,
                    CurrentStage = 0,
                    CurrentStageEnteredAt = DateTime.UtcNow
                };

                var created = await _leadRepository.CreateAsync(lead);

                // Save contacts
                if (dto.Contacts?.Any() == true)
                {
                    var contactEntities = dto.Contacts.Select(c => new ContactPerson
                    {
                        EntityType = CRM.Core.Enums.EntityType.Lead,
                        EntityId = created.Id,
                        Name = c.Name,
                        Designation = c.Designation,
                        Email = c.Email,
                        Phone = c.Phone
                    }).ToList();
                    _context.ContactPersons.AddRange(contactEntities);
                    await _context.SaveChangesAsync();
                }

                return Ok(new { success = true, message = "Lead created", leadId = created.Id, leadNumber = created.LeadNumber });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Update lead stage</summary>
        [HttpPut("{id}/stage")]
        public async Task<IActionResult> UpdateStage(Guid id, [FromBody] MobileUpdateStageRequest dto)
        {
            try
            {
                var lead = await _context.Leads.Include(l => l.Pipeline).FirstOrDefaultAsync(l => l.Id == id);
                if (lead == null) return NotFound(new { success = false, message = "Lead not found" });
                if (!CanModifyLead(lead)) return Forbid();

                lead.CurrentStage = dto.Stage;
                lead.CurrentStageEnteredAt = DateTime.UtcNow;
                await _leadRepository.UpdateAsync(lead);

                return Ok(new { success = true, message = "Stage updated" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Close lead as Win or Lose</summary>
        [HttpPut("{id}/close")]
        public async Task<IActionResult> CloseLead(Guid id, [FromBody] MobileCloseLeadRequest dto)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(id);
                if (lead == null) return NotFound(new { success = false, message = "Lead not found" });
                if (!CanModifyLead(lead)) return Forbid();

                lead.IsClosed = true;
                lead.ClosedStatus = dto.Status;
                lead.ClosedDescription = dto.Description;
                lead.ClosedDate = DateTime.UtcNow;
                lead.LeadStatus = dto.Status == "Win"
                    ? CRM.Core.Enums.LeadStatus.ClosedWon
                    : CRM.Core.Enums.LeadStatus.ClosedLost;

                await _leadRepository.UpdateAsync(lead);
                return Ok(new { success = true, message = "Lead closed", status = dto.Status });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Delete a lead</summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteLead(Guid id)
        {
            try
            {
                var role = GetUserRole();
                if (role != "Admin" && role != "CMO" && role != "CSO")
                    return Forbid();

                var lead = await _leadRepository.GetByIdAsync(id);
                if (lead == null) return NotFound(new { success = false, message = "Lead not found" });

                lead.IsDeleted = true;
                lead.DateDeleted = DateTime.UtcNow;
                await _leadRepository.UpdateAsync(lead);

                return Ok(new { success = true, message = "Lead deleted" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get all activities for a lead</summary>
        [HttpGet("{id}/activities")]
        public async Task<IActionResult> GetActivities(Guid id)
        {
            try
            {
                var meetings = await _context.Meetings
                    .Include(m => m.Tags)
                    .Where(m => m.LeadId == id && !m.IsDeleted)
                    .OrderByDescending(m => m.MeetingDate)
                    .ToListAsync();

                var calls = await _context.Calls
                    .Include(c => c.Tags)
                    .Where(c => c.LeadId == id && !c.IsDeleted)
                    .OrderByDescending(c => c.CallDate)
                    .ToListAsync();

                var tasks = await _context.Tasks
                    .Include(t => t.Tags)
                    .Where(t => t.LeadId == id && !t.IsDeleted)
                    .OrderByDescending(t => t.StartDate)
                    .ToListAsync();

                var locations = await _context.Locations
                    .Include(l => l.Tags)
                    .Where(l => l.LeadId == id && !l.IsDeleted)
                    .OrderByDescending(l => l.StartDate)
                    .ToListAsync();

                var emails = await _context.EmailActivities
                    .Where(e => e.LeadId == id && !e.IsDeleted)
                    .OrderByDescending(e => e.DateAdded)
                    .ToListAsync();

                // Batch load all activity IDs for participants and comment counts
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

                var participants = await _context.ActivityParticipants
                    .Where(p => allActivityIds.Contains(p.ActivityId) && !p.IsDeleted)
                    .Select(p => new { p.ActivityId, p.UserId, p.UserFullName })
                    .ToListAsync();

                // User lookup for updatedBy
                var allUserIds = new HashSet<string>();
                foreach (var m in meetings) if (!string.IsNullOrEmpty(m.UpdatedByUserId)) allUserIds.Add(m.UpdatedByUserId);
                foreach (var c in calls)    if (!string.IsNullOrEmpty(c.UpdatedByUserId)) allUserIds.Add(c.UpdatedByUserId);
                foreach (var t in tasks)    if (!string.IsNullOrEmpty(t.UpdatedByUserId)) allUserIds.Add(t.UpdatedByUserId);
                foreach (var l in locations) if (!string.IsNullOrEmpty(l.UpdatedByUserId)) allUserIds.Add(l.UpdatedByUserId);
                foreach (var e in emails)   if (!string.IsNullOrEmpty(e.UpdatedByUserId)) allUserIds.Add(e.UpdatedByUserId);

                var userGuids = allUserIds.Where(s => Guid.TryParse(s, out _)).Select(Guid.Parse).ToList();
                var userLookup = await _context.Users
                    .Where(u => userGuids.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id.ToString(), u => u.FullName ?? "Unknown");

                var result = new List<object>();

                result.AddRange(meetings.Select(m => (object)new
                {
                    m.Id,
                    type = "Meeting",
                    subject = m.Subject,
                    date = (DateTime?)m.MeetingDate,
                    isActive = m.IsActive,
                    m.DateAdded,
                    m.DateUpdated,
                    updatedByName = m.UpdatedByUserId != null && userLookup.TryGetValue(m.UpdatedByUserId, out var mu) ? mu : null,
                    createdByUserId = m.CreatedByUserId,
                    description = m.Comments,
                    isReminderSet = m.IsReminderSet,
                    reminderTime = m.ReminderTime,
                    contactPersonId = m.ContactPersonId,
                    contactPersonName = m.ContactPersonName,
                    tags = m.Tags?.Select(t => new { t.Id, t.Name }).ToList(),
                    commentCount = commentCounts.TryGetValue(m.Id, out var mc) ? mc : 0,
                    participants = participants.Where(p => p.ActivityId == m.Id).Select(p => new { p.UserId, p.UserFullName }).ToList()
                }));

                result.AddRange(calls.Select(c => (object)new
                {
                    c.Id,
                    type = "Call",
                    subject = c.Subject,
                    date = (DateTime?)c.CallDate,
                    isActive = c.IsActive,
                    c.DateAdded,
                    c.DateUpdated,
                    updatedByName = c.UpdatedByUserId != null && userLookup.TryGetValue(c.UpdatedByUserId, out var cu) ? cu : null,
                    createdByUserId = c.CreatedByUserId,
                    description = c.Comments,
                    isReminderSet = c.IsReminderSet,
                    reminderTime = c.ReminderTime,
                    contactPersonId = c.ContactPersonId,
                    contactPersonName = c.ContactPersonName,
                    tags = c.Tags?.Select(t => new { t.Id, t.Name }).ToList(),
                    commentCount = commentCounts.TryGetValue(c.Id, out var cc) ? cc : 0,
                    participants = participants.Where(p => p.ActivityId == c.Id).Select(p => new { p.UserId, p.UserFullName }).ToList()
                }));

                result.AddRange(tasks.Select(t => (object)new
                {
                    t.Id,
                    type = "Task",
                    subject = t.Subject ?? t.TaskName,
                    date = t.EndDate,
                    isActive = t.IsActive,
                    t.DateAdded,
                    t.DateUpdated,
                    updatedByName = t.UpdatedByUserId != null && userLookup.TryGetValue(t.UpdatedByUserId, out var tu) ? tu : null,
                    createdByUserId = t.CreatedByUserId,
                    description = t.Description,
                    startDate = t.StartDate,
                    endDate = t.EndDate,
                    isReminderSet = t.IsReminderSet,
                    reminderTime = t.ReminderTime,
                    recurrenceRule = t.RecurrenceRule,
                    contactPersonId = t.ContactPersonId,
                    contactPersonName = t.ContactPersonName,
                    tags = t.Tags?.Select(tg => new { tg.Id, tg.Name }).ToList(),
                    commentCount = commentCounts.TryGetValue(t.Id, out var tc) ? tc : 0,
                    participants = participants.Where(p => p.ActivityId == t.Id).Select(p => new { p.UserId, p.UserFullName }).ToList()
                }));

                result.AddRange(locations.Select(l => (object)new
                {
                    l.Id,
                    type = "SiteVisit",
                    subject = l.LocationName,
                    date = l.StartDate,
                    isActive = l.IsActive,
                    l.DateAdded,
                    l.DateUpdated,
                    updatedByName = l.UpdatedByUserId != null && userLookup.TryGetValue(l.UpdatedByUserId, out var lu) ? lu : null,
                    createdByUserId = l.CreatedByUserId,
                    description = l.Description,
                    startDate = l.StartDate,
                    endDate = l.EndDate,
                    isReminderSet = l.IsReminderSet,
                    reminderTime = l.ReminderTime,
                    contactPersonId = l.ContactPersonId,
                    contactPersonName = l.ContactPersonName,
                    tags = l.Tags?.Select(t => new { t.Id, t.Name }).ToList(),
                    commentCount = commentCounts.TryGetValue(l.Id, out var lc) ? lc : 0,
                    participants = participants.Where(p => p.ActivityId == l.Id).Select(p => new { p.UserId, p.UserFullName }).ToList()
                }));

                result.AddRange(emails.Select(e => (object)new
                {
                    e.Id,
                    type = "Email",
                    subject = e.Subject,
                    date = (DateTime?)e.DateAdded,
                    isActive = e.IsActive,
                    e.DateAdded,
                    e.DateUpdated,
                    updatedByName = e.UpdatedByUserId != null && userLookup.TryGetValue(e.UpdatedByUserId, out var eu) ? eu : null,
                    createdByUserId = e.CreatedByUserId,
                    recipients = e.Recipients,
                    bodyHtml = e.BodyHtml,
                    commentCount = commentCounts.TryGetValue(e.Id, out var ec) ? ec : 0,
                    participants = participants.Where(p => p.ActivityId == e.Id).Select(p => new { p.UserId, p.UserFullName }).ToList()
                }));

                return Ok(new { success = true, total = result.Count, data = result });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get activity comments</summary>
        [HttpGet("activities/{activityId}/comments")]
        public async Task<IActionResult> GetComments(Guid activityId, [FromQuery] string activityType = "")
        {
            try
            {
                var comments = await _context.ActivityComments
                    .Where(c => c.ActivityId == activityId && !c.IsDeleted)
                    .OrderBy(c => c.DateAdded)
                    .Select(c => new { c.Id, c.Message, c.SenderName, c.SenderRole, c.DateAdded, c.NextAction, c.NextActionDate })
                    .ToListAsync();

                return Ok(new { success = true, data = comments });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Add comment to activity</summary>
        [HttpPost("activities/{activityId}/comments")]
        public async Task<IActionResult> AddComment(Guid activityId, [FromBody] MobileAddCommentRequest dto)
        {
            try
            {
                var companyIdClaim = User.FindFirst("cid")?.Value;
                if (!Guid.TryParse(companyIdClaim, out Guid companyId))
                    return BadRequest(new { success = false, message = "Company not found" });

                var comment = new ActivityComment
                {
                    Id = Guid.NewGuid(),
                    ActivityId = activityId,
                    ActivityType = dto.ActivityType,
                    Message = dto.Message,
                    SenderUserId = GetCurrentUserId()?.ToString(),
                    SenderName = GetCurrentUserName(),
                    SenderRole = GetUserRole(),
                    CompanyId = companyId,
                    DateAdded = DateTime.UtcNow,
                    NextAction = dto.NextAction,
                    NextActionDate = dto.NextActionDate
                };

                _context.ActivityComments.Add(comment);
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Comment added", data = new { comment.Id, comment.Message, comment.SenderName, comment.DateAdded } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get qualification data (MEDDIC, BANT, ANUM, SPIN, WhyQuestion)</summary>
        [HttpGet("{id}/qualification")]
        public async Task<IActionResult> GetQualification(Guid id)
        {
            try
            {
                var meddic = await _context.Meddics.Where(m => m.LeadId == id && !m.IsDeleted)
                    .Select(m => new { m.Id, m.Category, m.SubCategory, m.Answer }).ToListAsync();
                var bant = await _context.Bants.Where(b => b.LeadId == id && !b.IsDeleted)
                    .Select(b => new { b.Id, b.Category, b.SubCategory, b.Answer }).ToListAsync();
                var anum = await _context.Anums.Where(a => a.LeadId == id && !a.IsDeleted)
                    .Select(a => new { a.Id, a.Category, a.SubCategory, a.Answer }).ToListAsync();
                var spin = await _context.SpinSellings.Where(s => s.LeadId == id && !s.IsDeleted)
                    .Select(s => new { s.Id, s.Category, s.SubCategory, s.Answer }).ToListAsync();
                var why = await _context.WhyQuestions.Where(w => w.LeadId == id && !w.IsDeleted)
                    .Select(w => new { w.Id, w.Category, w.SubCategory, w.Answer }).ToListAsync();

                return Ok(new { success = true, data = new { meddic, bant, anum, spin, whyQuestion = why } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get lead share/assignment history</summary>
        [HttpGet("{id}/share-history")]
        public async Task<IActionResult> GetShareHistory(Guid id)
        {
            try
            {
                var history = await _context.LeadShares
                    .Where(ls => ls.LeadId == id && !ls.IsDeleted)
                    .OrderByDescending(ls => ls.SharedDate)
                    .Select(ls => new { ls.Id, ls.SharedByUserName, ls.SharedWithUserName, ls.SharedDate, ls.Note })
                    .ToListAsync();

                return Ok(new { success = true, data = history });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Assign/share lead to another user</summary>
        [HttpPost("{id}/assign")]
        public async Task<IActionResult> AssignLead(Guid id, [FromBody] MobileAssignLeadRequest dto)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(id);
                if (lead == null)
                    return NotFound(new { success = false, message = "Lead not found" });

                var currentUserId = GetCurrentUserId();
                var currentUserName = GetCurrentUserName();

                if (currentUserId == null)
                    return Unauthorized(new { success = false, message = "Invalid session" });

                // Update lead assignment
                lead.LeadAssigned = dto.AssignedToUserName;
                lead.LeadAssignedUserId = dto.AssignedToUserId;
                lead.DateUpdated = DateTime.UtcNow;
                await _leadRepository.UpdateAsync(lead);

                // Create lead share record
                var leadShare = new LeadShare
                {
                    LeadId = id,
                    SharedByUserId = currentUserId.Value,
                    SharedByUserName = currentUserName ?? "Unknown",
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

                // Create notification for assigned user
                var notification = new Notification
                {
                    UserId = dto.AssignedToUserId,
                    Title = "Lead Assigned To You",
                    Message = $"{currentUserName ?? "Someone"} has assigned you a lead: {lead.CompanyName}",
                    Type = "LeadShare",
                    RelatedEntityId = id,
                    ActionUrl = $"/Lead/Pipeline/{id}",
                    IsRead = false,
                    CompanyId = lead.CompanyId,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    IsActive = true,
                    IsDeleted = false
                };
                _context.Notifications.Add(notification);

                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = $"Lead assigned to {dto.AssignedToUserName}" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Update lead closed status (Win/Lose description)</summary>
        [HttpPut("{id}/closed-status")]
        public async Task<IActionResult> UpdateClosedStatus(Guid id, [FromBody] MobileUpdateClosedStatusRequest dto)
        {
            try
            {
                var lead = await _leadRepository.GetByIdAsync(id);
                if (lead == null) return NotFound(new { success = false, message = "Lead not found" });
                if (!CanModifyLead(lead)) return Forbid();

                lead.ClosedStatus = dto.ClosedStatus;
                lead.ClosedDescription = dto.ClosedDescription;
                lead.DateUpdated = DateTime.UtcNow;
                await _leadRepository.UpdateAsync(lead);

                return Ok(new { success = true, message = "Closed status updated" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get contact persons for a lead</summary>
        [HttpGet("{id}/contacts")]
        public async Task<IActionResult> GetContactPersons(Guid id)
        {
            try
            {
                var contacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Lead && cp.EntityId == id && !cp.IsDeleted && cp.IsActive)
                    .OrderBy(cp => cp.Name)
                    .Select(cp => new { cp.Id, cp.Name, cp.Designation, cp.Email, cp.Phone })
                    .ToListAsync();

                return Ok(new { success = true, data = contacts });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get won leads</summary>
        [HttpGet("won")]
        public async Task<IActionResult> GetWonLeads([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            try
            {
                var companyIdClaim = User.FindFirst("cid")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var query = _context.Leads
                    .Include(l => l.LeadProducts)
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.LeadStatus == CRM.Core.Enums.LeadStatus.ClosedWon
                        && (companyId == null || l.CompanyId == companyId));

                var total = await query.CountAsync();
                var leads = await query
                    .OrderByDescending(l => l.DateAdded)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                var leadIds = leads.Select(l => l.Id).ToList();
                var contacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Lead && leadIds.Contains(cp.EntityId) && !cp.IsDeleted)
                    .ToListAsync();

                var result = leads.Select(l =>
                {
                    var lContacts = contacts.Where(c => c.EntityId == l.Id).ToList();
                    var products = l.LeadProducts?.ToList() ?? new();
                    string stageName = "";
                    if (l.Pipeline?.Stage != null)
                    {
                        var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                            stageName = stages[l.CurrentStage].Trim();
                    }
                    return new
                    {
                        id = l.Id,
                        leadNumber = l.LeadNumber,
                        landExpandNumber = l.LandExpandNumber,
                        companyName = l.CompanyName,
                        ownerName = l.OwnerName,
                        leadAssigned = l.LeadAssigned,
                        currentStage = stageName,
                        pipelineName = l.Pipeline?.Name,
                        amount = l.Amount,
                        closedDate = l.ClosedDate,
                        dateAdded = l.DateAdded,
                        products = products.Select(p => new { p.ProductName, p.ProductCode }),
                        contacts = lContacts.Select(c => new { c.Name, c.Designation, c.Email, c.Phone })
                    };
                });

                return Ok(new { success = true, total, page, pageSize, data = result });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Create a meeting activity for a lead</summary>
        [HttpPost("{id}/activities/meeting")]
        public async Task<IActionResult> CreateMeeting(Guid id, [FromBody] MobileCreateMeetingRequest dto)
        {
            try
            {
                var lead = await _context.Leads.FindAsync(id);
                if (lead == null) return NotFound(new { success = false, message = "Lead not found" });

                var meeting = new Meeting
                {
                    Id = Guid.NewGuid(),
                    LeadId = id,
                    CompanyId = lead.CompanyId,
                    Subject = dto.Subject ?? "Meeting",
                    Comments = dto.Comments,
                    MeetingDate = dto.MeetingDate ?? DateTime.UtcNow,
                    IsReminderSet = dto.IsReminderSet,
                    ReminderTime = dto.IsReminderSet ? dto.ReminderTime : null,
                    ContactPersonId = dto.ContactPersonId,
                    ContactPersonName = dto.ContactPersonName,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    CreatedByUserId = GetCurrentUserId()?.ToString(),
                    UpdatedByUserId = GetCurrentUserId()?.ToString()
                };

                if (dto.TagIds?.Any() == true)
                    meeting.Tags = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).ToListAsync();

                _context.Meetings.Add(meeting);

                if (dto.ParticipantIds?.Any() == true)
                    await SaveMobileParticipantsAsync(meeting.Id, "Meeting", dto.ParticipantIds, lead.CompanyId);

                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Meeting created", data = new { meeting.Id, meeting.Subject, meeting.MeetingDate, type = "Meeting" } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Create a call activity for a lead</summary>
        [HttpPost("{id}/activities/call")]
        public async Task<IActionResult> CreateCall(Guid id, [FromBody] MobileCreateCallRequest dto)
        {
            try
            {
                var lead = await _context.Leads.FindAsync(id);
                if (lead == null) return NotFound(new { success = false, message = "Lead not found" });

                var call = new Call
                {
                    Id = Guid.NewGuid(),
                    LeadId = id,
                    CompanyId = lead.CompanyId,
                    Subject = dto.Subject ?? "Call",
                    Comments = dto.Comments,
                    CallDate = dto.CallDate ?? DateTime.UtcNow,
                    IsReminderSet = dto.IsReminderSet,
                    ReminderTime = dto.IsReminderSet ? dto.ReminderTime : null,
                    ContactPersonId = dto.ContactPersonId,
                    ContactPersonName = dto.ContactPersonName,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    CreatedByUserId = GetCurrentUserId()?.ToString(),
                    UpdatedByUserId = GetCurrentUserId()?.ToString()
                };

                if (dto.TagIds?.Any() == true)
                    call.Tags = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).ToListAsync();

                _context.Calls.Add(call);

                if (dto.ParticipantIds?.Any() == true)
                    await SaveMobileParticipantsAsync(call.Id, "Call", dto.ParticipantIds, lead.CompanyId);

                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Call created", data = new { call.Id, call.Subject, call.CallDate, type = "Call" } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Create a task activity for a lead</summary>
        [HttpPost("{id}/activities/task")]
        public async Task<IActionResult> CreateTask(Guid id, [FromBody] MobileCreateTaskRequest dto)
        {
            try
            {
                var lead = await _context.Leads.FindAsync(id);
                if (lead == null) return NotFound(new { success = false, message = "Lead not found" });

                var task = new NewTask
                {
                    Id = Guid.NewGuid(),
                    LeadId = id,
                    CompanyId = lead.CompanyId,
                    TaskName = dto.TaskName ?? "Task",
                    Subject = dto.Subject,
                    Description = dto.Description,
                    StartDate = dto.StartDate ?? DateTime.UtcNow,
                    EndDate = dto.EndDate,
                    IsReminderSet = dto.IsReminderSet,
                    ReminderTime = dto.IsReminderSet ? dto.ReminderTime : null,
                    RecurrenceRule = dto.RecurrenceRule,
                    ContactPersonId = dto.ContactPersonId,
                    ContactPersonName = dto.ContactPersonName,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    CreatedByUserId = GetCurrentUserId()?.ToString(),
                    UpdatedByUserId = GetCurrentUserId()?.ToString()
                };

                if (dto.TagIds?.Any() == true)
                    task.Tags = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).ToListAsync();

                _context.Tasks.Add(task);

                if (dto.ParticipantIds?.Any() == true)
                    await SaveMobileParticipantsAsync(task.Id, "Task", dto.ParticipantIds, lead.CompanyId);

                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Task created", data = new { task.Id, task.TaskName, task.EndDate, type = "Task" } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Create an email activity for a lead</summary>
        [HttpPost("{id}/activities/email")]
        public async Task<IActionResult> CreateEmail(Guid id, [FromBody] MobileCreateEmailRequest dto)
        {
            try
            {
                var lead = await _context.Leads.FindAsync(id);
                if (lead == null) return NotFound(new { success = false, message = "Lead not found" });

                var email = new EmailActivity
                {
                    Id = Guid.NewGuid(),
                    LeadId = id,
                    CompanyId = lead.CompanyId,
                    Subject = dto.Subject ?? "Email",
                    BodyHtml = dto.BodyHtml,
                    Recipients = dto.Recipients,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    CreatedByUserId = GetCurrentUserId()?.ToString(),
                    UpdatedByUserId = GetCurrentUserId()?.ToString()
                };

                _context.EmailActivities.Add(email);

                if (dto.ParticipantIds?.Any() == true)
                    await SaveMobileParticipantsAsync(email.Id, "Email", dto.ParticipantIds, lead.CompanyId);

                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Email activity created", data = new { email.Id, email.Subject, type = "Email" } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Create a site visit activity for a lead</summary>
        [HttpPost("{id}/activities/site-visit")]
        public async Task<IActionResult> CreateSiteVisit(Guid id, [FromBody] MobileCreateSiteVisitRequest dto)
        {
            try
            {
                var lead = await _context.Leads.FindAsync(id);
                if (lead == null) return NotFound(new { success = false, message = "Lead not found" });

                var location = new Location
                {
                    Id = Guid.NewGuid(),
                    LeadId = id,
                    CompanyId = lead.CompanyId,
                    LocationName = dto.LocationName ?? "Site Visit",
                    Description = dto.Description,
                    StartDate = dto.StartDate ?? DateTime.UtcNow,
                    EndDate = dto.EndDate,
                    IsReminderSet = dto.IsReminderSet,
                    ReminderTime = dto.IsReminderSet ? dto.ReminderTime : null,
                    ContactPersonId = dto.ContactPersonId,
                    ContactPersonName = dto.ContactPersonName,
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    CreatedByUserId = GetCurrentUserId()?.ToString(),
                    UpdatedByUserId = GetCurrentUserId()?.ToString()
                };

                if (dto.TagIds?.Any() == true)
                    location.Tags = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).ToListAsync();

                _context.Locations.Add(location);

                if (dto.ParticipantIds?.Any() == true)
                    await SaveMobileParticipantsAsync(location.Id, "Location", dto.ParticipantIds, lead.CompanyId);

                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Site visit created", data = new { location.Id, location.LocationName, location.StartDate, type = "SiteVisit" } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Update an existing activity (Meeting, Call, Task, SiteVisit, Email)</summary>
        [HttpPut("activities/{activityId}")]
        public async Task<IActionResult> UpdateActivity(Guid activityId, [FromBody] MobileUpdateActivityRequest dto)
        {
            try
            {
                var now = DateTime.UtcNow;
                var userId = GetCurrentUserId()?.ToString();

                switch (dto.Type?.ToLower())
                {
                    case "meeting":
                        var meeting = await _context.Meetings.Include(m => m.Tags)
                            .FirstOrDefaultAsync(m => m.Id == activityId && !m.IsDeleted);
                        if (meeting == null) return NotFound(new { success = false, message = "Meeting not found" });

                        meeting.Subject = dto.Subject ?? meeting.Subject;
                        meeting.Comments = dto.Description;
                        if (dto.StartDate.HasValue) meeting.MeetingDate = dto.StartDate.Value;
                        meeting.IsReminderSet = dto.IsReminderSet;
                        meeting.ReminderTime = dto.IsReminderSet ? dto.ReminderTime : null;
                        meeting.ContactPersonId = dto.ContactPersonId;
                        meeting.ContactPersonName = dto.ContactPersonName;
                        if (dto.TagIds != null)
                            meeting.Tags = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).ToListAsync();
                        meeting.DateUpdated = now;
                        meeting.UpdatedByUserId = userId;
                        _context.Meetings.Update(meeting);
                        break;

                    case "call":
                        var call = await _context.Calls.Include(c => c.Tags)
                            .FirstOrDefaultAsync(c => c.Id == activityId && !c.IsDeleted);
                        if (call == null) return NotFound(new { success = false, message = "Call not found" });

                        call.Subject = dto.Subject ?? call.Subject;
                        call.Comments = dto.Description;
                        if (dto.StartDate.HasValue) call.CallDate = dto.StartDate.Value;
                        call.IsReminderSet = dto.IsReminderSet;
                        call.ReminderTime = dto.IsReminderSet ? dto.ReminderTime : null;
                        call.ContactPersonId = dto.ContactPersonId;
                        call.ContactPersonName = dto.ContactPersonName;
                        if (dto.TagIds != null)
                            call.Tags = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).ToListAsync();
                        call.DateUpdated = now;
                        call.UpdatedByUserId = userId;
                        _context.Calls.Update(call);
                        break;

                    case "task":
                        var task = await _context.Tasks.Include(t => t.Tags)
                            .FirstOrDefaultAsync(t => t.Id == activityId && !t.IsDeleted);
                        if (task == null) return NotFound(new { success = false, message = "Task not found" });

                        task.Subject = dto.Subject ?? task.Subject;
                        task.Description = dto.Description;
                        if (dto.StartDate.HasValue) task.StartDate = dto.StartDate;
                        task.EndDate = dto.EndDate ?? task.EndDate;
                        task.IsReminderSet = dto.IsReminderSet;
                        task.ReminderTime = dto.IsReminderSet ? dto.ReminderTime : null;
                        task.RecurrenceRule = dto.RecurrenceRule ?? task.RecurrenceRule;
                        task.ContactPersonId = dto.ContactPersonId;
                        task.ContactPersonName = dto.ContactPersonName;
                        if (dto.TagIds != null)
                            task.Tags = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).ToListAsync();
                        task.DateUpdated = now;
                        task.UpdatedByUserId = userId;
                        _context.Tasks.Update(task);
                        break;

                    case "sitevisit":
                    case "location":
                        var location = await _context.Locations.Include(l => l.Tags)
                            .FirstOrDefaultAsync(l => l.Id == activityId && !l.IsDeleted);
                        if (location == null) return NotFound(new { success = false, message = "Site visit not found" });

                        location.LocationName = dto.Subject ?? location.LocationName;
                        location.Description = dto.Description;
                        if (dto.StartDate.HasValue) location.StartDate = dto.StartDate;
                        location.EndDate = dto.EndDate ?? location.EndDate;
                        location.IsReminderSet = dto.IsReminderSet;
                        location.ReminderTime = dto.IsReminderSet ? dto.ReminderTime : null;
                        location.ContactPersonId = dto.ContactPersonId;
                        location.ContactPersonName = dto.ContactPersonName;
                        if (dto.TagIds != null)
                            location.Tags = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).ToListAsync();
                        location.DateUpdated = now;
                        location.UpdatedByUserId = userId;
                        _context.Locations.Update(location);
                        break;

                    case "email":
                        var email = await _context.EmailActivities
                            .FirstOrDefaultAsync(e => e.Id == activityId && !e.IsDeleted);
                        if (email == null) return NotFound(new { success = false, message = "Email not found" });

                        email.Subject = dto.Subject ?? email.Subject;
                        if (!string.IsNullOrEmpty(dto.Description)) email.Recipients = dto.Description;
                        email.DateUpdated = now;
                        email.UpdatedByUserId = userId;
                        _context.EmailActivities.Update(email);
                        break;

                    default:
                        return BadRequest(new { success = false, message = "Invalid activity type. Valid: Meeting, Call, Task, SiteVisit, Email" });
                }

                // Update participants if provided
                if (dto.ParticipantIds != null)
                {
                    var companyId = await GetActivityCompanyIdAsync(activityId, dto.Type);
                    if (companyId != Guid.Empty)
                    {
                        var existing = await _context.ActivityParticipants
                            .Where(p => p.ActivityId == activityId && !p.IsDeleted)
                            .ToListAsync();
                        foreach (var p in existing) p.IsDeleted = true;

                        await SaveMobileParticipantsAsync(activityId, dto.Type, dto.ParticipantIds, companyId);
                    }
                }

                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Activity updated", dateUpdated = now });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        private async Task<Guid> GetActivityCompanyIdAsync(Guid activityId, string type)
        {
            return type?.ToLower() switch
            {
                "meeting" => (await _context.Meetings.AsNoTracking().FirstOrDefaultAsync(m => m.Id == activityId))?.CompanyId ?? Guid.Empty,
                "call" => (await _context.Calls.AsNoTracking().FirstOrDefaultAsync(c => c.Id == activityId))?.CompanyId ?? Guid.Empty,
                "task" => (await _context.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == activityId))?.CompanyId ?? Guid.Empty,
                "sitevisit" or "location" => (await _context.Locations.AsNoTracking().FirstOrDefaultAsync(l => l.Id == activityId))?.CompanyId ?? Guid.Empty,
                "email" => (await _context.EmailActivities.AsNoTracking().FirstOrDefaultAsync(e => e.Id == activityId))?.CompanyId ?? Guid.Empty,
                _ => Guid.Empty
            };
        }

        /// <summary>Mark activity as complete/incomplete</summary>
        [HttpPut("activities/{activityId}/status")]
        public async Task<IActionResult> UpdateActivityStatus(Guid activityId, [FromBody] MobileUpdateActivityStatusRequest dto)
        {
            try
            {
                switch (dto.ActivityType.ToLower())
                {
                    case "meeting":
                        var meeting = await _context.Meetings.FindAsync(activityId);
                        if (meeting == null) return NotFound(new { success = false, message = "Activity not found" });
                        meeting.IsActive = dto.IsActive;
                        meeting.DateUpdated = DateTime.UtcNow;
                        break;
                    case "call":
                        var call = await _context.Calls.FindAsync(activityId);
                        if (call == null) return NotFound(new { success = false, message = "Activity not found" });
                        call.IsActive = dto.IsActive;
                        call.DateUpdated = DateTime.UtcNow;
                        break;
                    case "task":
                        var task = await _context.Tasks.FindAsync(activityId);
                        if (task == null) return NotFound(new { success = false, message = "Activity not found" });
                        task.IsActive = dto.IsActive;
                        task.DateUpdated = DateTime.UtcNow;
                        break;
                    case "sitevisit":
                    case "location":
                        var loc = await _context.Locations.FindAsync(activityId);
                        if (loc == null) return NotFound(new { success = false, message = "Activity not found" });
                        loc.IsActive = dto.IsActive;
                        loc.DateUpdated = DateTime.UtcNow;
                        break;
                    case "email":
                        var email = await _context.EmailActivities.FindAsync(activityId);
                        if (email == null) return NotFound(new { success = false, message = "Activity not found" });
                        email.IsActive = dto.IsActive;
                        email.DateUpdated = DateTime.UtcNow;
                        break;
                    default:
                        return BadRequest(new { success = false, message = "Invalid activity type. Valid: Meeting, Call, Task, SiteVisit, Email" });
                }

                await _context.SaveChangesAsync();
                return Ok(new { success = true, message = "Activity status updated" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Bulk assign leads to a user</summary>
        [HttpPost("bulk-assign")]
        public async Task<IActionResult> BulkAssign([FromBody] MobileBulkAssignRequest dto)
        {
            try
            {
                var role = GetUserRole();
                if (role != "Admin" && role != "CMO" && role != "CSO" && role != "SDR")
                    return Forbid();

                var leads = await _context.Leads
                    .Where(l => dto.LeadIds.Contains(l.Id) && !l.IsDeleted)
                    .ToListAsync();

                foreach (var lead in leads)
                {
                    lead.LeadAssigned = dto.AssignedToUserName;
                    lead.LeadAssignedUserId = dto.AssignedToUserId;
                    lead.DateUpdated = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = $"{leads.Count} leads assigned to {dto.AssignedToUserName}" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        // ---- Helper ----
        private async Task SaveMobileParticipantsAsync(Guid activityId, string activityType, List<Guid> participantIds, Guid companyId)
        {
            var distinct = participantIds.Distinct().ToList();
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

        /// <summary>Get single activity full details by ID and type</summary>
        [HttpGet("activities/{activityId}")]
        public async Task<IActionResult> GetActivityData(Guid activityId, [FromQuery] string type)
        {
            try
            {
                object? data = null;

                switch (type?.ToLower())
                {
                    case "meeting":
                        var meeting = await _context.Meetings
                            .Include(m => m.Tags)
                            .FirstOrDefaultAsync(m => m.Id == activityId && !m.IsDeleted);
                        if (meeting == null) return NotFound(new { success = false, message = "Meeting not found" });

                        string? meetingUpdaterName = null;
                        if (!string.IsNullOrEmpty(meeting.UpdatedByUserId) && Guid.TryParse(meeting.UpdatedByUserId, out var muid))
                            meetingUpdaterName = (await _context.Users.FindAsync(muid))?.FullName;

                        var meetingParticipants = await _context.ActivityParticipants
                            .Where(p => p.ActivityId == activityId && p.ActivityType == "Meeting" && !p.IsDeleted)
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
                            .FirstOrDefaultAsync(c => c.Id == activityId && !c.IsDeleted);
                        if (call == null) return NotFound(new { success = false, message = "Call not found" });

                        string? callUpdaterName = null;
                        if (!string.IsNullOrEmpty(call.UpdatedByUserId) && Guid.TryParse(call.UpdatedByUserId, out var cuid))
                            callUpdaterName = (await _context.Users.FindAsync(cuid))?.FullName;

                        var callParticipants = await _context.ActivityParticipants
                            .Where(p => p.ActivityId == activityId && p.ActivityType == "Call" && !p.IsDeleted)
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
                            .FirstOrDefaultAsync(t => t.Id == activityId && !t.IsDeleted);
                        if (task == null) return NotFound(new { success = false, message = "Task not found" });

                        string? taskUpdaterName = null;
                        if (!string.IsNullOrEmpty(task.UpdatedByUserId) && Guid.TryParse(task.UpdatedByUserId, out var tuid))
                            taskUpdaterName = (await _context.Users.FindAsync(tuid))?.FullName;

                        var taskParticipants = await _context.ActivityParticipants
                            .Where(p => p.ActivityId == activityId && p.ActivityType == "Task" && !p.IsDeleted)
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

                    case "sitevisit":
                    case "location":
                        var location = await _context.Locations
                            .Include(l => l.Tags)
                            .FirstOrDefaultAsync(l => l.Id == activityId && !l.IsDeleted);
                        if (location == null) return NotFound(new { success = false, message = "Site visit not found" });

                        string? locUpdaterName = null;
                        if (!string.IsNullOrEmpty(location.UpdatedByUserId) && Guid.TryParse(location.UpdatedByUserId, out var luid))
                            locUpdaterName = (await _context.Users.FindAsync(luid))?.FullName;

                        var locationParticipants = await _context.ActivityParticipants
                            .Where(p => p.ActivityId == activityId && p.ActivityType == "Location" && !p.IsDeleted)
                            .Select(p => new { userId = p.UserId, fullName = p.UserFullName })
                            .ToListAsync();

                        data = new
                        {
                            id = location.Id,
                            type = "SiteVisit",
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
                        var emailAct = await _context.EmailActivities
                            .FirstOrDefaultAsync(e => e.Id == activityId && !e.IsDeleted);
                        if (emailAct == null) return NotFound(new { success = false, message = "Email not found" });

                        string? emailUpdaterName = null;
                        if (!string.IsNullOrEmpty(emailAct.UpdatedByUserId) && Guid.TryParse(emailAct.UpdatedByUserId, out var euid))
                            emailUpdaterName = (await _context.Users.FindAsync(euid))?.FullName;

                        var emailParticipants = await _context.ActivityParticipants
                            .Where(p => p.ActivityId == activityId && p.ActivityType == "Email" && !p.IsDeleted)
                            .Select(p => new { userId = p.UserId, fullName = p.UserFullName })
                            .ToListAsync();

                        data = new
                        {
                            id = emailAct.Id,
                            type = "Email",
                            subject = emailAct.Subject,
                            description = emailAct.BodyHtml,
                            recipients = emailAct.Recipients,
                            startDate = emailAct.DateAdded,
                            endDate = emailAct.DateAdded,
                            tags = new List<string>(),
                            tagIds = new List<Guid>(),
                            dateUpdated = emailAct.DateUpdated,
                            updatedByName = emailUpdaterName,
                            createdByUserId = emailAct.CreatedByUserId,
                            participants = emailParticipants
                        };
                        break;

                    default:
                        return BadRequest(new { success = false, message = "Invalid type. Valid: Meeting, Call, Task, SiteVisit, Email" });
                }

                return Ok(new { success = true, data });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get activity change history</summary>
        [HttpGet("activities/{activityId}/history")]
        public async Task<IActionResult> GetActivityHistory(Guid activityId, [FromQuery] string activityType = "")
        {
            try
            {
                var history = await _context.ActivityHistories
                    .Where(h => h.ActivityId == activityId
                        && (string.IsNullOrEmpty(activityType) || h.ActivityType.ToLower() == activityType.ToLower()))
                    .OrderByDescending(h => h.ChangedAt)
                    .Select(h => new
                    {
                        h.Id,
                        h.ActivityType,
                        h.FieldName,
                        h.OldValue,
                        h.NewValue,
                        h.ChangedByUserId,
                        changedByUserName = h.ChangedByUser != null ? h.ChangedByUser.FullName : null,
                        changedAt = h.ChangedAt
                    })
                    .ToListAsync();

                return Ok(new { success = true, data = history });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Bulk delete leads</summary>
        [HttpPost("bulk-delete")]
        public async Task<IActionResult> BulkDelete([FromBody] List<Guid> leadIds)
        {
            try
            {
                var role = GetUserRole();
                if (role != "Admin" && role != "CMO" && role != "CSO")
                    return Forbid();

                var leads = await _context.Leads
                    .Where(l => leadIds.Contains(l.Id) && !l.IsDeleted)
                    .ToListAsync();

                foreach (var lead in leads)
                {
                    lead.IsDeleted = true;
                    lead.DateDeleted = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = $"{leads.Count} leads deleted" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }

    // ---- Request Models ----
    public class MobileCreateLeadRequest
    {
        public string? CompanyName { get; set; }
        public string? OwnerName { get; set; }
        public string? Designation { get; set; }
        public string? Employee { get; set; }
        public string? LeadSource { get; set; }
        public string? CampaignName { get; set; }
        public string? Demonstration { get; set; }
        public string? Zone { get; set; }
        public string? Area { get; set; }
        public string? TopPriority { get; set; }
        public string? LeadAssigned { get; set; }
        public CRM.Core.Enums.LeadType? LeadType { get; set; }
        public CRM.Core.Enums.LeadStatus? LeadStatus { get; set; }
        public bool? FollowUp { get; set; }
        public string? Query { get; set; }
        public decimal? Amount { get; set; }
        public Guid? PipelineId { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public List<MobileContactRequest>? Contacts { get; set; }
    }

    public class MobileContactRequest
    {
        public string? Name { get; set; }
        public string? Designation { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
    }

    public class MobileUpdateStageRequest
    {
        public int Stage { get; set; }
    }

    public class MobileCloseLeadRequest
    {
        public string Status { get; set; } = "Win"; // "Win" or "Lose"
        public string? Description { get; set; }
    }

    public class MobileAddCommentRequest
    {
        public string Message { get; set; } = string.Empty;
        public string ActivityType { get; set; } = string.Empty;
        public string? NextAction { get; set; }
        public DateTime? NextActionDate { get; set; }
    }

    public class MobileAssignLeadRequest
    {
        public Guid AssignedToUserId { get; set; }
        public string AssignedToUserName { get; set; } = string.Empty;
        public string? Note { get; set; }
    }

    public class MobileUpdateClosedStatusRequest
    {
        public string? ClosedStatus { get; set; }
        public string? ClosedDescription { get; set; }
    }

    public class MobileBulkAssignRequest
    {
        public List<Guid> LeadIds { get; set; } = new();
        public Guid AssignedToUserId { get; set; }
        public string AssignedToUserName { get; set; } = string.Empty;
    }

    public class MobileCreateMeetingRequest
    {
        public string? Subject { get; set; }
        public DateTime? MeetingDate { get; set; }
        public string? Comments { get; set; }
        public bool IsReminderSet { get; set; }
        public DateTime? ReminderTime { get; set; }
        public Guid? ContactPersonId { get; set; }
        public string? ContactPersonName { get; set; }
        public List<Guid>? TagIds { get; set; }
        public List<Guid>? ParticipantIds { get; set; }
    }

    public class MobileCreateCallRequest
    {
        public string? Subject { get; set; }
        public DateTime? CallDate { get; set; }
        public string? Comments { get; set; }
        public bool IsReminderSet { get; set; }
        public DateTime? ReminderTime { get; set; }
        public Guid? ContactPersonId { get; set; }
        public string? ContactPersonName { get; set; }
        public List<Guid>? TagIds { get; set; }
        public List<Guid>? ParticipantIds { get; set; }
    }

    public class MobileCreateTaskRequest
    {
        public string? TaskName { get; set; }
        public string? Subject { get; set; }
        public string? Description { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public bool IsReminderSet { get; set; }
        public DateTime? ReminderTime { get; set; }
        public string? RecurrenceRule { get; set; }
        public Guid? ContactPersonId { get; set; }
        public string? ContactPersonName { get; set; }
        public List<Guid>? TagIds { get; set; }
        public List<Guid>? ParticipantIds { get; set; }
    }

    public class MobileCreateEmailRequest
    {
        public string? Subject { get; set; }
        public string? BodyHtml { get; set; }
        public string? Recipients { get; set; }
        public List<Guid>? ParticipantIds { get; set; }
    }

    public class MobileCreateSiteVisitRequest
    {
        public string? LocationName { get; set; }
        public string? Description { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public bool IsReminderSet { get; set; }
        public DateTime? ReminderTime { get; set; }
        public Guid? ContactPersonId { get; set; }
        public string? ContactPersonName { get; set; }
        public List<Guid>? TagIds { get; set; }
        public List<Guid>? ParticipantIds { get; set; }
    }

    public class MobileUpdateActivityStatusRequest
    {
        public string ActivityType { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    public class MobileUpdateActivityRequest
    {
        public string Type { get; set; } = string.Empty;
        public string? Subject { get; set; }
        public string? Description { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public bool IsReminderSet { get; set; }
        public DateTime? ReminderTime { get; set; }
        public string? RecurrenceRule { get; set; }
        public Guid? ContactPersonId { get; set; }
        public string? ContactPersonName { get; set; }
        public List<Guid>? TagIds { get; set; }
        public List<Guid>? ParticipantIds { get; set; }
    }
}