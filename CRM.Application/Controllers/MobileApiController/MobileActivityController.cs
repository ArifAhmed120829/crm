using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Security.Claims;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers.MobileApi
{
    [ApiController]
    [Route("api/mobile/activities")]
    [Produces("application/json")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class MobileActivityController : ControllerBase
    {
        private readonly AppDbContext _context;

        public MobileActivityController(AppDbContext context)
        {
            _context = context;
        }

        // ── Claim helpers ──────────────────────────────────────────────────────
        private Guid? GetCurrentUserId() =>
            Guid.TryParse(
                User.FindFirst("uid")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                out var id) ? id : null;

        private string? GetCurrentUserName() =>
            User.FindFirst("name")?.Value ?? User.FindFirst(ClaimTypes.Name)?.Value;

        private string GetUserRole() =>
            User.FindFirst("role")?.Value ?? User.FindFirst(ClaimTypes.Role)?.Value ?? "";

        private Guid? GetCompanyId() =>
            Guid.TryParse(User.FindFirst("cid")?.Value, out var cid) ? cid : null;

        // ── Timezone helper (Dhaka = UTC+6) ───────────────────────────────────
        private static readonly TimeZoneInfo DhakaTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka") is TimeZoneInfo tz
                ? tz
                : TimeZoneInfo.CreateCustomTimeZone("Asia/Dhaka", TimeSpan.FromHours(6), "Asia/Dhaka", "Asia/Dhaka");

        private static DateTime ToDhakaTime(DateTime utcTime) =>
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcTime, DateTimeKind.Utc), DhakaTimeZone);

        private static string GetStageName(CRM.Core.Models.Pipeline? pipeline, int stageIndex)
        {
            if (pipeline == null || string.IsNullOrEmpty(pipeline.Stage))
                return $"Stage {stageIndex}";
            var stages = pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
            return stageIndex >= 0 && stageIndex < stages.Length
                ? stages[stageIndex].Trim()
                : $"Stage {stageIndex}";
        }

        /// <summary>
        /// GET /api/mobile/activities
        /// Returns activities bucketed into: Due Activities, Today, Tomorrow, Upcoming, Older
        ///
        /// Query params:
        ///   type       = all | meeting | call | task | location | email   (default: all)
        ///   dateFilter = all | today | tomorrow | weekly | monthly | yyyy-MM-dd  (default: all)
        ///   leadId     = optional Guid — filter to a single lead
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetActivities(
            [FromQuery] string type = "all",
            [FromQuery] string dateFilter = "all",
            [FromQuery] Guid? leadId = null)
        {
            try
            {
                var currentUserId = GetCurrentUserId();
                var userName      = GetCurrentUserName();
                var companyId     = GetCompanyId();
                var role          = GetUserRole();

                if (currentUserId == null || string.IsNullOrEmpty(userName))
                    return Unauthorized(new { success = false, message = "Invalid session" });

                // ── 1. Build lead query scoped to company ──────────────────────
                var leadQuery = _context.Leads
                    .Include(l => l.LeadProducts)
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId));

                // SDR sees only assigned leads; Admin/CMO/CSO see all
                bool isPrivileged = role == "Admin" || role == "CMO" || role == "CSO";
                if (!isPrivileged)
                    leadQuery = leadQuery.Where(l => l.LeadAssigned == userName);

                if (leadId.HasValue)
                    leadQuery = leadQuery.Where(l => l.Id == leadId.Value);

                var assignedLeads = await leadQuery.ToListAsync();
                var assignedLeadIds = assignedLeads.Select(l => l.Id).ToList();

                // ── 2. Also include leads where user is a participant ──────────
                var participantActivityIds = await _context.ActivityParticipants
                    .Where(p => p.UserId == currentUserId.Value && !p.IsDeleted
                             && (companyId == null || p.CompanyId == companyId))
                    .Select(p => new { p.ActivityId, p.ActivityType })
                    .ToListAsync();

                var pMeetingIds = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "meeting").Select(p => p.ActivityId).ToList();
                var pCallIds    = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "call").Select(p => p.ActivityId).ToList();
                var pTaskIds    = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "task").Select(p => p.ActivityId).ToList();
                var pLocIds     = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "location").Select(p => p.ActivityId).ToList();
                var pEmailIds   = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "email").Select(p => p.ActivityId).ToList();

                var participantLeadIds = new List<Guid>();
                if (pMeetingIds.Any()) participantLeadIds.AddRange(await _context.Meetings.Where(m => pMeetingIds.Contains(m.Id)).Select(m => m.LeadId).ToListAsync());
                if (pCallIds.Any())    participantLeadIds.AddRange(await _context.Calls.Where(c => pCallIds.Contains(c.Id)).Select(c => c.LeadId).ToListAsync());
                if (pTaskIds.Any())    participantLeadIds.AddRange(await _context.Tasks.Where(t => pTaskIds.Contains(t.Id)).Select(t => t.LeadId).ToListAsync());
                if (pLocIds.Any())     participantLeadIds.AddRange(await _context.Locations.Where(l => pLocIds.Contains(l.Id)).Select(l => l.LeadId).ToListAsync());
                if (pEmailIds.Any())   participantLeadIds.AddRange(await _context.EmailActivities.Where(e => pEmailIds.Contains(e.Id)).Select(e => e.LeadId).ToListAsync());

                participantLeadIds = participantLeadIds.Where(id => !assignedLeadIds.Contains(id)).Distinct().ToList();

                var participantLeads = participantLeadIds.Any()
                    ? await _context.Leads.Include(l => l.LeadProducts).Include(l => l.Pipeline)
                        .Where(l => participantLeadIds.Contains(l.Id) && !l.IsDeleted)
                        .ToListAsync()
                    : new List<CRM.Core.Models.Lead>();

                var allLeads    = assignedLeads.Concat(participantLeads).Distinct().ToList();
                var allLeadIds  = allLeads.Select(l => l.Id).ToList();
                var leadLookup  = allLeads.ToDictionary(l => l.Id);
                var participantSet = new HashSet<(Guid, string)>(participantActivityIds.Select(p => (p.ActivityId, p.ActivityType ?? "")));

                // ── 3. Date filter (Dhaka time) ────────────────────────────────
                var dhakaToday = ToDhakaTime(DateTime.UtcNow).Date;
                var startDate  = DateTime.MinValue;
                var endDate    = DateTime.MaxValue;

                switch (dateFilter.ToLower())
                {
                    case "today":
                        startDate = dhakaToday;
                        endDate   = dhakaToday.AddDays(1).AddSeconds(-1);
                        break;
                    case "tomorrow":
                        startDate = dhakaToday.AddDays(1);
                        endDate   = dhakaToday.AddDays(2).AddSeconds(-1);
                        break;
                    case "weekly":
                        startDate = dhakaToday.AddDays(-(int)dhakaToday.DayOfWeek);
                        endDate   = startDate.AddDays(7).AddSeconds(-1);
                        break;
                    case "monthly":
                        startDate = new DateTime(dhakaToday.Year, dhakaToday.Month, 1);
                        endDate   = startDate.AddMonths(1).AddSeconds(-1);
                        break;
                    default:
                        if (DateTime.TryParse(dateFilter, out var specificDate))
                        {
                            startDate = specificDate.Date;
                            endDate   = specificDate.Date.AddDays(1).AddSeconds(-1);
                        }
                        break;
                }

                bool hasDateFilter = startDate != DateTime.MinValue || endDate != DateTime.MaxValue;
                type = type?.ToLower() ?? "all";

                // ── 4. Fetch activities ────────────────────────────────────────
                var meetings = (type == "all" || type == "meeting")
                    ? await _context.Meetings.Include(m => m.Tags)
                        .Where(m => allLeadIds.Contains(m.LeadId) && !m.IsDeleted
                            && (!hasDateFilter || (m.MeetingDate >= startDate && m.MeetingDate <= endDate)))
                        .ToListAsync()
                    : new List<CRM.Core.Models.Meeting>();

                var calls = (type == "all" || type == "call")
                    ? await _context.Calls.Include(c => c.Tags)
                        .Where(c => allLeadIds.Contains(c.LeadId) && !c.IsDeleted
                            && (!hasDateFilter || (c.CallDate >= startDate && c.CallDate <= endDate)))
                        .ToListAsync()
                    : new List<CRM.Core.Models.Call>();

                var tasks = (type == "all" || type == "task")
                    ? await _context.Tasks.Include(t => t.Tags)
                        .Where(t => allLeadIds.Contains(t.LeadId) && !t.IsDeleted
                            && (!hasDateFilter || ((t.EndDate ?? t.StartDate ?? t.DateAdded) >= startDate
                                                && (t.EndDate ?? t.StartDate ?? t.DateAdded) <= endDate)))
                        .ToListAsync()
                    : new List<CRM.Core.Models.NewTask>();

                var locations = (type == "all" || type == "location" || type == "sitevisit")
                    ? await _context.Locations.Include(l => l.Tags)
                        .Where(l => allLeadIds.Contains(l.LeadId) && !l.IsDeleted
                            && (!hasDateFilter || ((l.EndDate ?? l.StartDate ?? l.DateAdded) >= startDate
                                                && (l.EndDate ?? l.StartDate ?? l.DateAdded) <= endDate)))
                        .ToListAsync()
                    : new List<CRM.Core.Models.Location>();

                var emails = (type == "all" || type == "email")
                    ? await _context.EmailActivities
                        .Where(e => allLeadIds.Contains(e.LeadId) && !e.IsDeleted
                            && (!hasDateFilter || (e.DateAdded >= startDate && e.DateAdded <= endDate)))
                        .ToListAsync()
                    : new List<CRM.Core.Models.EmailActivity>();

                // ── 5. Batch fetch comment counts & participants ───────────────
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

                var participantsLookup = await _context.ActivityParticipants
                    .Where(p => allActivityIds.Contains(p.ActivityId) && !p.IsDeleted)
                    .GroupBy(p => p.ActivityId)
                    .Select(g => new { ActivityId = g.Key, Names = g.Select(p => p.UserFullName).ToList() })
                    .ToDictionaryAsync(x => x.ActivityId, x => x.Names);

                // Batch fetch updater names
                var allUpdaterIds = meetings.Where(m => !string.IsNullOrEmpty(m.UpdatedByUserId)).Select(m => m.UpdatedByUserId)
                    .Concat(calls.Where(c => !string.IsNullOrEmpty(c.UpdatedByUserId)).Select(c => c.UpdatedByUserId))
                    .Concat(tasks.Where(t => !string.IsNullOrEmpty(t.UpdatedByUserId)).Select(t => t.UpdatedByUserId))
                    .Concat(locations.Where(l => !string.IsNullOrEmpty(l.UpdatedByUserId)).Select(l => l.UpdatedByUserId))
                    .Concat(emails.Where(e => !string.IsNullOrEmpty(e.UpdatedByUserId)).Select(e => e.UpdatedByUserId))
                    .Where(id => Guid.TryParse(id, out _))
                    .Distinct()
                    .Select(Guid.Parse)
                    .ToList();

                var userNameMap = await _context.Users
                    .Where(u => allUpdaterIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id.ToString(), u => u.FullName ?? "");

                // ── 6. Build flat activity list ────────────────────────────────
                var activities = new List<object>();

                foreach (var m in meetings)
                {
                    var lead = leadLookup.GetValueOrDefault(m.LeadId);
                    var endDate2 = m.MeetingDate;
                    activities.Add(BuildActivity(
                        id: m.Id, type: "Meeting", leadId: m.LeadId,
                        subject: m.Subject, description: m.Comments,
                        startDate: m.MeetingDate, activityEndDate: endDate2,
                        isActive: m.IsActive,
                        isReminderSet: m.IsReminderSet, reminderTime: m.ReminderTime,
                        contactPersonId: m.ContactPersonId, contactPersonName: m.ContactPersonName,
                        tags: m.Tags?.Select(t => new { t.Id, t.Name }).ToList<object>(),
                        commentCount: commentCounts.GetValueOrDefault(m.Id, 0),
                        participants: participantsLookup.GetValueOrDefault(m.Id, new List<string?>()),
                        updatedByName: m.UpdatedByUserId != null && userNameMap.TryGetValue(m.UpdatedByUserId, out var mu) ? mu : null,
                        dateUpdated: m.DateUpdated,
                        createdByUserId: m.CreatedByUserId,
                        isParticipant: participantSet.Contains((m.Id, "Meeting")),
                        lead: lead, dhakaToday: dhakaToday));
                }

                foreach (var c in calls)
                {
                    var lead = leadLookup.GetValueOrDefault(c.LeadId);
                    activities.Add(BuildActivity(
                        id: c.Id, type: "Call", leadId: c.LeadId,
                        subject: c.Subject, description: c.Comments,
                        startDate: c.CallDate, activityEndDate: c.CallDate,
                        isActive: c.IsActive,
                        isReminderSet: c.IsReminderSet, reminderTime: c.ReminderTime,
                        contactPersonId: c.ContactPersonId, contactPersonName: c.ContactPersonName,
                        tags: c.Tags?.Select(t => new { t.Id, t.Name }).ToList<object>(),
                        commentCount: commentCounts.GetValueOrDefault(c.Id, 0),
                        participants: participantsLookup.GetValueOrDefault(c.Id, new List<string?>()),
                        updatedByName: c.UpdatedByUserId != null && userNameMap.TryGetValue(c.UpdatedByUserId, out var cu) ? cu : null,
                        dateUpdated: c.DateUpdated,
                        createdByUserId: c.CreatedByUserId,
                        isParticipant: participantSet.Contains((c.Id, "Call")),
                        lead: lead, dhakaToday: dhakaToday));
                }

                foreach (var t in tasks)
                {
                    var lead = leadLookup.GetValueOrDefault(t.LeadId);
                    var bucketDate = t.EndDate ?? t.StartDate ?? t.DateAdded ?? DateTime.UtcNow;
                    activities.Add(BuildActivity(
                        id: t.Id, type: "Task", leadId: t.LeadId,
                        subject: t.Subject ?? t.TaskName, description: t.Description,
                        startDate: t.StartDate ?? t.DateAdded, activityEndDate: bucketDate,
                        isActive: t.IsActive,
                        isReminderSet: t.IsReminderSet, reminderTime: t.ReminderTime,
                        contactPersonId: t.ContactPersonId, contactPersonName: t.ContactPersonName,
                        tags: t.Tags?.Select(tg => new { tg.Id, tg.Name }).ToList<object>(),
                        commentCount: commentCounts.GetValueOrDefault(t.Id, 0),
                        participants: participantsLookup.GetValueOrDefault(t.Id, new List<string?>()),
                        updatedByName: t.UpdatedByUserId != null && userNameMap.TryGetValue(t.UpdatedByUserId, out var tu) ? tu : null,
                        dateUpdated: t.DateUpdated,
                        createdByUserId: t.CreatedByUserId,
                        isParticipant: participantSet.Contains((t.Id, "Task")),
                        lead: lead, dhakaToday: dhakaToday,
                        extraFields: new { startDate2 = t.StartDate, endDate2 = t.EndDate, recurrenceRule = t.RecurrenceRule }));
                }

                foreach (var l in locations)
                {
                    var lead = leadLookup.GetValueOrDefault(l.LeadId);
                    var bucketDate = l.EndDate ?? l.StartDate ?? l.DateAdded ?? DateTime.UtcNow;
                    activities.Add(BuildActivity(
                        id: l.Id, type: "SiteVisit", leadId: l.LeadId,
                        subject: l.LocationName, description: l.Description,
                        startDate: l.StartDate, activityEndDate: bucketDate,
                        isActive: l.IsActive,
                        isReminderSet: l.IsReminderSet, reminderTime: l.ReminderTime,
                        contactPersonId: l.ContactPersonId, contactPersonName: l.ContactPersonName,
                        tags: l.Tags?.Select(t => new { t.Id, t.Name }).ToList<object>(),
                        commentCount: commentCounts.GetValueOrDefault(l.Id, 0),
                        participants: participantsLookup.GetValueOrDefault(l.Id, new List<string?>()),
                        updatedByName: l.UpdatedByUserId != null && userNameMap.TryGetValue(l.UpdatedByUserId, out var lu) ? lu : null,
                        dateUpdated: l.DateUpdated,
                        createdByUserId: l.CreatedByUserId,
                        isParticipant: participantSet.Contains((l.Id, "Location")),
                        lead: lead, dhakaToday: dhakaToday));
                }

                foreach (var e in emails)
                {
                    var lead = leadLookup.GetValueOrDefault(e.LeadId);
                    activities.Add(BuildActivity(
                        id: e.Id, type: "Email", leadId: e.LeadId,
                        subject: e.Subject, description: e.BodyHtml,
                        startDate: e.DateAdded, activityEndDate: e.DateAdded ?? DateTime.UtcNow,
                        isActive: e.IsActive,
                        isReminderSet: false, reminderTime: null,
                        contactPersonId: null, contactPersonName: null,
                        tags: new List<object>(),
                        commentCount: commentCounts.GetValueOrDefault(e.Id, 0),
                        participants: participantsLookup.GetValueOrDefault(e.Id, new List<string?>()),
                        updatedByName: e.UpdatedByUserId != null && userNameMap.TryGetValue(e.UpdatedByUserId, out var eu) ? eu : null,
                        dateUpdated: e.DateUpdated,
                        createdByUserId: e.CreatedByUserId,
                        isParticipant: participantSet.Contains((e.Id, "Email")),
                        lead: lead, dhakaToday: dhakaToday,
                        extraFields: new { recipients = e.Recipients }));
                }

                // ── 7. Bucket ──────────────────────────────────────────────────
                var withDue = activities
                    .Select(a => (act: (dynamic)a, due: (DateTime)((dynamic)a).activityEndDate))
                    .ToList();

                var dueList      = withDue.Where(x => x.due.Date <  dhakaToday && (string)x.act.status != "Done" && !(bool)x.act.isClosed).OrderBy(x => x.due).Select(x => x.act).ToList<object>();
                var todayList    = withDue.Where(x => x.due.Date == dhakaToday && (string)x.act.status != "Done" && !(bool)x.act.isClosed).OrderBy(x => x.due).Select(x => x.act).ToList<object>();
                var tomorrowList = withDue.Where(x => x.due.Date == dhakaToday.AddDays(1) && (string)x.act.status != "Done" && !(bool)x.act.isClosed).OrderBy(x => x.due).Select(x => x.act).ToList<object>();
                var upcomingList = withDue.Where(x => x.due.Date >  dhakaToday.AddDays(1) && (string)x.act.status != "Done" && !(bool)x.act.isClosed).OrderBy(x => x.due).Select(x => x.act).ToList<object>();
                var olderList    = withDue.Where(x => (string)x.act.status == "Done" || (bool)x.act.isClosed).OrderByDescending(x => x.due).Select(x => x.act).ToList<object>();

                var groups = new[]
                {
                    new { groupName = "Due Activities", count = dueList.Count,      items = dueList      },
                    new { groupName = "Today",          count = todayList.Count,    items = todayList    },
                    new { groupName = "Tomorrow",       count = tomorrowList.Count, items = tomorrowList },
                    new { groupName = "Upcoming",       count = upcomingList.Count, items = upcomingList },
                    new { groupName = "Older",          count = olderList.Count,    items = olderList    }
                };

                return Ok(new
                {
                    success = true,
                    summary = new { overdueCount = dueList.Count, todayCount = todayList.Count },
                    groups
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        // ── Helper: build a single activity object ─────────────────────────────
        private object BuildActivity(
            Guid id, string type, Guid leadId,
            string? subject, string? description,
            DateTime? startDate, DateTime activityEndDate,
            bool isActive,
            bool isReminderSet, DateTime? reminderTime,
            Guid? contactPersonId, string? contactPersonName,
            List<object>? tags,
            int commentCount,
            List<string?> participants,
            string? updatedByName,
            DateTime? dateUpdated,
            string? createdByUserId,
            bool isParticipant,
            CRM.Core.Models.Lead? lead,
            DateTime dhakaToday,
            object? extraFields = null)
        {
            // Determine status
            string status;
            if (!isActive)
                status = "Done";
            else if (activityEndDate.Date < dhakaToday)
                status = "Overdue";
            else
                status = "Open";

            // Stage name
            string stageName = lead != null ? GetStageName(lead.Pipeline, lead.CurrentStage) : "";
            bool isClosed = lead?.IsClosed == true;

            return new
            {
                activityId        = id,
                activityType      = type,
                type,
                leadId,
                leadNumber        = lead?.LeadNumber ?? "N/A",
                companyName       = lead?.CompanyName ?? "N/A",
                leadAssigned      = lead?.LeadAssigned,
                subject           = subject ?? "",
                description       = description ?? "",
                startDate,
                activityEndDate,
                status,
                isActive,
                isReminderSet,
                reminderTime,
                contactPersonId,
                contactPersonName,
                tags              = tags ?? new List<object>(),
                commentCount,
                participants      = participants.Where(p => p != null).ToList(),
                updatedByName,
                dateUpdated,
                createdByUserId,
                isParticipant,
                stageName,
                isClosed,
                amount            = lead?.Amount ?? 0m,
                extraFields
            };
        }
    }
}
