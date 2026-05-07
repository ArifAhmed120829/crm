using Microsoft.AspNetCore.Mvc;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using CRM.Core.Enums;
using Microsoft.Extensions.Caching.Memory;
using CRM.Application.DTOs;
using CRM.Application.Services;
using System.Text.Json;

namespace CRM.Application.Controllers
{
    public class DashboardController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;
        private readonly ICrmNotificationService _crmNotificationService;

        public DashboardController(AppDbContext context, IMemoryCache cache, ICrmNotificationService crmNotificationService)
        {
            _context = context;
            _cache = cache;
            _crmNotificationService = crmNotificationService;
        }

        // Helper class for custom date ranges
        public class DateRangeDto
        {
            public string Start { get; set; } = string.Empty;
            public string End { get; set; } = string.Empty;
        }

        // Helper method to deserialize custom date ranges with case-insensitive property matching
        private List<DateRangeDto>? DeserializeCustomRanges(string customRanges)
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return JsonSerializer.Deserialize<List<DateRangeDto>>(customRanges, options);
        }

        // GET: /Dashboard
        public IActionResult Index()
        {
            var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            if (userRole == "SDR")
                return RedirectToAction("SDR");
            if (userRole == "CMO" || userRole == "CSO")
                return RedirectToAction("Manager");
            return View();
        }

        // GET: /Dashboard/SDR
        public async Task<IActionResult> SDR()
        {
            // Ensure only SDR can access this
            var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            if (userRole != "SDR")
            {
                return RedirectToAction("Index");
            }

            var userName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
            ViewBag.UserName = userName;

            return View();
        }

        // API: GET /Dashboard/CheckAuth - Lightweight endpoint to verify authentication is ready
        [HttpGet]
        public IActionResult CheckAuth()
        {
            try
            {
                var userName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
                var companyIdClaim = User.FindFirst("CompanyId")?.Value;
                
                if (string.IsNullOrEmpty(userName))
                {
                    return Json(new { authenticated = false });
                }
                
                return Json(new { authenticated = true, userName });
            }
            catch
            {
                return Json(new { authenticated = false });
            }
        }

        // API: GET /Dashboard/GetSDRLeads
        [HttpGet]
        public async Task<IActionResult> GetSDRLeads(string? zone = null, string? area = null, string? leadStatus = null, string? stage = null, bool revenueOnly = false, DateTime? startDate = null, DateTime? endDate = null, string? customRanges = null, string? statFilter = null, string dateType = "start")
        {
            try
            {
                var userName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
                if (string.IsNullOrEmpty(userName))
                {
                    return Json(new { success = false, message = "User not found" });
                }

                // Get CompanyId from claims
                var companyIdClaim = User.FindFirst("CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                // Optimize query with AsNoTracking for read-only operations
                var query = _context.Leads
                    .AsNoTracking()
                    .Include(l => l.Pipeline)
                    .Include(l => l.LeadProducts)
                    .Where(l => !l.IsDeleted && l.LeadAssigned == userName && (companyId == null || l.CompanyId == companyId));

                // Apply zone filter at database level
                if (!string.IsNullOrEmpty(zone))
                {
                    query = query.Where(l => l.Zone == zone);
                }

                // Apply area filter at database level
                if (!string.IsNullOrEmpty(area))
                {
                    query = query.Where(l => l.Area == area);
                }

                // Materialize query to list - optimized with ordering
                var leads = await query
                    .OrderByDescending(l => l.DateAdded)
                    .Take(1000) // Limit to prevent loading too much data
                    .ToListAsync();

                // Apply date range filters in memory using dateType
                // Use Dhaka timezone for date comparisons to match GetSDRActivitySummary
                var dhakaToday = ToDhakaTime(DateTime.UtcNow).Date;
                
                if (!string.IsNullOrEmpty(customRanges))
                {
                    try
                    {
                        var ranges = DeserializeCustomRanges(customRanges);
                        if (ranges != null && ranges.Any())
                        {
                            leads = leads.Where(l =>
                            {
                                var filterDate = dateType == "created" ? l.DateAdded : (dateType == "end" ? l.EndDate : l.StartDate);
                                if (!filterDate.HasValue) return false;
                                
                                // Convert to Dhaka time for comparison
                                var filterDateDhaka = filterDate.Value.Kind == DateTimeKind.Utc 
                                    ? ToDhakaTime(filterDate.Value).Date 
                                    : filterDate.Value.Date;
                                
                                return ranges.Any(r =>
                                    filterDateDhaka >= DateTime.Parse(r.Start).Date &&
                                    filterDateDhaka <= DateTime.Parse(r.End).Date);
                            }).ToList();
                        }
                    }
                    catch { }
                }
                else if (startDate.HasValue && endDate.HasValue)
                {
                    leads = leads.Where(l =>
                    {
                        var filterDate = dateType == "created" ? l.DateAdded : (dateType == "end" ? l.EndDate : l.StartDate);
                        if (!filterDate.HasValue) return false;
                        
                        // Convert to Dhaka time for comparison
                        var filterDateDhaka = filterDate.Value.Kind == DateTimeKind.Utc 
                            ? ToDhakaTime(filterDate.Value).Date 
                            : filterDate.Value.Date;
                        
                        return filterDateDhaka >= startDate.Value.Date && filterDateDhaka <= endDate.Value.Date;
                    }).ToList();
                }

                // Apply stage filter (needs to be done in memory due to complex stage logic)
                if (!string.IsNullOrEmpty(stage))
                {
                    leads = leads.Where(l =>
                    {
                        if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                        {
                            var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                            if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                            {
                                var stageName = stages[l.CurrentStage].Trim();
                                var isClosedStage = l.CurrentStage == stages.Length - 1;

                                // Match full "Closed (Win)" / "Closed (Lost)" names
                                if (isClosedStage && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus))
                                {
                                    var fullStageName = $"{stageName} ({l.ClosedStatus})";
                                    if (fullStageName.Equals(stage, StringComparison.OrdinalIgnoreCase))
                                        return true;
                                }

                                // Match by raw stage name (covers all stages including closed bar from funnel)
                                return stageName.Equals(stage, StringComparison.OrdinalIgnoreCase);
                            }
                        }
                        return false;
                    }).ToList();
                }

                // Apply lead status filter (needs to be done in memory due to complex stage logic)
                if (!string.IsNullOrEmpty(leadStatus))
                {
                    leads = leads.Where(l =>
                    {
                        if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                        {
                            var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                            if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                            {
                                var stageName = stages[l.CurrentStage].Trim();
                                var isClosedStage = l.CurrentStage == stages.Length - 1;
                                if (isClosedStage && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus))
                                {
                                    var fullStageName = $"{stageName} ({l.ClosedStatus})";
                                    return fullStageName.Equals(leadStatus, StringComparison.OrdinalIgnoreCase);
                                }
                                return stageName.Equals(leadStatus, StringComparison.OrdinalIgnoreCase);
                            }
                        }
                        return false;
                    }).ToList();
                }

                // Apply revenue only filter (Closed Win leads)
                if (revenueOnly)
                {
                    leads = leads.Where(l =>
                    {
                        if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                        {
                            var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                            if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                            {
                                var stageName = stages[l.CurrentStage].Trim();
                                var isClosedStage = l.CurrentStage == stages.Length - 1;
                                if (isClosedStage && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus))
                                {
                                    var fullStageName = $"{stageName} ({l.ClosedStatus})";
                                    return fullStageName.Contains("Closed", StringComparison.OrdinalIgnoreCase) &&
                                           fullStageName.Contains("Win", StringComparison.OrdinalIgnoreCase);
                                }
                            }
                        }
                        return false;
                    }).ToList();
                }

                // Apply stat card filter
                if (!string.IsNullOrEmpty(statFilter))
                {
                    if (statFilter == "active")
                    {
                        leads = leads.Where(l =>
                        {
                            if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                            {
                                var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                                return !(l.CurrentStage == stages.Length - 1 && l.IsClosed == true);
                            }
                            return true;
                        }).ToList();
                    }
                    else if (statFilter == "closed")
                    {
                        leads = leads.Where(l =>
                        {
                            if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                            {
                                var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                                return l.CurrentStage == stages.Length - 1 && l.IsClosed == true;
                            }
                            return false;
                        }).ToList();
                    }
                    else if (statFilter == "today")
                    {
                        var dhakaNow = ToDhakaTime(DateTime.UtcNow).Date;
                        var todayLeadIdList = leads.Select(l => l.Id).ToList();

                        var todayMeetingRows = await _context.Meetings
                            .Where(m => todayLeadIdList.Contains(m.LeadId) && !m.IsDeleted)
                            .ToListAsync();
                        var meetingLeadIds = todayMeetingRows
                            .Where(m => ToDhakaTime(DateTime.SpecifyKind(m.MeetingDate, DateTimeKind.Utc)).Date == dhakaNow)
                            .Select(m => m.LeadId).ToHashSet();

                        var todayTaskRows = await _context.Tasks
                            .Where(t => todayLeadIdList.Contains(t.LeadId) && !t.IsDeleted)
                            .ToListAsync();
                        var taskLeadIds = todayTaskRows
                            .Where(t => { var d = t.EndDate ?? t.StartDate ?? t.DateAdded ?? DateTime.UtcNow; return ToDhakaTime(DateTime.SpecifyKind(d, DateTimeKind.Utc)).Date == dhakaNow; })
                            .Select(t => t.LeadId).ToHashSet();

                        var todayLocRows = await _context.Locations
                            .Where(l => todayLeadIdList.Contains(l.LeadId) && !l.IsDeleted)
                            .ToListAsync();
                        var locLeadIds = todayLocRows
                            .Where(l => { var d = l.EndDate ?? l.StartDate ?? l.DateAdded ?? DateTime.UtcNow; return ToDhakaTime(DateTime.SpecifyKind(d, DateTimeKind.Utc)).Date == dhakaNow; })
                            .Select(l => l.LeadId).ToHashSet();

                        var todayEmailRows = await _context.EmailActivities
                            .Where(e => todayLeadIdList.Contains(e.LeadId) && !e.IsDeleted)
                            .ToListAsync();
                        var emailLeadIds = todayEmailRows
                            .Where(e => ToDhakaTime(DateTime.SpecifyKind(e.DateAdded ?? DateTime.UtcNow, DateTimeKind.Utc)).Date == dhakaNow)
                            .Select(e => e.LeadId).ToHashSet();

                        var todayCallRows = await _context.Calls
                            .Where(c => todayLeadIdList.Contains(c.LeadId) && !c.IsDeleted)
                            .ToListAsync();
                        var callLeadIds = todayCallRows
                            .Where(c => ToDhakaTime(DateTime.SpecifyKind(c.CallDate, DateTimeKind.Utc)).Date == dhakaNow)
                            .Select(c => c.LeadId).ToHashSet();

                        var todayLeadIds = meetingLeadIds.Union(taskLeadIds).Union(locLeadIds).Union(emailLeadIds).Union(callLeadIds).ToHashSet();
                        leads = leads.Where(l => todayLeadIds.Contains(l.Id)).ToList();
                    }
                    else if (statFilter == "selfGenerated")
                    {
                        var userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                        leads = leads.Where(l => l.CreatedByUserId == userIdStr).ToList();
                    }
                    else if (statFilter == "delegatedIn")
                    {
                        var userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                        leads = leads.Where(l => l.CreatedByUserId != userIdStr).ToList();
                    }
                    else if (statFilter == "delegatedOut")
                    {
                        // Delegated out: SDR created it but it's assigned to someone else
                        // Need to re-query without the LeadAssigned == userName constraint
                        var userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                        var delegatedOutLeads = await _context.Leads
                            .AsNoTracking()
                            .Include(l => l.Pipeline)
                            .Include(l => l.LeadProducts)
                            .Where(l => !l.IsDeleted
                                && l.CreatedByUserId == userIdStr
                                && l.LeadAssigned != userName
                                && (companyId == null || l.CompanyId == companyId))
                            .OrderByDescending(l => l.DateAdded)
                            .Take(1000)
                            .ToListAsync();
                        leads = delegatedOutLeads;
                    }
                }

                // Calculate last contact for each lead from activities
                var leadIds = leads.Select(l => l.Id).ToList();

                // Get all activities for these leads
                var meetings = await _context.Meetings
                    .Where(m => leadIds.Contains(m.LeadId) && !m.IsDeleted)
                    .Select(m => new { m.LeadId, Date = (DateTime?)m.MeetingDate })
                    .ToListAsync();

                var tasks = await _context.Tasks
                    .Where(t => leadIds.Contains(t.LeadId) && !t.IsDeleted)
                    .Select(t => new { t.LeadId, Date = t.EndDate ?? t.StartDate ?? t.DateAdded })
                    .ToListAsync();

                var locations = await _context.Locations
                    .Where(l => leadIds.Contains(l.LeadId) && !l.IsDeleted)
                    .Select(l => new { l.LeadId, Date = l.EndDate ?? l.StartDate ?? l.DateAdded })
                    .ToListAsync();

                var emails = await _context.EmailActivities
                    .Where(e => leadIds.Contains(e.LeadId) && !e.IsDeleted)
                    .Select(e => new { e.LeadId, Date = e.DateAdded })
                    .ToListAsync();

                var calls = await _context.Calls
                    .Where(c => leadIds.Contains(c.LeadId) && !c.IsDeleted)
                    .Select(c => new { c.LeadId, Date = (DateTime?)c.CallDate })
                    .ToListAsync();

                // Combine all activities and find last contact per lead
                var lastContactDates = leadIds.ToDictionary(
                    id => id,
                    id => {
                        var allDates = meetings.Where(m => m.LeadId == id).Select(m => m.Date)
                            .Concat(tasks.Where(t => t.LeadId == id).Select(t => t.Date))
                            .Concat(locations.Where(l => l.LeadId == id).Select(l => l.Date))
                            .Concat(emails.Where(e => e.LeadId == id).Select(e => e.Date))
                            .Concat(calls.Where(c => c.LeadId == id).Select(c => c.Date))
                            .Where(d => d.HasValue)
                            .Select(d => d.Value);
                        
                        return allDates.Any() ? allDates.Max() : (DateTime?)null;
                    }
                );

                // Calculate activity count per lead
                var activityCounts = leadIds.ToDictionary(
                    id => id,
                    id => {
                        var count = meetings.Count(m => m.LeadId == id)
                            + tasks.Count(t => t.LeadId == id)
                            + locations.Count(l => l.LeadId == id)
                            + emails.Count(e => e.LeadId == id)
                            + calls.Count(c => c.LeadId == id);
                        return count;
                    }
                );


                var leadData = leads.Select(l => {
                    // Get current stage name
                    string currentStageName = "";
                    if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                    {
                        var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                        {
                            currentStageName = stages[l.CurrentStage].Trim();
                            if (l.CurrentStage == stages.Length - 1 && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus))
                            {
                                currentStageName = $"{currentStageName} ({l.ClosedStatus})";
                            }
                        }
                    }

                    // Get product name from LeadProducts if not set on Lead
                    string productName = l.ProductName;
                    if (string.IsNullOrEmpty(productName) && l.LeadProducts != null && l.LeadProducts.Any())
                    {
                        productName = l.LeadProducts.First().ProductName;
                    }

                    return new
                    {
                        id = l.Id,
                        leadNumber = l.LeadNumber ?? "N/A",
                        companyName = l.CompanyName,
                        productName = productName,
                        leadStatus = !string.IsNullOrEmpty(currentStageName) ? currentStageName : "No Stage",
                        startDate = l.StartDate,
                        endDate = l.EndDate,
                        dateAdded = l.DateAdded,
                        lastContactedAt = lastContactDates.ContainsKey(l.Id) ? lastContactDates[l.Id] : null,
                        activityCount = activityCounts.ContainsKey(l.Id) ? activityCounts[l.Id] : 0
                    };
                }).ToList();

                return Json(new { success = true, data = leadData });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving leads", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetSDRDashboardStats
        [HttpGet]
        public async Task<IActionResult> GetSDRDashboardStats()
        {
            try
            {
                var userName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
                if (string.IsNullOrEmpty(userName))
                {
                    return Json(new { success = false, message = "User not found" });
                }

                // Get CompanyId from claims
                var companyIdClaim = User.FindFirst("CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                // Get all leads assigned to this SDR (no filters)
                var allLeads = await _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.LeadAssigned == userName && (companyId == null || l.CompanyId == companyId))
                    .ToListAsync();

                var totalLeads = allLeads.Count;
                
                // Count closed leads
                var closedLeads = allLeads.Count(l =>
                {
                    if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                    {
                        var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        var isClosedStage = l.CurrentStage == stages.Length - 1;
                        return isClosedStage && l.IsClosed == true;
                    }
                    return false;
                });

                var activeLeads = totalLeads - closedLeads;

                // Get ONLY active lead IDs for activity counts
                var activeLeadIds = allLeads.Where(l => l.IsClosed != true).Select(l => l.Id).ToList();
                
                // Count today's activities (using Dhaka time)
                var dhakaToday = ToDhakaTime(DateTime.UtcNow).Date;
                var todayStart = dhakaToday;
                var todayEnd = dhakaToday.AddDays(1).AddSeconds(-1);

                var todayMeetings = await _context.Meetings
                    .Where(m => activeLeadIds.Contains(m.LeadId) && !m.IsDeleted)
                    .ToListAsync();
                var todayMeetingsCount = todayMeetings.Count(m => 
                {
                    var meetingDateDhaka = ToDhakaTime(DateTime.SpecifyKind(m.MeetingDate, DateTimeKind.Utc));
                    return meetingDateDhaka >= todayStart && meetingDateDhaka <= todayEnd;
                });

                var todayTasks = await _context.Tasks
                    .Where(t => activeLeadIds.Contains(t.LeadId) && !t.IsDeleted)
                    .ToListAsync();
                var todayTasksCount = todayTasks.Count(t =>
                {
                    var taskDate = t.EndDate ?? t.StartDate ?? t.DateAdded ?? DateTime.UtcNow;
                    var taskDateDhaka = ToDhakaTime(DateTime.SpecifyKind(taskDate, DateTimeKind.Utc));
                    return taskDateDhaka >= todayStart && taskDateDhaka <= todayEnd;
                });

                var todayLocations = await _context.Locations
                    .Where(l => activeLeadIds.Contains(l.LeadId) && !l.IsDeleted)
                    .ToListAsync();
                var todayLocationsCount = todayLocations.Count(l =>
                {
                    var locDate = l.EndDate ?? l.StartDate ?? l.DateAdded ?? DateTime.UtcNow;
                    var locDateDhaka = ToDhakaTime(DateTime.SpecifyKind(locDate, DateTimeKind.Utc));
                    return locDateDhaka >= todayStart && locDateDhaka <= todayEnd;
                });

                var todayEmails = await _context.EmailActivities
                    .Where(e => activeLeadIds.Contains(e.LeadId) && !e.IsDeleted)
                    .ToListAsync();
                var todayEmailsCount = todayEmails.Count(e =>
                {
                    var emailDateDhaka = ToDhakaTime(DateTime.SpecifyKind(e.DateAdded ?? DateTime.UtcNow, DateTimeKind.Utc));
                    return emailDateDhaka >= todayStart && emailDateDhaka <= todayEnd;
                });

                var todayCalls = await _context.Calls
                    .Where(c => activeLeadIds.Contains(c.LeadId) && !c.IsDeleted)
                    .ToListAsync();
                var todayCallsCount = todayCalls.Count(c =>
                {
                    var callDateDhaka = ToDhakaTime(DateTime.SpecifyKind(c.CallDate, DateTimeKind.Utc));
                    return callDateDhaka >= todayStart && callDateDhaka <= todayEnd;
                });

                var todayActivities = todayMeetingsCount + todayTasksCount + todayLocationsCount + todayEmailsCount + todayCallsCount;

                // Count unique leads with activities today
                var todayMeetingLeadIds = todayMeetings
                    .Where(m => {
                        var meetingDateDhaka = ToDhakaTime(DateTime.SpecifyKind(m.MeetingDate, DateTimeKind.Utc));
                        return meetingDateDhaka >= todayStart && meetingDateDhaka <= todayEnd;
                    })
                    .Select(m => m.LeadId)
                    .ToHashSet();

                var todayTaskLeadIds = todayTasks
                    .Where(t => {
                        var taskDate = t.EndDate ?? t.StartDate ?? t.DateAdded ?? DateTime.UtcNow;
                        var taskDateDhaka = ToDhakaTime(DateTime.SpecifyKind(taskDate, DateTimeKind.Utc));
                        return taskDateDhaka >= todayStart && taskDateDhaka <= todayEnd;
                    })
                    .Select(t => t.LeadId)
                    .ToHashSet();

                var todayLocationLeadIds = todayLocations
                    .Where(l => {
                        var locDate = l.EndDate ?? l.StartDate ?? l.DateAdded ?? DateTime.UtcNow;
                        var locDateDhaka = ToDhakaTime(DateTime.SpecifyKind(locDate, DateTimeKind.Utc));
                        return locDateDhaka >= todayStart && locDateDhaka <= todayEnd;
                    })
                    .Select(l => l.LeadId)
                    .ToHashSet();

                var todayEmailLeadIds = todayEmails
                    .Where(e => {
                        var emailDateDhaka = ToDhakaTime(DateTime.SpecifyKind(e.DateAdded ?? DateTime.UtcNow, DateTimeKind.Utc));
                        return emailDateDhaka >= todayStart && emailDateDhaka <= todayEnd;
                    })
                    .Select(e => e.LeadId)
                    .ToHashSet();

                var todayCallLeadIds = todayCalls
                    .Where(c => {
                        var callDateDhaka = ToDhakaTime(DateTime.SpecifyKind(c.CallDate, DateTimeKind.Utc));
                        return callDateDhaka >= todayStart && callDateDhaka <= todayEnd;
                    })
                    .Select(c => c.LeadId)
                    .ToHashSet();

                var leadsWithActivitiesToday = todayMeetingLeadIds
                    .Union(todayTaskLeadIds)
                    .Union(todayLocationLeadIds)
                    .Union(todayEmailLeadIds)
                    .Union(todayCallLeadIds)
                    .Count();

                return Json(new
                {
                    success = true,
                    totalLeads,
                    activeLeads,
                    closedLeads,
                    todayActivities,
                    leadsWithActivitiesToday
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving stats", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetSDRDelegatedLeadStats
        // Returns 4 delegated-lead KPI counts for the current SDR:
        //   leadsReceived  = all leads where LeadAssigned == sdrName
        //   selfGenerated  = leads where CreatedByUserId == sdrId AND LeadAssigned == sdrName
        //   delegatedIn    = leads where LeadAssigned == sdrName AND CreatedByUserId != sdrId
        //   delegatedOut   = leads where CreatedByUserId == sdrId AND LeadAssigned != sdrName
        [HttpGet]
        public async Task<IActionResult> GetSDRDelegatedLeadStats()
        {
            try
            {
                var userName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
                var userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var companyIdClaim = User.FindFirst("CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                if (string.IsNullOrEmpty(userName))
                    return Json(new { success = false, message = "User not found" });

                var baseQuery = _context.Leads.AsNoTracking()
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId));

                // Leads Received: all leads assigned to this SDR
                var leadsReceived = await baseQuery
                    .CountAsync(l => l.LeadAssigned == userName);

                // Self Generated: SDR created it AND it's assigned to themselves
                var selfGenerated = await baseQuery
                    .CountAsync(l => l.LeadAssigned == userName && l.CreatedByUserId == userIdStr);

                // Delegated In: assigned to this SDR but created by someone else
                var delegatedIn = await baseQuery
                    .CountAsync(l => l.LeadAssigned == userName && l.CreatedByUserId != userIdStr);

                // Delegated Out: SDR created it but it's assigned to someone else
                var delegatedOut = await baseQuery
                    .CountAsync(l => l.CreatedByUserId == userIdStr && l.LeadAssigned != userName);

                return Json(new
                {
                    success = true,
                    leadsReceived,
                    selfGenerated,
                    delegatedIn,
                    delegatedOut
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving delegated lead stats", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetConversionStats
        [HttpGet]
        public async Task<IActionResult> GetConversionStats(string? employeeId = null)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                string? employeeName = null;
                if (!string.IsNullOrEmpty(employeeId) && Guid.TryParse(employeeId, out var employeeGuid))
                {
                    employeeName = await _context.Users
                        .Where(u => u.Id == employeeGuid && u.IsActive && !u.IsDeleted && (companyId == null || u.CompanyId == companyId))
                        .Select(u => u.FullName)
                        .FirstOrDefaultAsync();
                }

                var leadsQuery = _context.Leads.AsNoTracking()
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId));

                if (!string.IsNullOrEmpty(employeeName))
                {
                    leadsQuery = leadsQuery.Where(l => l.LeadAssigned == employeeName);
                }

                var won = await leadsQuery.CountAsync(l => l.IsClosed == true && l.ClosedStatus != null && l.ClosedStatus.ToLower() == "won");
                var lost = await leadsQuery.CountAsync(l => l.IsClosed == true && l.ClosedStatus != null && l.ClosedStatus.ToLower() != "won");

                return Json(new { success = true, won, lost });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving conversion stats", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetRecentActivities
        [HttpGet]
        public async Task<IActionResult> GetRecentActivities()
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;
                var userName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
                var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

                var leadQuery = _context.Leads.AsNoTracking()
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId));

                if (userRole == "SDR" && !string.IsNullOrEmpty(userName))
                {
                    leadQuery = leadQuery.Where(l => l.LeadAssigned == userName);
                }

                var leadIds = await leadQuery.Select(l => l.Id).ToListAsync();

                var meetings = await _context.Meetings.AsNoTracking()
                    .Where(m => !m.IsDeleted && leadIds.Contains(m.LeadId))
                    .Select(m => new
                    {
                        Date = (DateTime?)(m.DateUpdated ?? m.DateAdded ?? m.MeetingDate),
                        Type = "Meeting",
                        Title = m.Subject ?? "Meeting",
                        Description = m.Comments ?? string.Empty
                    })
                    .ToListAsync();

                var calls = await _context.Calls.AsNoTracking()
                    .Where(c => !c.IsDeleted && leadIds.Contains(c.LeadId))
                    .Select(c => new
                    {
                        Date = (DateTime?)(c.DateUpdated ?? c.DateAdded ?? c.CallDate),
                        Type = "Call",
                        Title = c.Subject ?? "Call",
                        Description = c.Comments ?? string.Empty
                    })
                    .ToListAsync();

                var tasks = await _context.Tasks.AsNoTracking()
                    .Where(t => !t.IsDeleted && leadIds.Contains(t.LeadId))
                    .Select(t => new
                    {
                        Date = t.DateUpdated ?? t.DateAdded ?? t.StartDate,
                        Type = "Task",
                        Title = t.TaskName ?? t.Subject ?? "Task",
                        Description = t.Description ?? string.Empty
                    })
                    .ToListAsync();

                var locations = await _context.Locations.AsNoTracking()
                    .Where(l => !l.IsDeleted && leadIds.Contains(l.LeadId))
                    .Select(l => new
                    {
                        Date = l.DateUpdated ?? l.DateAdded ?? l.StartDate,
                        Type = "Site Visit",
                        Title = l.LocationName ?? "Site Visit",
                        Description = l.Description ?? string.Empty
                    })
                    .ToListAsync();

                var emails = await _context.EmailActivities.AsNoTracking()
                    .Where(e => !e.IsDeleted && leadIds.Contains(e.LeadId))
                    .Select(e => new
                    {
                        Date = e.DateUpdated ?? e.DateAdded,
                        Type = "Email",
                        Title = e.Subject ?? "Email",
                        Description = e.BodyHtml ?? string.Empty
                    })
                    .ToListAsync();

                var activities = meetings
                    .Concat(calls)
                    .Concat(tasks)
                    .Concat(locations)
                    .Concat(emails)
                    .OrderByDescending(a => a.Date ?? DateTime.MinValue)
                    .Take(10)
                    .Select(a => new
                    {
                        type = a.Type,
                        title = a.Title,
                        description = a.Description
                    })
                    .ToList();

                return Json(new { success = true, activities });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error loading recent activities", error = ex.Message });
            }
        }

        // // API: GET /Dashboard/GetSDRActivities
        // [HttpGet]
        // public async Task<IActionResult> GetSDRActivities(string type = "all", string dateFilter = "tomorrow")
        // {
        //     try
        //     {
        //         var userName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
        //         if (string.IsNullOrEmpty(userName))
        //         {
        //             return Json(new { success = false, message = "User not found" });
        //         }

        //         // Get leads assigned to this SDR
        //         var leadIds = await _context.Leads
        //             .Where(l => !l.IsDeleted && l.LeadAssigned == userName)
        //             .Select(l => l.Id)
        //             .ToListAsync();

        //         var activities = new List<object>();
        //         var today = DateTime.UtcNow.Date;
        //         var startDate = DateTime.MinValue;
        //         var endDate = DateTime.MaxValue;

        //         if (!string.IsNullOrEmpty(dateFilter))
        //         {
        //             dateFilter = dateFilter.ToLower();
        //             if (dateFilter == "tomorrow")
        //             {
        //                 startDate = today.AddDays(1);
        //                 endDate = today.AddDays(1).AddSeconds(86399); // end of tomorrow
        //             }
        //             else if (dateFilter == "weekly")
        //             {
        //                 startDate = today.AddDays(-(int)today.DayOfWeek);
        //                 endDate = startDate.AddDays(7).AddSeconds(-1);
        //             }
        //             else if (dateFilter == "monthly")
        //             {
        //                 startDate = new DateTime(today.Year, today.Month, 1);
        //                 endDate = startDate.AddMonths(1).AddSeconds(-1);
        //             }
        //             else if (dateFilter == "quarterly")
        //             {
        //                 int currentQuarter = (today.Month - 1) / 3 + 1;
        //                 startDate = new DateTime(today.Year, (currentQuarter - 1) * 3 + 1, 1);
        //                 endDate = startDate.AddMonths(3).AddSeconds(-1);
        //             }
        //             else if (dateFilter == "all")
        //             {
        //                 // keep min/max
        //             }
        //             else if (dateFilter == "today")
        //             {
        //                 startDate = today;
        //                 endDate = today.AddDays(1).AddSeconds(-1);
        //             }
        //         }

        //         type = type?.ToLower() ?? "all";

        //         // Get meetings with tags
        //         if (type == "all" || type == "meeting" || type == "call")
        //         {
        //             var meetings = await _context.Meetings
        //                 .Include(m => m.Tags)
        //                 .Where(m => activeLeadIds.Contains(m.LeadId) && !m.IsDeleted && m.MeetingDate >= startDate && m.MeetingDate <= endDate)
        //                 .OrderByDescending(m => m.MeetingDate)
        //                 .Take(100)
        //                 .ToListAsync();

        //             foreach (var m in meetings)
        //             {
        //                 var lead = await _context.Leads.FindAsync(m.LeadId);
        //                 var nextActions = m.Tags?.Select(t => t.Name).ToList() ?? new List<string>();
                        
        //                 activities.Add(new
        //                 {
        //                     type = "Meeting",
        //                     leadId = m.LeadId,
        //                     leadNumber = lead?.LeadNumber ?? "N/A",
        //                     companyName = lead?.CompanyName ?? "N/A",
        //                     subject = m.Subject,
        //                     description = m.Comments,
        //                     startDate = m.MeetingDate,
        //                     endDate = m.MeetingDate,
        //                     reminderTime = m.ReminderTime,
        //                     isReminderSet = m.IsReminderSet,
        //                     nextActions = nextActions,
        //                     tags = m.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
        //                     color = "green"
        //                 });
        //             }
        //         }

        //         // Get tasks with tags
        //         if (type == "all" || type == "new task" || type == "task")
        //         {
        //             var tasks = await _context.Tasks
        //                 .Include(t => t.Tags)
        //                 .Where(t => leadIds.Contains(t.LeadId) && !t.IsDeleted && ((t.StartDate != null && t.StartDate >= startDate && t.StartDate <= endDate) || (t.StartDate == null && t.DateAdded >= startDate && t.DateAdded <= endDate)))
        //                 .OrderByDescending(t => t.StartDate ?? t.DateAdded)
        //                 .Take(100)
        //                 .ToListAsync();

        //             foreach (var t in tasks)
        //             {
        //                 var lead = await _context.Leads.FindAsync(t.LeadId);
        //                 var nextActions = t.Tags?.Select(tag => tag.Name).ToList() ?? new List<string>();
                        
        //                 activities.Add(new
        //                 {
        //                     type = "Task",
        //                     leadId = t.LeadId,
        //                     leadNumber = lead?.LeadNumber ?? "N/A",
        //                     companyName = lead?.CompanyName ?? "N/A",
        //                     subject = t.Subject ?? "Task",
        //                     description = t.Description,
        //                     startDate = t.StartDate ?? t.DateAdded,
        //                     endDate = t.EndDate ?? (t.StartDate ?? t.DateAdded),
        //                     reminderTime = t.ReminderTime,
        //                     isReminderSet = t.IsReminderSet,
        //                     nextActions = nextActions,
        //                     tags = t.Tags?.Select(tag => tag.Name).ToList() ?? new List<string>(),
        //                     color = "purple"
        //                 });
        //             }
        //         }

        //         // Get locations with tags
        //         if (type == "all" || type == "location")
        //         {
        //             var locations = await _context.Locations
        //                 .Include(l => l.Tags)
        //                 .Where(l => leadIds.Contains(l.LeadId) && !l.IsDeleted && ((l.StartDate != null && l.StartDate >= startDate && l.StartDate <= endDate) || (l.StartDate == null && l.DateAdded >= startDate && l.DateAdded <= endDate)))
        //                 .OrderByDescending(l => l.StartDate ?? l.DateAdded)
        //                 .Take(100)
        //                 .ToListAsync();

        //             foreach (var loc in locations)
        //             {
        //                 var lead = await _context.Leads.FindAsync(loc.LeadId);
        //                 var nextActions = loc.Tags?.Select(t => t.Name).ToList() ?? new List<string>();
                        
        //                 activities.Add(new
        //                 {
        //                     type = "Site Visit",
        //                     leadId = loc.LeadId,
        //                     leadNumber = lead?.LeadNumber ?? "N/A",
        //                     companyName = lead?.CompanyName ?? "N/A",
        //                     subject = loc.LocationName,
        //                     description = loc.Description,
        //                     startDate = loc.StartDate ?? loc.DateAdded,
        //                     endDate = loc.EndDate ?? (loc.StartDate ?? loc.DateAdded),
        //                     reminderTime = loc.ReminderTime,
        //                     isReminderSet = loc.IsReminderSet,
        //                     nextActions = nextActions,
        //                     tags = loc.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
        //                     color = "gray"
        //                 });
        //             }
        //         }

        //         // Get emails
        //         if (type == "all" || type == "email")
        //         {
        //             var emails = await _context.EmailActivities
        //                 .Where(e => leadIds.Contains(e.LeadId) && !e.IsDeleted && e.DateAdded >= startDate && e.DateAdded <= endDate)
        //                 .OrderByDescending(e => e.DateAdded)
        //                 .Take(100)
        //                 .ToListAsync();

        //             foreach (var e in emails)
        //             {
        //                 var lead = await _context.Leads.FindAsync(e.LeadId);
        //                 activities.Add(new
        //                 {
        //                     type = "Email",
        //                     leadId = e.LeadId,
        //                     leadNumber = lead?.LeadNumber ?? "N/A",
        //                     companyName = lead?.CompanyName ?? "N/A",
        //                     subject = e.Subject,
        //                     description = $"To: {e.Recipients}",
        //                     startDate = e.DateAdded,
        //                     endDate = e.DateAdded,
        //                     reminderTime = (DateTime?)null,
        //                     isReminderSet = false,
        //                     nextActions = new List<string>(),
        //                     tags = new List<string>(),
        //                     color = "orange"
        //                 });
        //             }
        //         }

        //         // Sort all activities by date descending
        //         var sortedActivities = activities.OrderByDescending(a => ((dynamic)a).startDate).Take(50).ToList();

        //         return Json(new { success = true, data = sortedActivities });
        //     }
        //     catch (Exception ex)
        //     {
        //         return Json(new { success = false, message = "Error retrieving activities", error = ex.Message });
        //     }
        // }


        [HttpGet]
        public async Task<IActionResult> GetSDRActivities(string type = "all", string dateFilter = "all", Guid? leadId = null)
        {
            try
            {
                var userName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userName) || string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var currentUserId))
                    return Json(new { success = false, message = "User not found" });

                // Get CompanyId from claims to scope activities to current company
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : (Guid?)null;

                // 1. Get leads assigned to this SDR (or a specific lead if selected), scoped to company
                var leadQuery = _context.Leads
                    .Include(l => l.LeadProducts)
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.LeadAssigned == userName && (companyId == null || l.CompanyId == companyId));

                if (leadId.HasValue)
                    leadQuery = leadQuery.Where(l => l.Id == leadId);

                var assignedLeads = await leadQuery.ToListAsync();
                var leadIds = assignedLeads.Select(l => l.Id).ToList();

                // 1b. ALSO get activity IDs where current user is a participant
                var participantActivityIds = await _context.ActivityParticipants
                    .Where(p => p.UserId == currentUserId && !p.IsDeleted && (companyId == null || p.CompanyId == companyId))
                    .Select(p => new { p.ActivityId, p.ActivityType })
                    .ToListAsync();

                // Batch-resolve lead IDs for participant activities (no N+1)
                var participantLeadIds = new List<Guid>();
                var pMeetingIds = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "meeting").Select(p => p.ActivityId).ToList();
                var pCallIds    = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "call").Select(p => p.ActivityId).ToList();
                var pTaskIds    = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "task").Select(p => p.ActivityId).ToList();
                var pLocIds     = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "location").Select(p => p.ActivityId).ToList();
                var pEmailIds   = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "email").Select(p => p.ActivityId).ToList();

                if (pMeetingIds.Any())
                    participantLeadIds.AddRange(await _context.Meetings.Where(m => pMeetingIds.Contains(m.Id)).Select(m => m.LeadId).ToListAsync());
                if (pCallIds.Any())
                    participantLeadIds.AddRange(await _context.Calls.Where(c => pCallIds.Contains(c.Id)).Select(c => c.LeadId).ToListAsync());
                if (pTaskIds.Any())
                    participantLeadIds.AddRange(await _context.Tasks.Where(t => pTaskIds.Contains(t.Id)).Select(t => t.LeadId).ToListAsync());
                if (pLocIds.Any())
                    participantLeadIds.AddRange(await _context.Locations.Where(l => pLocIds.Contains(l.Id)).Select(l => l.LeadId).ToListAsync());
                if (pEmailIds.Any())
                    participantLeadIds.AddRange(await _context.EmailActivities.Where(e => pEmailIds.Contains(e.Id)).Select(e => e.LeadId).ToListAsync());

                participantLeadIds = participantLeadIds.Where(id => !leadIds.Contains(id)).Distinct().ToList();

                // Load participant leads (where user is NOT the lead owner but IS a participant)
                var participantLeads = participantLeadIds.Any()
                    ? await _context.Leads.Include(l => l.LeadProducts).Include(l => l.Pipeline)
                        .Where(l => participantLeadIds.Contains(l.Id) && !l.IsDeleted)
                        .ToListAsync()
                    : new List<CRM.Core.Models.Lead>();

                // Merge both lead lists
                var allLeads = assignedLeads.Concat(participantLeads).Distinct().ToList();
                var allLeadIds = allLeads.Select(l => l.Id).ToList();

                // Fetch all Admin user IDs to identify admin-assigned tasks
                var adminUserIds = await _context.Users.AsNoTracking()
                    .Where(u => u.Role == CRM.Core.Enums.UserRole.Admin && (companyId == null || u.CompanyId == companyId))
                    .Select(u => u.Id.ToString())
                    .ToListAsync();

                // 2. Date filter using Dhaka time
                var dhakaToday = ToDhakaTime(DateTime.UtcNow).Date;
                var startDate = DateTime.MinValue;
                var endDate = DateTime.MaxValue;

                if (!string.IsNullOrEmpty(dateFilter))
                {
                    dateFilter = dateFilter.ToLower();
                    if (dateFilter == "tomorrow") { startDate = dhakaToday.AddDays(1); endDate = dhakaToday.AddDays(2).AddSeconds(-1); }
                    else if (dateFilter == "weekly") { startDate = dhakaToday.AddDays(-(int)dhakaToday.DayOfWeek); endDate = startDate.AddDays(7).AddSeconds(-1); }
                    else if (dateFilter == "monthly") { startDate = new DateTime(dhakaToday.Year, dhakaToday.Month, 1); endDate = startDate.AddMonths(1).AddSeconds(-1); }
                    else if (dateFilter == "today") { startDate = dhakaToday; endDate = dhakaToday.AddDays(1).AddSeconds(-1); }
                    else if (DateTime.TryParse(dateFilter, out var specificDate)) { startDate = specificDate.Date; endDate = specificDate.Date.AddDays(1).AddSeconds(-1); }
                }

                type = type?.ToLower() ?? "all";
                var hasDateFilter = startDate != DateTime.MinValue || endDate != DateTime.MaxValue;

                // Optimized activity queries with joins to leads
                var meetingsQuery = _context.Meetings.AsNoTracking()
                    .Include(m => m.Tags)
                    .Join(_context.Leads.AsNoTracking().Include(l => l.Pipeline), m => m.LeadId, l => l.Id, (m, l) => new { m, l })
                    .Where(x => !x.m.IsDeleted && !x.l.IsDeleted && x.l.CompanyId == companyId);
                
                var participantMeetingIds = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "meeting").Select(p => p.ActivityId).ToList();
                meetingsQuery = meetingsQuery.Where(x => x.l.LeadAssigned == userName || participantMeetingIds.Contains(x.m.Id));

                if (hasDateFilter) meetingsQuery = meetingsQuery.Where(x => x.m.MeetingDate >= startDate && x.m.MeetingDate <= endDate);
                if (type != "all" && type != "meeting") meetingsQuery = meetingsQuery.Where(x => false);
                if (leadId.HasValue) meetingsQuery = meetingsQuery.Where(x => x.l.Id == leadId);

                var callsQuery = _context.Calls.AsNoTracking()
                    .Include(c => c.Tags)
                    .Join(_context.Leads.AsNoTracking().Include(l => l.Pipeline), c => c.LeadId, l => l.Id, (c, l) => new { c, l })
                    .Where(x => !x.c.IsDeleted && !x.l.IsDeleted && x.l.CompanyId == companyId);
                
                var participantCallIds = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "call").Select(p => p.ActivityId).ToList();
                callsQuery = callsQuery.Where(x => x.l.LeadAssigned == userName || participantCallIds.Contains(x.c.Id));

                if (hasDateFilter) callsQuery = callsQuery.Where(x => x.c.CallDate >= startDate && x.c.CallDate <= endDate);
                if (type != "all" && type != "call") callsQuery = callsQuery.Where(x => false);
                if (leadId.HasValue) callsQuery = callsQuery.Where(x => x.l.Id == leadId);

                var tasksQuery = _context.Tasks.AsNoTracking()
                    .Include(t => t.Tags)
                    .Join(_context.Leads.AsNoTracking().Include(l => l.Pipeline), t => t.LeadId, l => l.Id, (t, l) => new { t, l })
                    .Where(x => !x.t.IsDeleted && !x.l.IsDeleted && x.l.CompanyId == companyId);
                
                var participantTaskIds = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "task").Select(p => p.ActivityId).ToList();
                tasksQuery = tasksQuery.Where(x => x.l.LeadAssigned == userName || participantTaskIds.Contains(x.t.Id));

                if (hasDateFilter) tasksQuery = tasksQuery.Where(x => (x.t.EndDate ?? x.t.StartDate ?? x.t.DateAdded) >= startDate && (x.t.EndDate ?? x.t.StartDate ?? x.t.DateAdded) <= endDate);
                if (type != "all" && type != "task" && type != "new task") tasksQuery = tasksQuery.Where(x => false);
                if (leadId.HasValue) tasksQuery = tasksQuery.Where(x => x.l.Id == leadId);

                var locationsQuery = _context.Locations.AsNoTracking()
                    .Include(loc => loc.Tags)
                    .Join(_context.Leads.AsNoTracking().Include(l => l.Pipeline), loc => loc.LeadId, l => l.Id, (loc, l) => new { loc, l })
                    .Where(x => !x.loc.IsDeleted && !x.l.IsDeleted && x.l.CompanyId == companyId);
                
                var participantLocIds = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "location").Select(p => p.ActivityId).ToList();
                locationsQuery = locationsQuery.Where(x => x.l.LeadAssigned == userName || participantLocIds.Contains(x.loc.Id));

                if (hasDateFilter) locationsQuery = locationsQuery.Where(x => (x.loc.EndDate ?? x.loc.StartDate ?? x.loc.DateAdded) >= startDate && (x.loc.EndDate ?? x.loc.StartDate ?? x.loc.DateAdded) <= endDate);
                if (type != "all" && type != "location") locationsQuery = locationsQuery.Where(x => false);
                if (leadId.HasValue) locationsQuery = locationsQuery.Where(x => x.l.Id == leadId);

                var emailsQuery = _context.EmailActivities.AsNoTracking()
                    .Join(_context.Leads.AsNoTracking().Include(l => l.Pipeline), e => e.LeadId, l => l.Id, (e, l) => new { e, l })
                    .Where(x => !x.e.IsDeleted && !x.l.IsDeleted && x.l.CompanyId == companyId);
                
                var participantEmailIds = participantActivityIds.Where(p => p.ActivityType?.ToLower() == "email").Select(p => p.ActivityId).ToList();
                emailsQuery = emailsQuery.Where(x => x.l.LeadAssigned == userName || participantEmailIds.Contains(x.e.Id));

                if (hasDateFilter) emailsQuery = emailsQuery.Where(x => x.e.DateAdded >= startDate && x.e.DateAdded <= endDate);
                if (type != "all" && type != "email") emailsQuery = emailsQuery.Where(x => false);
                if (leadId.HasValue) emailsQuery = emailsQuery.Where(x => x.l.Id == leadId);

                // Execute all queries
                var meetingsFull = await meetingsQuery.ToListAsync();
                var callsFull = await callsQuery.ToListAsync();
                var tasksFull = await tasksQuery.ToListAsync();
                var locationsFull = await locationsQuery.ToListAsync();
                var emailsFull = await emailsQuery.ToListAsync();

                // Simplify for processing
                var meetings = meetingsFull.Select(x => x.m).ToList();
                var calls = callsFull.Select(x => x.c).ToList();
                var tasks = tasksFull.Select(x => x.t).ToList();
                var locations = locationsFull.Select(x => x.loc).ToList();
                var emails = emailsFull.Select(x => x.e).ToList();

                // Fast Lookups
                var leadLookup = meetingsFull.Select(x => x.l)
                    .Concat(callsFull.Select(x => x.l))
                    .Concat(tasksFull.Select(x => x.l))
                    .Concat(locationsFull.Select(x => x.l))
                    .Concat(emailsFull.Select(x => x.l))
                    .DistinctBy(l => l.Id)
                    .ToDictionary(l => l.Id);

                var participantSet = new HashSet<(Guid, string)>(participantActivityIds.Select(p => (p.ActivityId, p.ActivityType)));

                var allActivityIds = meetings.Select(m => m.Id)
                    .Concat(calls.Select(c => c.Id))
                    .Concat(tasks.Select(t => t.Id))
                    .Concat(locations.Select(l => l.Id))
                    .Concat(emails.Select(e => e.Id))
                    .ToList();

                var commentCounts = await _context.ActivityComments.AsNoTracking()
                    .Where(c => allActivityIds.Contains(c.ActivityId) && !c.IsDeleted)
                    .GroupBy(c => new { c.ActivityId, c.ActivityType })
                    .Select(g => new { g.Key.ActivityId, g.Key.ActivityType, Count = g.Count() })
                    .ToDictionaryAsync(x => (x.ActivityId, x.ActivityType), x => x.Count);

                // Fetch latest requirement-fulfillment comment for each activity
                var lastActionsRaw = await _context.ActivityComments.AsNoTracking()
                    .Where(c => allActivityIds.Contains(c.ActivityId) && !c.IsDeleted && !string.IsNullOrEmpty(c.NextAction))
                    .OrderByDescending(c => c.DateAdded)
                    .ToListAsync();
                
                var lastActionsLookup = lastActionsRaw
                    .GroupBy(c => new { c.ActivityId, c.ActivityType })
                    .ToDictionary(g => (g.Key.ActivityId, g.Key.ActivityType), g => g.First());

                var participantsLookup = await _context.ActivityParticipants.AsNoTracking()
                    .Where(p => allActivityIds.Contains(p.ActivityId) && !p.IsDeleted)
                    .GroupBy(p => new { p.ActivityId, p.ActivityType })
                    .Select(g => new { g.Key.ActivityId, g.Key.ActivityType, Participants = g.Select(p => p.UserFullName).ToList() })
                    .ToDictionaryAsync(x => (x.ActivityId, x.ActivityType), x => x.Participants);

                var allUserIds = meetings.Where(m => !string.IsNullOrEmpty(m.UpdatedByUserId)).Select(m => m.UpdatedByUserId)
                    .Concat(calls.Where(c => !string.IsNullOrEmpty(c.UpdatedByUserId)).Select(c => c.UpdatedByUserId))
                    .Concat(tasks.Where(t => !string.IsNullOrEmpty(t.UpdatedByUserId)).Select(t => t.UpdatedByUserId))
                    .Concat(locations.Where(l => !string.IsNullOrEmpty(l.UpdatedByUserId)).Select(l => l.UpdatedByUserId))
                    .Concat(emails.Where(e => !string.IsNullOrEmpty(e.UpdatedByUserId)).Select(e => e.UpdatedByUserId))
                    .Where(id => Guid.TryParse(id, out _))
                    .Select(Guid.Parse)
                    .Distinct()
                    .ToList();

                var userNames = await _context.Users
                    .Where(u => allUserIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id.ToString(), u => u.FullName);

                var activities = new List<object>();

                // 4. Process activities using batch-fetched data (no more N+1 queries!)

                // MEETINGS — filter and bucket by MeetingDate
                foreach (var m in meetings)
                {
                    var lead = leadLookup.GetValueOrDefault(m.LeadId);
                    bool isParticipantActivity = participantSet.Contains((m.Id, "Meeting"));
                    
                    // Use batch-fetched data instead of N+1 queries
                    string? updaterName = null;
                    if (!string.IsNullOrEmpty(m.UpdatedByUserId))
                        userNames.TryGetValue(m.UpdatedByUserId, out updaterName);
                    
                    var commentCount = commentCounts.TryGetValue((m.Id, "Meeting"), out var mcc) ? mcc : 0;
                    var meetingParticipants = participantsLookup.TryGetValue((m.Id, "Meeting"), out var mp) ? mp : new List<string>();
                    
                    var act = (dynamic)MapToActivity(m, m.MeetingDate, "Meeting", "green", m.Subject, m.Comments, "bx-phone-call", lead, m.Tags, dhakaToday);
                    activities.Add(new {
                        activityId = m.Id, activityType = "Meeting",
                        type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName,
                        subject = act.subject, description = act.description, startDate = act.startDate, status = act.status,
                        color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice,
                        stageName = act.stageName, isActive = act.isActive, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate,
                        approvalStatus = act.approvalStatus,
                        activityEndDate = m.MeetingDate,
                        nextActions = m.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                        reminderTime = m.ReminderTime.HasValue ? ToDhakaTime(DateTime.SpecifyKind(m.ReminderTime.Value, DateTimeKind.Unspecified)).ToString("o") : null,
                        isReminderSet = m.IsReminderSet,
                        commentCount = commentCount, updatedByName = updaterName,
                        dateUpdated = m.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(m.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null,
                        participants = meetingParticipants,
                        isParticipant = isParticipantActivity,
                        isAdminActivity = !string.IsNullOrEmpty(m.CreatedByUserId) && adminUserIds.Contains(m.CreatedByUserId),
                        contactPersonId = m.ContactPersonId,
                        contactPersonName = m.ContactPersonName,
                        lastAction = lastActionsLookup.TryGetValue((m.Id, "Meeting"), out var lam) ? lam.NextAction : null,
                        lastActionDate = lastActionsLookup.TryGetValue((m.Id, "Meeting"), out var ldm) ? ldm.NextActionDate?.ToString("d-M-Y") : null
                    });
                }

                // CALLS — filter and bucket by CallDate
                foreach (var c in calls)
                {
                    var lead = leadLookup.GetValueOrDefault(c.LeadId);
                    bool isParticipantActivity = participantSet.Contains((c.Id, "Call"));
                    
                    // Use batch-fetched data instead of N+1 queries
                    string? updaterName = null;
                    if (!string.IsNullOrEmpty(c.UpdatedByUserId))
                        userNames.TryGetValue(c.UpdatedByUserId, out updaterName);
                    
                    var commentCount = commentCounts.TryGetValue((c.Id, "Call"), out var ccc) ? ccc : 0;
                    var callParticipants = participantsLookup.TryGetValue((c.Id, "Call"), out var cp) ? cp : new List<string>();
                    
                    var act = (dynamic)MapToActivity(c, c.CallDate, "Call", "amber", c.Subject, c.Comments, "bx-phone", lead, c.Tags, dhakaToday);
                    activities.Add(new {
                        activityId = c.Id, activityType = "Call",
                        type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName,
                        subject = act.subject, description = act.description, startDate = act.startDate, status = act.status,
                        color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice,
                        stageName = act.stageName, isActive = act.isActive, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate,
                        approvalStatus = act.approvalStatus,
                        activityEndDate = c.CallDate,
                        nextActions = c.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                        reminderTime = c.ReminderTime.HasValue ? ToDhakaTime(DateTime.SpecifyKind(c.ReminderTime.Value, DateTimeKind.Unspecified)).ToString("o") : null,
                        isReminderSet = c.IsReminderSet,
                        commentCount = commentCount, updatedByName = updaterName,
                        dateUpdated = c.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(c.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null,
                        participants = callParticipants,
                        isParticipant = isParticipantActivity,
                        isAdminActivity = !string.IsNullOrEmpty(c.CreatedByUserId) && adminUserIds.Contains(c.CreatedByUserId),
                        contactPersonId = c.ContactPersonId,
                        contactPersonName = c.ContactPersonName,
                        lastAction = lastActionsLookup.TryGetValue((c.Id, "Call"), out var lac) ? lac.NextAction : null,
                        lastActionDate = lastActionsLookup.TryGetValue((c.Id, "Call"), out var ldc) ? ldc.NextActionDate?.ToString("d-M-Y") : null
                    });
                }

                // TASKS — filter and bucket by EndDate (Dhaka); fall back to StartDate if EndDate is null
                foreach (var t in tasks)
                {
                    var bucketDateDhaka = t.EndDate ?? t.StartDate ?? t.DateAdded ?? DateTime.UtcNow;
                    var lead = leadLookup.GetValueOrDefault(t.LeadId);
                    bool isParticipantActivity = participantSet.Contains((t.Id, "Task"));
                    
                    // Use batch-fetched data instead of N+1 queries
                    string? updaterName = null;
                    if (!string.IsNullOrEmpty(t.UpdatedByUserId))
                        userNames.TryGetValue(t.UpdatedByUserId, out updaterName);
                    
                    var commentCount = commentCounts.TryGetValue((t.Id, "Task"), out var tcc) ? tcc : 0;
                    var taskParticipants = participantsLookup.TryGetValue((t.Id, "Task"), out var tp) ? tp : new List<string>();
                    
                    var act = (dynamic)MapToActivity(t, t.StartDate ?? t.DateAdded, "Task", "purple", t.Subject, t.Description, "bx-check-square", lead, t.Tags, dhakaToday);
                    activities.Add(new {
                        activityId = t.Id, activityType = "Task",
                        type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName,
                        subject = act.subject, description = act.description, startDate = act.startDate, status = act.status,
                        color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice,
                        stageName = act.stageName, isActive = act.isActive, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate,
                        approvalStatus = act.approvalStatus,
                        activityEndDate = bucketDateDhaka,
                        nextActions = t.Tags?.Select(tag => tag.Name).ToList() ?? new List<string>(),
                        reminderTime = t.ReminderTime.HasValue ? ToDhakaTime(DateTime.SpecifyKind(t.ReminderTime.Value, DateTimeKind.Unspecified)).ToString("o") : null,
                        isReminderSet = t.IsReminderSet,
                        commentCount = commentCount, updatedByName = updaterName,
                        dateUpdated = t.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(t.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null,
                        participants = taskParticipants,
                        isParticipant = isParticipantActivity,
                        isAdminActivity = !string.IsNullOrEmpty(t.CreatedByUserId) && adminUserIds.Contains(t.CreatedByUserId),
                        contactPersonId = t.ContactPersonId,
                        contactPersonName = t.ContactPersonName,
                        lastAction = lastActionsLookup.TryGetValue((t.Id, "Task"), out var lat) ? lat.NextAction : null,
                        lastActionDate = lastActionsLookup.TryGetValue((t.Id, "Task"), out var ldt) ? ldt.NextActionDate?.ToString("d-M-Y") : null
                    });
                }

                // LOCATIONS — filter and bucket by EndDate (Dhaka); fall back to StartDate
                foreach (var l in locations)
                {
                    var bucketDateDhaka = l.EndDate ?? l.StartDate ?? l.DateAdded ?? DateTime.UtcNow;
                    var lead = leadLookup.GetValueOrDefault(l.LeadId);
                    bool isParticipantActivity = participantSet.Contains((l.Id, "Location"));
                    
                    // Use batch-fetched data instead of N+1 queries
                    string? updaterName = null;
                    if (!string.IsNullOrEmpty(l.UpdatedByUserId))
                        userNames.TryGetValue(l.UpdatedByUserId, out updaterName);
                    
                    var commentCount = commentCounts.TryGetValue((l.Id, "Location"), out var lcc) ? lcc : 0;
                    var locParticipants = participantsLookup.TryGetValue((l.Id, "Location"), out var lp) ? lp : new List<string>();
                    
                    var act = (dynamic)MapToActivity(l, l.StartDate, "Site Visit", "orange", l.LocationName, l.Description, "bx-map", lead, l.Tags, dhakaToday);
                    activities.Add(new {
                        activityId = l.Id, activityType = "Location",
                        type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName,
                        subject = act.subject, description = act.description, startDate = act.startDate, status = act.status,
                        color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice,
                        stageName = act.stageName, isActive = act.isActive, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate,
                        approvalStatus = act.approvalStatus,
                        activityEndDate = bucketDateDhaka,
                        nextActions = l.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                        reminderTime = l.ReminderTime.HasValue ? ToDhakaTime(DateTime.SpecifyKind(l.ReminderTime.Value, DateTimeKind.Unspecified)).ToString("o") : null,
                        isReminderSet = l.IsReminderSet,
                        commentCount = commentCount, updatedByName = updaterName,
                        dateUpdated = l.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(l.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null,
                        participants = locParticipants,
                        isParticipant = isParticipantActivity,
                        isAdminActivity = !string.IsNullOrEmpty(l.CreatedByUserId) && adminUserIds.Contains(l.CreatedByUserId),
                        contactPersonId = l.ContactPersonId,
                        contactPersonName = l.ContactPersonName,
                        lastAction = lastActionsLookup.TryGetValue((l.Id, "Location"), out var lal) ? lal.NextAction : null,
                        lastActionDate = lastActionsLookup.TryGetValue((l.Id, "Location"), out var ldl) ? ldl.NextActionDate?.ToString("d-M-Y") : null
                    });
                }

                // EMAILS — no EndDate, filter by DateAdded
                foreach (var e in emails)
                {
                    var lead = leadLookup.GetValueOrDefault(e.LeadId);
                    bool isParticipantActivity = participantSet.Contains((e.Id, "Email"));
                    
                    // Use batch-fetched data instead of N+1 queries
                    string? updaterName = null;
                    if (!string.IsNullOrEmpty(e.UpdatedByUserId))
                        userNames.TryGetValue(e.UpdatedByUserId, out updaterName);
                    
                    var commentCount = commentCounts.TryGetValue((e.Id, "Email"), out var ecc) ? ecc : 0;
                    var emailParticipants = participantsLookup.TryGetValue((e.Id, "Email"), out var ep) ? ep : new List<string>();
                    
                    var act = (dynamic)MapToActivity(e, e.DateAdded, "Email", "red", e.Subject, e.BodyHtml, "bx-envelope", lead, null, dhakaToday);
                    activities.Add(new {
                        activityId = e.Id, activityType = "Email",
                        type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName,
                        subject = act.subject, description = act.description, startDate = act.startDate, status = act.status,
                        color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice,
                        stageName = act.stageName, isActive = act.isActive, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate,
                        approvalStatus = act.approvalStatus,
                        activityEndDate = act.activityEndDate,
                        nextActions = new List<string>(), reminderTime = (DateTime?)null, isReminderSet = false,
                        commentCount = commentCount, updatedByName = updaterName,
                        dateUpdated = e.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(e.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null,
                        participants = emailParticipants,
                        isParticipant = isParticipantActivity,
                        isAdminActivity = !string.IsNullOrEmpty(e.CreatedByUserId) && adminUserIds.Contains(e.CreatedByUserId),
                        lastAction = lastActionsLookup.TryGetValue((e.Id, "Email"), out var lae) ? lae.NextAction : null,
                        lastActionDate = lastActionsLookup.TryGetValue((e.Id, "Email"), out var lde) ? lde.NextActionDate?.ToString("d-M-Y") : null
                    });
                }

                // 4. Bucketing using Dhaka today — bucket by activityEndDate (end date if set, else start date)
                var allActs = activities.Select(a => (dynamic)a).ToList();

                // Filter activities by due date and completion status
                // IsActive from the activity object determines if it's completed
                var allActsWithDue = allActs.Select(a => {
                    var due = (DateTime)a.activityEndDate;
                    return new { act = a, due };
                }).ToList();

                var overdueList = allActsWithDue
                    .Where(x => (bool)x.act.isActive && x.due.Date < dhakaToday && !(bool)x.act.isClosed)
                    .OrderByDescending(x => (int)x.act.leadStage).ThenByDescending(x => (decimal)x.act.finalPrice).ThenBy(x => x.due)
                    .Select(x => x.act).ToList();

                var todayList = allActsWithDue
                    .Where(x => (bool)x.act.isActive && x.due.Date == dhakaToday && !(bool)x.act.isClosed)
                    .OrderByDescending(x => (int)x.act.leadStage).ThenByDescending(x => (decimal)x.act.finalPrice).ThenBy(x => x.due)
                    .Select(x => x.act).ToList();

                var tomorrowList = allActsWithDue
                    .Where(x => (bool)x.act.isActive && x.due.Date == dhakaToday.AddDays(1) && !(bool)x.act.isClosed)
                    .OrderByDescending(x => (int)x.act.leadStage).ThenByDescending(x => (decimal)x.act.finalPrice).ThenBy(x => x.due)
                    .Select(x => x.act).ToList();

                var upcomingList = allActsWithDue
                    .Where(x => (bool)x.act.isActive && x.due.Date > dhakaToday.AddDays(1) && x.due.Date <= dhakaToday.AddDays(7) && !(bool)x.act.isClosed)
                    .OrderBy(x => x.due)
                    .Select(x => x.act).ToList();

                var olderList = allActsWithDue
                    .Where(x => ((bool)x.act.isActive && x.due.Date > dhakaToday.AddDays(7)) || (!(bool)x.act.isActive && (string)x.act.status == "Done"))
                    .OrderByDescending(x => !(bool)x.act.isActive)
                    .ThenBy(x => x.due)
                    .Select(x => x.act).ToList();

                var bucketedData = new List<object>
                {
                    new { groupName = "Overdue", count = overdueList.Count, items = overdueList },
                    new { groupName = "Today", count = todayList.Count, items = todayList },
                    new { groupName = "Tomorrow", count = tomorrowList.Count, items = tomorrowList },
                    new { groupName = "Upcoming", count = upcomingList.Count, items = upcomingList },
                    new { groupName = "Older", count = olderList.Count, items = olderList }
                };

                var summary = new {
                    overdueCount = overdueList.Count,
                    todayCount = todayList.Count
                };

                return Json(new { success = true, summary = summary, groups = bucketedData });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error", error = ex.Message });
            }
        }

        // API: POST /Dashboard/MarkActivityComplete
        [HttpPost]
        public async Task<IActionResult> MarkActivityComplete([FromBody] MarkActivityCompleteDto dto)
        {
            try
            {
                if (dto == null || dto.ActivityId == Guid.Empty || string.IsNullOrEmpty(dto.ActivityType))
                    return Json(new { success = false, message = "Invalid request" });

                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var now = DateTime.UtcNow;

                var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                var isAdmin = userRole == "Admin" || userRole == "CMO" || userRole == "CSO";

                void UpdateActivityStatus(CRM.Core.Models.BaseMix entity)
                {
                    // Check if activity was previously rejected
                    bool wasRejected = entity.ApprovalStatus == "Rejected";
                    
                    if (entity.IsActive || wasRejected)
                    {
                        // Marking as complete (or re-submitting after rejection)
                        entity.IsActive = false;
                        entity.ApprovalStatus = isAdmin ? "0" : "PendingApproval";
                        Console.WriteLine($"[MarkActivityComplete] Setting activity {dto.ActivityId} to IsActive=false, ApprovalStatus={entity.ApprovalStatus}, IsAdmin={isAdmin}, WasRejected={wasRejected}");
                    }
                    else
                    {
                        // Reopening
                        entity.IsActive = true;
                        entity.ApprovalStatus = "0";
                        Console.WriteLine($"[MarkActivityComplete] Reopening activity {dto.ActivityId} to IsActive=true, ApprovalStatus=0");
                    }
                    entity.DateUpdated = now;
                    entity.UpdatedByUserId = userId;
                }

                CRM.Core.Models.BaseMix? entity = null;
                switch (dto.ActivityType.ToLower())
                {
                    case "meeting":
                        entity = await _context.Meetings.FindAsync(dto.ActivityId);
                        break;
                    case "call":
                        entity = await _context.Calls.FindAsync(dto.ActivityId);
                        break;
                    case "task":
                        entity = await _context.Tasks.FindAsync(dto.ActivityId);
                        break;
                    case "location":
                        entity = await _context.Locations.FindAsync(dto.ActivityId);
                        break;
                    case "email":
                        entity = await _context.EmailActivities.FindAsync(dto.ActivityId);
                        break;
                    default:
                        return Json(new { success = false, message = "Unknown activity type" });
                }

                if (entity == null || entity.IsDeleted)
                    return Json(new { success = false, message = "Not found" });

                UpdateActivityStatus(entity);
                await _context.SaveChangesAsync();

                // If marked for review (not by admin), notify admins
                if (!isAdmin && entity.ApprovalStatus == "PendingApproval")
                {
                    try
                    {
                        var sdrName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? "An SDR";
                        var activityName = (entity as dynamic).Subject ?? (entity as dynamic).LocationName ?? "Activity";
                        var leadId = (entity as dynamic).LeadId as Guid?;
                        var companyIdStr = User.FindFirst("CompanyId")?.Value;
                        
                        Console.WriteLine($"[MarkActivityComplete] Attempting to notify admins - SDR: {sdrName}, Activity: {activityName}, LeadId: {leadId}, CompanyId: {companyIdStr}");
                        
                        if (Guid.TryParse(companyIdStr, out Guid cid))
                        {
                            await _crmNotificationService.NotifyReviewRequiredAsync(dto.ActivityId, dto.ActivityType, activityName, sdrName, leadId, cid);
                            Console.WriteLine($"[MarkActivityComplete] Successfully called NotifyReviewRequiredAsync");
                        }
                        else
                        {
                            Console.WriteLine($"[MarkActivityComplete] ERROR: Failed to parse CompanyId: {companyIdStr}");
                        }
                    }
                    catch (Exception ex) 
                    { 
                        Console.WriteLine($"[MarkActivityComplete] ERROR: Notification failed - {ex.Message}");
                        Console.WriteLine($"[MarkActivityComplete] Stack trace: {ex.StackTrace}");
                    }
                }
                else
                {
                    Console.WriteLine($"[MarkActivityComplete] Skipping notification - IsAdmin: {isAdmin}, ApprovalStatus: {entity.ApprovalStatus}");
                }

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
        
        // API: GET /Dashboard/GetPendingApprovals
        [HttpGet]
        public async Task<IActionResult> GetPendingApprovals(string? userId)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                // Check Admin Access
                var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                if (userRole != "Admin" && userRole != "CMO" && userRole != "CSO")
                    return Json(new { success = false, message = "Unauthorized" });

                // DEBUG: Log the query parameters
                Console.WriteLine($"[GetPendingApprovals] CompanyId: {companyId}, UserRole: {userRole}, UserId filter: {userId ?? "none"}");

                // Fetch pending activities with full details including Tags and Lead info
                var meetings = await _context.Meetings
                    .Include(m => m.Tags)
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive && a.ApprovalStatus == "PendingApproval")
                    .ToListAsync();
                
                Console.WriteLine($"[GetPendingApprovals] Found {meetings.Count} pending meetings");
                
                var calls = await _context.Calls
                    .Include(c => c.Tags)
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive && a.ApprovalStatus == "PendingApproval")
                    .ToListAsync();
                
                Console.WriteLine($"[GetPendingApprovals] Found {calls.Count} pending calls");
                
                var tasks = await _context.Tasks
                    .Include(t => t.Tags)
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive && a.ApprovalStatus == "PendingApproval")
                    .ToListAsync();
                
                Console.WriteLine($"[GetPendingApprovals] Found {tasks.Count} pending tasks");
                
                var locations = await _context.Locations
                    .Include(l => l.Tags)
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive && a.ApprovalStatus == "PendingApproval")
                    .ToListAsync();
                
                Console.WriteLine($"[GetPendingApprovals] Found {locations.Count} pending locations");
                
                var emails = await _context.EmailActivities
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive && a.ApprovalStatus == "PendingApproval")
                    .ToListAsync();

                Console.WriteLine($"[GetPendingApprovals] Found {emails.Count} pending emails");
                Console.WriteLine($"[GetPendingApprovals] Total pending activities: {meetings.Count + calls.Count + tasks.Count + locations.Count + emails.Count}");

                // Filter by user if specified
                if (!string.IsNullOrEmpty(userId))
                {
                    meetings = meetings.Where(m => m.UpdatedByUserId == userId).ToList();
                    calls = calls.Where(c => c.UpdatedByUserId == userId).ToList();
                    tasks = tasks.Where(t => t.UpdatedByUserId == userId).ToList();
                    locations = locations.Where(l => l.UpdatedByUserId == userId).ToList();
                    emails = emails.Where(e => e.UpdatedByUserId == userId).ToList();
                }

                // Get all lead IDs
                var leadIds = meetings.Select(m => m.LeadId)
                    .Concat(calls.Select(c => c.LeadId))
                    .Concat(tasks.Select(t => t.LeadId))
                    .Concat(locations.Select(l => l.LeadId))
                    .Concat(emails.Select(e => e.LeadId))
                    .Distinct().ToList();

                // Fetch leads with pipeline info
                var leads = await _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => leadIds.Contains(l.Id) && !l.IsDeleted)
                    .ToListAsync();
                
                var leadLookup = leads.ToDictionary(l => l.Id, l => l);

                // Get user names for updatedBy
                var userIds = meetings.Select(m => m.UpdatedByUserId)
                    .Concat(calls.Select(c => c.UpdatedByUserId))
                    .Concat(tasks.Select(t => t.UpdatedByUserId))
                    .Concat(locations.Select(l => l.UpdatedByUserId))
                    .Concat(emails.Select(e => e.UpdatedByUserId))
                    .Where(u => !string.IsNullOrEmpty(u) && Guid.TryParse(u, out _))
                    .Select(Guid.Parse)
                    .Distinct().ToList();
                
                var users = await _context.Users
                    .Where(u => userIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id.ToString(), u => u.FullName ?? u.ContactEmail);

                // Get participants for all activities
                var activityIds = meetings.Select(m => (m.Id, "Meeting"))
                    .Concat(calls.Select(c => (c.Id, "Call")))
                    .Concat(tasks.Select(t => (t.Id, "Task")))
                    .Concat(locations.Select(l => (l.Id, "Location")))
                    .Concat(emails.Select(e => (e.Id, "Email")))
                    .ToList();

                var participants = await _context.ActivityParticipants
                    .Where(p => !p.IsDeleted && p.CompanyId == companyId)
                    .ToListAsync();

                var participantsLookup = participants
                    .GroupBy(p => (p.ActivityId, p.ActivityType))
                    .ToDictionary(
                        g => g.Key,
                        g => g.Select(p => p.UserFullName ?? "Unknown").ToList()
                    );

                // Get comment counts
                var comments = await _context.ActivityComments
                    .Where(c => !c.IsDeleted && c.CompanyId == companyId)
                    .ToListAsync();

                var commentCounts = comments
                    .GroupBy(c => (c.ActivityId, c.ActivityType))
                    .ToDictionary(g => g.Key, g => g.Count());

                var dhakaToday = ToDhakaTime(DateTime.UtcNow).Date;

                // Helper function to get stage info
                string GetStageName(Guid leadId)
                {
                    if (!leadLookup.TryGetValue(leadId, out var lead) || lead.Pipeline == null || string.IsNullOrEmpty(lead.Pipeline.Stage))
                        return "";
                    
                    var stages = lead.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    if (lead.CurrentStage >= 0 && lead.CurrentStage < stages.Length)
                    {
                        var stageName = stages[lead.CurrentStage].Trim();
                        var isLastStage = lead.CurrentStage == stages.Length - 1;
                        if (isLastStage && lead.IsClosed == true && !string.IsNullOrEmpty(lead.ClosedStatus))
                        {
                            return $"{stageName} ({lead.ClosedStatus})";
                        }
                        return stageName;
                    }
                    return "";
                }

                decimal GetFinalPrice(Guid leadId)
                {
                    if (!leadLookup.TryGetValue(leadId, out var lead))
                        return 0;
                    return (lead.Amount ?? 0) - (lead.Discount ?? 0);
                }

                // Map meetings to detailed format
                var meetingResults = meetings.Select(m => {
                    var lead = leadLookup.GetValueOrDefault(m.LeadId);
                    var commentCount = commentCounts.TryGetValue((m.Id, "Meeting"), out var mcc) ? mcc : 0;
                    var meetingParticipants = participantsLookup.TryGetValue((m.Id, "Meeting"), out var mp) ? mp : new List<string>();
                    var updaterName = !string.IsNullOrEmpty(m.UpdatedByUserId) && users.ContainsKey(m.UpdatedByUserId) ? users[m.UpdatedByUserId] : "Unknown";
                    
                    return new
                    {
                        activityId = m.Id,
                        activityType = "Meeting",
                        type = "Meeting",
                        leadId = m.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = m.Subject,
                        description = m.Comments,
                        startDate = m.DateAdded,
                        activityEndDate = m.MeetingDate,
                        endDate = lead?.EndDate,
                        approvalStatus = m.ApprovalStatus,
                        isActive = m.IsActive,
                        status = m.ApprovalStatus,
                        tags = m.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                        stageName = GetStageName(m.LeadId),
                        finalPrice = GetFinalPrice(m.LeadId),
                        reminderTime = m.ReminderTime?.ToString("o"),
                        isReminderSet = m.IsReminderSet,
                        commentCount = commentCount,
                        updatedByName = updaterName,
                        dateUpdated = m.DateUpdated?.ToString("o"),
                        participants = meetingParticipants,
                        contactPersonName = m.ContactPersonName,
                        employeeName = updaterName,
                        timestamp = m.DateUpdated?.ToString("MMM dd, yyyy HH:mm") ?? "N/A"
                    };
                }).ToList();

                // Map calls to detailed format
                var callResults = calls.Select(c => {
                    var lead = leadLookup.GetValueOrDefault(c.LeadId);
                    var commentCount = commentCounts.TryGetValue((c.Id, "Call"), out var ccc) ? ccc : 0;
                    var callParticipants = participantsLookup.TryGetValue((c.Id, "Call"), out var cp) ? cp : new List<string>();
                    var updaterName = !string.IsNullOrEmpty(c.UpdatedByUserId) && users.ContainsKey(c.UpdatedByUserId) ? users[c.UpdatedByUserId] : "Unknown";
                    
                    return new
                    {
                        activityId = c.Id,
                        activityType = "Call",
                        type = "Call",
                        leadId = c.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = c.Subject,
                        description = c.Comments,
                        startDate = c.DateAdded,
                        activityEndDate = c.CallDate,
                        endDate = lead?.EndDate,
                        approvalStatus = c.ApprovalStatus,
                        isActive = c.IsActive,
                        status = c.ApprovalStatus,
                        tags = c.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                        stageName = GetStageName(c.LeadId),
                        finalPrice = GetFinalPrice(c.LeadId),
                        reminderTime = c.ReminderTime?.ToString("o"),
                        isReminderSet = c.IsReminderSet,
                        commentCount = commentCount,
                        updatedByName = updaterName,
                        dateUpdated = c.DateUpdated?.ToString("o"),
                        participants = callParticipants,
                        contactPersonName = c.ContactPersonName,
                        employeeName = updaterName,
                        timestamp = c.DateUpdated?.ToString("MMM dd, yyyy HH:mm") ?? "N/A"
                    };
                }).ToList();

                // Map tasks to detailed format
                var taskResults = tasks.Select(t => {
                    var lead = leadLookup.GetValueOrDefault(t.LeadId);
                    var commentCount = commentCounts.TryGetValue((t.Id, "Task"), out var tcc) ? tcc : 0;
                    var taskParticipants = participantsLookup.TryGetValue((t.Id, "Task"), out var tp) ? tp : new List<string>();
                    var updaterName = !string.IsNullOrEmpty(t.UpdatedByUserId) && users.ContainsKey(t.UpdatedByUserId) ? users[t.UpdatedByUserId] : "Unknown";
                    
                    return new
                    {
                        activityId = t.Id,
                        activityType = "Task",
                        type = "Task",
                        leadId = t.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = t.Subject,
                        description = t.Description,
                        startDate = t.DateAdded,
                        activityEndDate = t.EndDate ?? t.StartDate ?? t.DateAdded,
                        endDate = lead?.EndDate,
                        approvalStatus = t.ApprovalStatus,
                        isActive = t.IsActive,
                        status = t.ApprovalStatus,
                        tags = t.Tags?.Select(tag => tag.Name).ToList() ?? new List<string>(),
                        stageName = GetStageName(t.LeadId),
                        finalPrice = GetFinalPrice(t.LeadId),
                        reminderTime = t.ReminderTime?.ToString("o"),
                        isReminderSet = t.IsReminderSet,
                        commentCount = commentCount,
                        updatedByName = updaterName,
                        dateUpdated = t.DateUpdated?.ToString("o"),
                        participants = taskParticipants,
                        contactPersonName = t.ContactPersonName,
                        employeeName = updaterName,
                        timestamp = t.DateUpdated?.ToString("MMM dd, yyyy HH:mm") ?? "N/A"
                    };
                }).ToList();

                // Map locations to detailed format
                var locationResults = locations.Select(l => {
                    var lead = leadLookup.GetValueOrDefault(l.LeadId);
                    var commentCount = commentCounts.TryGetValue((l.Id, "Location"), out var lcc) ? lcc : 0;
                    var locParticipants = participantsLookup.TryGetValue((l.Id, "Location"), out var lp) ? lp : new List<string>();
                    var updaterName = !string.IsNullOrEmpty(l.UpdatedByUserId) && users.ContainsKey(l.UpdatedByUserId) ? users[l.UpdatedByUserId] : "Unknown";
                    
                    return new
                    {
                        activityId = l.Id,
                        activityType = "Location",
                        type = "Site Visit",
                        leadId = l.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = l.LocationName,
                        description = l.Description,
                        startDate = l.DateAdded,
                        activityEndDate = l.EndDate ?? l.StartDate ?? l.DateAdded,
                        endDate = lead?.EndDate,
                        approvalStatus = l.ApprovalStatus,
                        isActive = l.IsActive,
                        status = l.ApprovalStatus,
                        tags = l.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                        stageName = GetStageName(l.LeadId),
                        finalPrice = GetFinalPrice(l.LeadId),
                        reminderTime = l.ReminderTime?.ToString("o"),
                        isReminderSet = l.IsReminderSet,
                        commentCount = commentCount,
                        updatedByName = updaterName,
                        dateUpdated = l.DateUpdated?.ToString("o"),
                        participants = locParticipants,
                        contactPersonName = l.ContactPersonName,
                        employeeName = updaterName,
                        timestamp = l.DateUpdated?.ToString("MMM dd, yyyy HH:mm") ?? "N/A"
                    };
                }).ToList();

                // Map emails to detailed format
                var emailResults = emails.Select(e => {
                    var lead = leadLookup.GetValueOrDefault(e.LeadId);
                    var commentCount = commentCounts.TryGetValue((e.Id, "Email"), out var ecc) ? ecc : 0;
                    var emailParticipants = participantsLookup.TryGetValue((e.Id, "Email"), out var ep) ? ep : new List<string>();
                    var updaterName = !string.IsNullOrEmpty(e.UpdatedByUserId) && users.ContainsKey(e.UpdatedByUserId) ? users[e.UpdatedByUserId] : "Unknown";
                    
                    return new
                    {
                        activityId = e.Id,
                        activityType = "Email",
                        type = "Email",
                        leadId = e.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = e.Subject,
                        description = e.BodyHtml,
                        startDate = e.DateAdded,
                        activityEndDate = e.DateAdded,
                        endDate = lead?.EndDate,
                        approvalStatus = e.ApprovalStatus,
                        isActive = e.IsActive,
                        status = e.ApprovalStatus,
                        tags = new List<string>(),
                        stageName = GetStageName(e.LeadId),
                        finalPrice = GetFinalPrice(e.LeadId),
                        reminderTime = (string?)null,
                        isReminderSet = false,
                        commentCount = commentCount,
                        updatedByName = updaterName,
                        dateUpdated = e.DateUpdated?.ToString("o"),
                        participants = emailParticipants,
                        contactPersonName = (string?)null,
                        employeeName = updaterName,
                        timestamp = e.DateUpdated?.ToString("MMM dd, yyyy HH:mm") ?? "N/A"
                    };
                }).ToList();

                // Combine all results
                var allResults = meetingResults.Cast<object>()
                    .Concat(callResults.Cast<object>())
                    .Concat(taskResults.Cast<object>())
                    .Concat(locationResults.Cast<object>())
                    .Concat(emailResults.Cast<object>())
                    .OrderByDescending(a => ((dynamic)a).dateUpdated)
                    .ToList();

                return Json(new { success = true, data = allResults });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // API: GET /Dashboard/GetSDRPendingApprovals
        [HttpGet]
        public async Task<IActionResult> GetSDRPendingApprovals()
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                    return Json(new { success = false, message = "User not found" });

                // Fetch pending activities with full details including Tags
                var meetings = await _context.Meetings
                    .Include(m => m.Tags)
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive && a.ApprovalStatus == "PendingApproval" && a.UpdatedByUserId == userId)
                    .ToListAsync();
                
                var calls = await _context.Calls
                    .Include(c => c.Tags)
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive && a.ApprovalStatus == "PendingApproval" && a.UpdatedByUserId == userId)
                    .ToListAsync();
                
                var tasks = await _context.Tasks
                    .Include(t => t.Tags)
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive && a.ApprovalStatus == "PendingApproval" && a.UpdatedByUserId == userId)
                    .ToListAsync();
                
                var locations = await _context.Locations
                    .Include(l => l.Tags)
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive && a.ApprovalStatus == "PendingApproval" && a.UpdatedByUserId == userId)
                    .ToListAsync();
                
                var emails = await _context.EmailActivities
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive && a.ApprovalStatus == "PendingApproval" && a.UpdatedByUserId == userId)
                    .ToListAsync();

                // Get all lead IDs
                var leadIds = meetings.Select(m => m.LeadId)
                    .Concat(calls.Select(c => c.LeadId))
                    .Concat(tasks.Select(t => t.LeadId))
                    .Concat(locations.Select(l => l.LeadId))
                    .Concat(emails.Select(e => e.LeadId))
                    .Distinct().ToList();

                // Fetch leads with pipeline info
                var leads = await _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => leadIds.Contains(l.Id) && !l.IsDeleted)
                    .ToListAsync();
                
                var leadLookup = leads.ToDictionary(l => l.Id, l => l);

                // Get participants for all activities
                var participants = await _context.ActivityParticipants
                    .Where(p => !p.IsDeleted && p.CompanyId == companyId)
                    .ToListAsync();

                var participantsLookup = participants
                    .GroupBy(p => (p.ActivityId, p.ActivityType))
                    .ToDictionary(
                        g => g.Key,
                        g => g.Select(p => p.UserFullName ?? "Unknown").ToList()
                    );

                // Get comment counts
                var comments = await _context.ActivityComments
                    .Where(c => !c.IsDeleted && c.CompanyId == companyId)
                    .ToListAsync();

                var commentCounts = comments
                    .GroupBy(c => (c.ActivityId, c.ActivityType))
                    .ToDictionary(g => g.Key, g => g.Count());

                // Helper function to get stage info
                string GetStageName(Guid leadId)
                {
                    if (!leadLookup.TryGetValue(leadId, out var lead) || lead.Pipeline == null || string.IsNullOrEmpty(lead.Pipeline.Stage))
                        return "";
                    
                    var stages = lead.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    if (lead.CurrentStage >= 0 && lead.CurrentStage < stages.Length)
                    {
                        var stageName = stages[lead.CurrentStage].Trim();
                        var isLastStage = lead.CurrentStage == stages.Length - 1;
                        if (isLastStage && lead.IsClosed == true && !string.IsNullOrEmpty(lead.ClosedStatus))
                        {
                            return $"{stageName} ({lead.ClosedStatus})";
                        }
                        return stageName;
                    }
                    return "";
                }

                decimal GetFinalPrice(Guid leadId)
                {
                    if (!leadLookup.TryGetValue(leadId, out var lead))
                        return 0;
                    return (lead.Amount ?? 0) - (lead.Discount ?? 0);
                }

                // Map meetings to detailed format
                var meetingResults = meetings.Select(m => {
                    var lead = leadLookup.GetValueOrDefault(m.LeadId);
                    var commentCount = commentCounts.TryGetValue((m.Id, "Meeting"), out var mcc) ? mcc : 0;
                    var meetingParticipants = participantsLookup.TryGetValue((m.Id, "Meeting"), out var mp) ? mp : new List<string>();
                    
                    return new
                    {
                        activityId = m.Id,
                        activityType = "Meeting",
                        type = "Meeting",
                        leadId = m.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = m.Subject,
                        description = m.Comments,
                        startDate = m.DateAdded,
                        activityEndDate = m.MeetingDate,
                        endDate = lead?.EndDate,
                        status = "PendingApproval",
                        tags = m.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                        stageName = GetStageName(m.LeadId),
                        finalPrice = GetFinalPrice(m.LeadId),
                        reminderTime = m.ReminderTime?.ToString("o"),
                        isReminderSet = m.IsReminderSet,
                        commentCount = commentCount,
                        dateUpdated = m.DateUpdated?.ToString("o"),
                        participants = meetingParticipants,
                        contactPersonName = m.ContactPersonName,
                        timestamp = m.DateUpdated?.ToString("MMM dd, yyyy HH:mm") ?? "N/A"
                    };
                }).ToList();

                // Map calls to detailed format
                var callResults = calls.Select(c => {
                    var lead = leadLookup.GetValueOrDefault(c.LeadId);
                    var commentCount = commentCounts.TryGetValue((c.Id, "Call"), out var ccc) ? ccc : 0;
                    var callParticipants = participantsLookup.TryGetValue((c.Id, "Call"), out var cp) ? cp : new List<string>();
                    
                    return new
                    {
                        activityId = c.Id,
                        activityType = "Call",
                        type = "Call",
                        leadId = c.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = c.Subject,
                        description = c.Comments,
                        startDate = c.DateAdded,
                        activityEndDate = c.CallDate,
                        endDate = lead?.EndDate,
                        status = "PendingApproval",
                        tags = c.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                        stageName = GetStageName(c.LeadId),
                        finalPrice = GetFinalPrice(c.LeadId),
                        reminderTime = c.ReminderTime?.ToString("o"),
                        isReminderSet = c.IsReminderSet,
                        commentCount = commentCount,
                        dateUpdated = c.DateUpdated?.ToString("o"),
                        participants = callParticipants,
                        contactPersonName = c.ContactPersonName,
                        timestamp = c.DateUpdated?.ToString("MMM dd, yyyy HH:mm") ?? "N/A"
                    };
                }).ToList();

                // Map tasks to detailed format
                var taskResults = tasks.Select(t => {
                    var lead = leadLookup.GetValueOrDefault(t.LeadId);
                    var commentCount = commentCounts.TryGetValue((t.Id, "Task"), out var tcc) ? tcc : 0;
                    var taskParticipants = participantsLookup.TryGetValue((t.Id, "Task"), out var tp) ? tp : new List<string>();
                    
                    return new
                    {
                        activityId = t.Id,
                        activityType = "Task",
                        type = "Task",
                        leadId = t.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = t.Subject,
                        description = t.Description,
                        startDate = t.DateAdded,
                        activityEndDate = t.EndDate ?? t.StartDate ?? t.DateAdded,
                        endDate = lead?.EndDate,
                        status = "PendingApproval",
                        tags = t.Tags?.Select(tag => tag.Name).ToList() ?? new List<string>(),
                        stageName = GetStageName(t.LeadId),
                        finalPrice = GetFinalPrice(t.LeadId),
                        reminderTime = t.ReminderTime?.ToString("o"),
                        isReminderSet = t.IsReminderSet,
                        commentCount = commentCount,
                        dateUpdated = t.DateUpdated?.ToString("o"),
                        participants = taskParticipants,
                        contactPersonName = t.ContactPersonName,
                        timestamp = t.DateUpdated?.ToString("MMM dd, yyyy HH:mm") ?? "N/A"
                    };
                }).ToList();

                // Map locations to detailed format
                var locationResults = locations.Select(l => {
                    var lead = leadLookup.GetValueOrDefault(l.LeadId);
                    var commentCount = commentCounts.TryGetValue((l.Id, "Location"), out var lcc) ? lcc : 0;
                    var locParticipants = participantsLookup.TryGetValue((l.Id, "Location"), out var lp) ? lp : new List<string>();
                    
                    return new
                    {
                        activityId = l.Id,
                        activityType = "Location",
                        type = "Site Visit",
                        leadId = l.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = l.LocationName,
                        description = l.Description,
                        startDate = l.DateAdded,
                        activityEndDate = l.EndDate ?? l.StartDate ?? l.DateAdded,
                        endDate = lead?.EndDate,
                        status = "PendingApproval",
                        tags = l.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                        stageName = GetStageName(l.LeadId),
                        finalPrice = GetFinalPrice(l.LeadId),
                        reminderTime = l.ReminderTime?.ToString("o"),
                        isReminderSet = l.IsReminderSet,
                        commentCount = commentCount,
                        dateUpdated = l.DateUpdated?.ToString("o"),
                        participants = locParticipants,
                        contactPersonName = l.ContactPersonName,
                        timestamp = l.DateUpdated?.ToString("MMM dd, yyyy HH:mm") ?? "N/A"
                    };
                }).ToList();

                // Map emails to detailed format
                var emailResults = emails.Select(e => {
                    var lead = leadLookup.GetValueOrDefault(e.LeadId);
                    var commentCount = commentCounts.TryGetValue((e.Id, "Email"), out var ecc) ? ecc : 0;
                    var emailParticipants = participantsLookup.TryGetValue((e.Id, "Email"), out var ep) ? ep : new List<string>();
                    
                    return new
                    {
                        activityId = e.Id,
                        activityType = "Email",
                        type = "Email",
                        leadId = e.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = e.Subject,
                        description = e.BodyHtml,
                        startDate = e.DateAdded,
                        activityEndDate = e.DateAdded,
                        endDate = lead?.EndDate,
                        status = "PendingApproval",
                        tags = new List<string>(),
                        stageName = GetStageName(e.LeadId),
                        finalPrice = GetFinalPrice(e.LeadId),
                        reminderTime = (string?)null,
                        isReminderSet = false,
                        commentCount = commentCount,
                        dateUpdated = e.DateUpdated?.ToString("o"),
                        participants = emailParticipants,
                        contactPersonName = (string?)null,
                        timestamp = e.DateUpdated?.ToString("MMM dd, yyyy HH:mm") ?? "N/A"
                    };
                }).ToList();

                // Combine all results
                var allResults = meetingResults.Cast<object>()
                    .Concat(callResults.Cast<object>())
                    .Concat(taskResults.Cast<object>())
                    .Concat(locationResults.Cast<object>())
                    .Concat(emailResults.Cast<object>())
                    .OrderByDescending(a => ((dynamic)a).dateUpdated)
                    .ToList();

                return Json(new { success = true, data = allResults });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> ApproveActivity([FromBody] MarkActivityCompleteDto dto)
        {
            try
            {
                var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                if (userRole != "Admin" && userRole != "CMO" && userRole != "CSO")
                    return Json(new { success = false, message = "Unauthorized" });

                CRM.Core.Models.BaseMix? entity = dto.ActivityType.ToLower() switch
                {
                    "meeting" => await _context.Meetings.FindAsync(dto.ActivityId),
                    "call" => await _context.Calls.FindAsync(dto.ActivityId),
                    "task" => await _context.Tasks.FindAsync(dto.ActivityId),
                    "location" => await _context.Locations.FindAsync(dto.ActivityId),
                    "email" => await _context.EmailActivities.FindAsync(dto.ActivityId),
                    _ => null
                };

                if (entity == null) return Json(new { success = false, message = "Not found" });

                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                entity.ApprovalStatus = "0"; // "0" means approved/normal state
                entity.DateUpdated = DateTime.UtcNow;
                entity.UpdatedByUserId = userId;
                await _context.SaveChangesAsync();
                
                Console.WriteLine($"[ApproveActivity] Approved activity {dto.ActivityId} of type {dto.ActivityType}, set ApprovalStatus=0");

                // #8 Task completed notification (InApp + Push) for Admin
                if (dto.ActivityType.Equals("task", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        var task = await _context.Tasks.FindAsync(dto.ActivityId);
                        if (task != null)
                        {
                            var completedByUser = await _context.Users.FirstOrDefaultAsync(u => u.Id.ToString() == task.CreatedByUserId);
                            await _crmNotificationService.NotifyTaskCompletedAsync(
                                task.Id, task.Subject ?? "Untitled Task",
                                completedByUser?.FullName ?? "Unknown",
                                task.LeadId, task.CompanyId);
                        }
                    }
                    catch (Exception notifEx) { Console.WriteLine($"Task completion notification failed: {notifEx.Message}"); }
                }

                // Notify the SDR that their activity was approved
                try
                {
                    // The person who last updated the status (to PendingApproval) is the SDR
                    var requesterId = entity.UpdatedByUserId; 
                    if (string.IsNullOrEmpty(requesterId)) requesterId = entity.CreatedByUserId;

                    if (!string.IsNullOrEmpty(requesterId) && Guid.TryParse(requesterId, out Guid sdrId))
                    {
                        var activityName = (entity as dynamic).Subject ?? (entity as dynamic).LocationName ?? "Activity";
                        var companyIdStr = User.FindFirst("CompanyId")?.Value;
                        if (Guid.TryParse(companyIdStr, out Guid cid))
                        {
                            await _crmNotificationService.NotifyPendingApprovalActionAsync(
                                dto.ActivityId, "Activity", dto.ActivityType, true, 
                                $"Your {dto.ActivityType} \"{activityName}\" has been approved.", 
                                sdrId, cid);
                        }
                    }
                }
                catch (Exception) { /* notification failed */ }

                return Json(new { success = true });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        [HttpPost]
        public async Task<IActionResult> RejectActivity([FromBody] MarkActivityCompleteDto dto)
        {
            try
            {
                var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                if (userRole != "Admin" && userRole != "CMO" && userRole != "CSO")
                    return Json(new { success = false, message = "Unauthorized" });

                CRM.Core.Models.BaseMix? entity = dto.ActivityType.ToLower() switch
                {
                    "meeting" => await _context.Meetings.FindAsync(dto.ActivityId),
                    "call" => await _context.Calls.FindAsync(dto.ActivityId),
                    "task" => await _context.Tasks.FindAsync(dto.ActivityId),
                    "location" => await _context.Locations.FindAsync(dto.ActivityId),
                    "email" => await _context.EmailActivities.FindAsync(dto.ActivityId),
                    _ => null
                };

                if (entity == null) return Json(new { success = false, message = "Not found" });

                entity.IsActive = true; // Reopen
                entity.ApprovalStatus = "Rejected"; // Mark rejected
                entity.DateUpdated = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                
                Console.WriteLine($"[RejectActivity] Rejected activity {dto.ActivityId} of type {dto.ActivityType}, set IsActive=true, ApprovalStatus=Rejected");

                // #2 Reject notification (InApp)
                try
                {
                    // For activity rejection, we notify the SDR who updated it
                    var userIdToNotify = entity.UpdatedByUserId ?? entity.CreatedByUserId;
                    if (!string.IsNullOrEmpty(userIdToNotify) && Guid.TryParse(userIdToNotify, out Guid sdrId))
                    {
                        var title = $"{dto.ActivityType} Rejected";
                        // Get lead info if possible
                        var leadId = (entity as CRM.Core.Models.NewTask)?.LeadId 
                                     ?? (entity as CRM.Core.Models.Meeting)?.LeadId
                                     ?? (entity as CRM.Core.Models.Call)?.LeadId
                                     ?? (entity as CRM.Core.Models.Location)?.LeadId;
                        var leadName = "Unknown Lead";
                        if (leadId != null) {
                            var l = await _context.Leads.FindAsync(leadId);
                            if (l != null) leadName = l.CompanyName ?? "Unknown";
                        }
                        await _crmNotificationService.NotifyPendingApprovalActionAsync(
                            dto.ActivityId, "Activity", dto.ActivityType, false,
                            $"Your {dto.ActivityType} for {leadName} was rejected.", sdrId, entity.CompanyId);
                    }
                }
                catch (Exception notifEx) { Console.WriteLine($"Reject notification failed: {notifEx.Message}"); }
                return Json(new { success = true });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        // API: GET /Dashboard/DebugActivities - Diagnostic endpoint to check activity statuses
        [HttpGet]
        public async Task<IActionResult> DebugActivities()
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                // Get all activities from the last 7 days regardless of status
                var cutoffDate = DateTime.UtcNow.AddDays(-7);
                
                var meetings = await _context.Meetings
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && a.DateUpdated >= cutoffDate)
                    .Select(m => new {
                        Id = m.Id,
                        Type = "Meeting",
                        Subject = m.Subject,
                        IsActive = m.IsActive,
                        ApprovalStatus = m.ApprovalStatus,
                        DateUpdated = m.DateUpdated,
                        UpdatedByUserId = m.UpdatedByUserId,
                        CreatedByUserId = m.CreatedByUserId
                    })
                    .ToListAsync();
                
                var calls = await _context.Calls
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && a.DateUpdated >= cutoffDate)
                    .Select(c => new {
                        Id = c.Id,
                        Type = "Call",
                        Subject = c.Subject,
                        IsActive = c.IsActive,
                        ApprovalStatus = c.ApprovalStatus,
                        DateUpdated = c.DateUpdated,
                        UpdatedByUserId = c.UpdatedByUserId,
                        CreatedByUserId = c.CreatedByUserId
                    })
                    .ToListAsync();
                
                var tasks = await _context.Tasks
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && a.DateUpdated >= cutoffDate)
                    .Select(t => new {
                        Id = t.Id,
                        Type = "Task",
                        Subject = t.Subject,
                        IsActive = t.IsActive,
                        ApprovalStatus = t.ApprovalStatus,
                        DateUpdated = t.DateUpdated,
                        UpdatedByUserId = t.UpdatedByUserId,
                        CreatedByUserId = t.CreatedByUserId
                    })
                    .ToListAsync();
                
                var locations = await _context.Locations
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && a.DateUpdated >= cutoffDate)
                    .Select(l => new {
                        Id = l.Id,
                        Type = "Location",
                        Subject = l.LocationName,
                        IsActive = l.IsActive,
                        ApprovalStatus = l.ApprovalStatus,
                        DateUpdated = l.DateUpdated,
                        UpdatedByUserId = l.UpdatedByUserId,
                        CreatedByUserId = l.CreatedByUserId
                    })
                    .ToListAsync();
                
                var emails = await _context.EmailActivities
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && a.DateUpdated >= cutoffDate)
                    .Select(e => new {
                        Id = e.Id,
                        Type = "Email",
                        Subject = e.Subject,
                        IsActive = e.IsActive,
                        ApprovalStatus = e.ApprovalStatus,
                        DateUpdated = e.DateUpdated,
                        UpdatedByUserId = e.UpdatedByUserId,
                        CreatedByUserId = e.CreatedByUserId
                    })
                    .ToListAsync();

                var allActivities = meetings.Cast<object>()
                    .Concat(calls.Cast<object>())
                    .Concat(tasks.Cast<object>())
                    .Concat(locations.Cast<object>())
                    .Concat(emails.Cast<object>())
                    .ToList();

                var pendingCount = allActivities.Count(a => {
                    var activity = a as dynamic;
                    return !activity.IsActive && activity.ApprovalStatus == "PendingApproval";
                });

                return Json(new { 
                    success = true, 
                    companyId = companyId,
                    totalActivities = allActivities.Count,
                    pendingApprovalCount = pendingCount,
                    activities = allActivities
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message, stackTrace = ex.StackTrace });
            }
        }

        // API: GET /Dashboard/GetApprovedActivities
        [HttpGet]
        public async Task<IActionResult> GetApprovedActivities(int days = 7)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                // Check Admin Access
                var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                if (userRole != "Admin" && userRole != "CMO" && userRole != "CSO")
                    return Json(new { success = false, message = "Unauthorized" });

                var cutoffDate = DateTime.UtcNow.AddDays(-days);

                // Fetch approved activities (completed and approved)
                var meetings = await _context.Meetings
                    .Include(m => m.Tags)
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive 
                        && (a.ApprovalStatus == "Approved" || a.ApprovalStatus == "0")
                        && a.DateUpdated >= cutoffDate)
                    .OrderByDescending(a => a.DateUpdated)
                    .ToListAsync();
                
                var calls = await _context.Calls
                    .Include(c => c.Tags)
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive 
                        && (a.ApprovalStatus == "Approved" || a.ApprovalStatus == "0")
                        && a.DateUpdated >= cutoffDate)
                    .OrderByDescending(a => a.DateUpdated)
                    .ToListAsync();
                
                var tasks = await _context.Tasks
                    .Include(t => t.Tags)
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive 
                        && (a.ApprovalStatus == "Approved" || a.ApprovalStatus == "0")
                        && a.DateUpdated >= cutoffDate)
                    .OrderByDescending(a => a.DateUpdated)
                    .ToListAsync();
                
                var locations = await _context.Locations
                    .Include(l => l.Tags)
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive 
                        && (a.ApprovalStatus == "Approved" || a.ApprovalStatus == "0")
                        && a.DateUpdated >= cutoffDate)
                    .OrderByDescending(a => a.DateUpdated)
                    .ToListAsync();
                
                var emails = await _context.EmailActivities
                    .Where(a => a.CompanyId == companyId && !a.IsDeleted && !a.IsActive 
                        && (a.ApprovalStatus == "Approved" || a.ApprovalStatus == "0")
                        && a.DateUpdated >= cutoffDate)
                    .OrderByDescending(a => a.DateUpdated)
                    .ToListAsync();

                // Get all lead IDs
                var leadIds = meetings.Select(m => m.LeadId)
                    .Concat(calls.Select(c => c.LeadId))
                    .Concat(tasks.Select(t => t.LeadId))
                    .Concat(locations.Select(l => l.LeadId))
                    .Concat(emails.Select(e => e.LeadId))
                    .Distinct().ToList();

                // Fetch leads
                var leads = await _context.Leads
                    .Where(l => leadIds.Contains(l.Id) && !l.IsDeleted)
                    .ToDictionaryAsync(l => l.Id, l => l);

                // Map to response format
                var results = new List<object>();

                foreach (var m in meetings)
                {
                    var lead = leads.GetValueOrDefault(m.LeadId);
                    results.Add(new
                    {
                        activityId = m.Id,
                        activityType = "Meeting",
                        leadId = m.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = m.Subject,
                        approvalStatus = m.ApprovalStatus,
                        dateCompleted = m.DateUpdated,
                        tags = m.Tags?.Select(t => t.Name).ToList() ?? new List<string>()
                    });
                }

                foreach (var c in calls)
                {
                    var lead = leads.GetValueOrDefault(c.LeadId);
                    results.Add(new
                    {
                        activityId = c.Id,
                        activityType = "Call",
                        leadId = c.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = c.Subject,
                        approvalStatus = c.ApprovalStatus,
                        dateCompleted = c.DateUpdated,
                        tags = c.Tags?.Select(t => t.Name).ToList() ?? new List<string>()
                    });
                }

                foreach (var t in tasks)
                {
                    var lead = leads.GetValueOrDefault(t.LeadId);
                    results.Add(new
                    {
                        activityId = t.Id,
                        activityType = "Task",
                        leadId = t.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = t.Subject,
                        approvalStatus = t.ApprovalStatus,
                        dateCompleted = t.DateUpdated,
                        tags = t.Tags?.Select(tag => tag.Name).ToList() ?? new List<string>()
                    });
                }

                foreach (var l in locations)
                {
                    var lead = leads.GetValueOrDefault(l.LeadId);
                    results.Add(new
                    {
                        activityId = l.Id,
                        activityType = "Location",
                        leadId = l.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = l.LocationName,
                        approvalStatus = l.ApprovalStatus,
                        dateCompleted = l.DateUpdated,
                        tags = l.Tags?.Select(t => t.Name).ToList() ?? new List<string>()
                    });
                }

                foreach (var e in emails)
                {
                    var lead = leads.GetValueOrDefault(e.LeadId);
                    results.Add(new
                    {
                        activityId = e.Id,
                        activityType = "Email",
                        leadId = e.LeadId,
                        leadNumber = lead?.LeadNumber ?? "N/A",
                        companyName = lead?.CompanyName ?? "",
                        subject = e.Subject,
                        approvalStatus = e.ApprovalStatus,
                        dateCompleted = e.DateUpdated,
                        tags = new List<string>()
                    });
                }

                return Json(new { success = true, activities = results.OrderByDescending(a => ((dynamic)a).dateCompleted).ToList(), count = results.Count });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetEmployees
        [HttpGet]
        public async Task<IActionResult> GetEmployees()
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var usersQuery = _context.Users.Where(u => u.IsActive && !u.IsDeleted);
                if (companyId.HasValue)
                {
                    usersQuery = usersQuery.Where(u => u.CompanyId == companyId.Value);
                }

                var users = await usersQuery
                    .OrderBy(u => u.FullName)
                    .Select(u => new { id = u.Id, fullName = u.FullName })
                    .ToListAsync();
                
                return Json(new { success = true, users });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving employees", error = ex.Message });
            }
        }

        // =====================================================================
        // API: GET /Dashboard/GetEmployeeStats
        // Loads all stats for one employee in a single coordinated batch.
        // Period: "weekly" | "monthly" | "yearly"
        // Everything is returned in one response to avoid multiple round-trips.
        // =====================================================================
        [HttpGet]
        public async Task<IActionResult> GetEmployeeStats(
            string employeeName,
            string period = "monthly",
            int periodCount = 12)   // how many periods back to show on charts
        {
            try
            {
                if (string.IsNullOrWhiteSpace(employeeName))
                    return Json(new { success = false, message = "Employee name required" });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                // ── 1. Resolve user record once ────────────────────────────────
                var empUser = await _context.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.FullName == employeeName
                        && u.CompanyId == companyId && !u.IsDeleted);

                var empUserIdStr = empUser?.Id.ToString();

                // ── 2. All leads assigned to this employee ─────────────────────
                var leadsRaw = await _context.Leads
                    .AsNoTracking()
                    .Include(l => l.Pipeline)
                    .Include(l => l.LeadProducts)
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && l.LeadAssigned == employeeName)
                    .Select(l => new {
                        l.Id, l.LeadNumber, l.CompanyName, l.DateAdded,
                        l.StartDate, l.EndDate, l.ClosedDate, l.IsClosed,
                        l.ClosedStatus, l.CurrentStage, l.Amount, l.Discount,
                        PipelineStage = l.Pipeline != null ? l.Pipeline.Stage : null,
                        Products = l.LeadProducts.Select(p => new { p.ProductName }).ToList()
                    })
                    .ToListAsync();

                var leadIds = leadsRaw.Select(l => l.Id).ToList();

                // ── 3. Await all activity queries sequentially to prevent EF Core concurrency exceptions ──
                var meetings = await _context.Meetings.AsNoTracking()
                    .Where(m => leadIds.Contains(m.LeadId) && !m.IsDeleted)
                    .Select(m => new { m.Id, m.LeadId, m.MeetingDate, m.IsActive, m.DateAdded,
                                       CreatedBy = m.CreatedByUserId })
                    .ToListAsync();

                var tasks = await _context.Tasks.AsNoTracking()
                    .Where(t => leadIds.Contains(t.LeadId) && !t.IsDeleted)
                    .Select(t => new { t.Id, t.LeadId, t.IsActive, t.DateAdded,
                                       Due = t.EndDate ?? t.StartDate ?? t.DateAdded,
                                       CreatedBy = t.CreatedByUserId })
                    .ToListAsync();

                var locations = await _context.Locations.AsNoTracking()
                    .Where(l => leadIds.Contains(l.LeadId) && !l.IsDeleted)
                    .Select(l => new { l.Id, l.LeadId, l.IsActive, l.DateAdded,
                                       Due = l.EndDate ?? l.StartDate ?? l.DateAdded,
                                       CreatedBy = l.CreatedByUserId })
                    .ToListAsync();

                var calls = await _context.Calls.AsNoTracking()
                    .Where(c => leadIds.Contains(c.LeadId) && !c.IsDeleted)
                    .Select(c => new { c.Id, c.LeadId, c.CallDate, c.IsActive, c.DateAdded,
                                       CreatedBy = c.CreatedByUserId })
                    .ToListAsync();

                var emails = await _context.EmailActivities.AsNoTracking()
                    .Where(e => leadIds.Contains(e.LeadId) && !e.IsDeleted)
                    .Select(e => new { e.Id, e.LeadId, e.DateAdded, e.IsActive,
                                       CreatedBy = e.CreatedByUserId })
                    .ToListAsync();

                // Leads created by this user (DateAdded)
                var leadsCreated = await _context.Leads.AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && l.CreatedByUserId == empUserIdStr)
                    .Select(l => new { l.Id, l.DateAdded })
                    .ToListAsync();

                // ── 4. Compute stage names for all leads ───────────────────────
                var leadsWithStage = leadsRaw.Select(l => {
                    var stage = "";
                    var fullStage = "";
                    var isLastStage = false;
                    if (!string.IsNullOrEmpty(l.PipelineStage))
                    {
                        var stages = l.PipelineStage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                        {
                            stage = stages[l.CurrentStage].Trim();
                            isLastStage = l.CurrentStage == stages.Length - 1;
                            fullStage = isLastStage && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus)
                                ? $"{stage} ({l.ClosedStatus})" : stage;
                        }
                    }
                    var finalPrice = (l.Amount ?? 0m) - (l.Discount ?? 0m);
                    bool isClosedWin = fullStage.Contains("Closed", StringComparison.OrdinalIgnoreCase)
                                    && fullStage.Contains("Win", StringComparison.OrdinalIgnoreCase);

                    return new {
                        l.Id, l.DateAdded, l.StartDate, l.ClosedDate, l.Amount,
                        l.Discount, finalPrice, stage, fullStage, isLastStage, isClosedWin,
                        l.IsClosed, l.ClosedStatus,
                        Products = l.Products
                    };
                }).ToList();

                // ── 5. Summary counts ──────────────────────────────────────────
                var totalLeads      = leadsWithStage.Count;
                var closedWinLeads  = leadsWithStage.Count(l => l.isClosedWin);
                var closedLostLeads = leadsWithStage.Count(l => l.IsClosed == true && !l.isClosedWin);
                var activeLeads     = leadsWithStage.Count(l => l.IsClosed != true);
                var totalRevenue    = leadsWithStage.Where(l => l.isClosedWin).Sum(l => l.finalPrice);
                var pipelineValue   = leadsWithStage.Where(l => l.IsClosed != true).Sum(l => l.finalPrice);

                // Activity totals
                var totalMeetings   = meetings.Count;
                var totalTasks      = tasks.Count;
                var totalLocations  = locations.Count;
                var totalCalls      = calls.Count;
                var totalEmails     = emails.Count;
                var totalActivities = totalMeetings + totalTasks + totalLocations + totalCalls + totalEmails;

                var doneMeetings    = meetings.Count(m => !m.IsActive);
                var doneTasks       = tasks.Count(t => !t.IsActive);
                var doneLocations   = locations.Count(l => !l.IsActive);
                var doneCalls       = calls.Count(c => !c.IsActive);
                var doneEmails      = emails.Count(e => !e.IsActive);
                var doneActivities  = doneMeetings + doneTasks + doneLocations + doneCalls + doneEmails;

                var activityCompletionRate = totalActivities > 0
                    ? Math.Round(doneActivities * 100.0 / totalActivities, 1) : 0;

                // ── 6. Leads by stage ──────────────────────────────────────────
                var leadsByStage = leadsWithStage
                    .GroupBy(l => string.IsNullOrEmpty(l.fullStage) ? "No Stage" : l.fullStage)
                    .Select(g => new {
                        stage = g.Key,
                        count = g.Count(),
                        amount = g.Sum(l => l.finalPrice)
                    })
                    .OrderByDescending(x => x.count)
                    .ToList();

                // ── 7. Products sold ──────────────────────────────────────────
                var productStats = leadsWithStage
                    .SelectMany(l => l.Products.Select(p => new { p.ProductName, l.finalPrice, l.isClosedWin }))
                    .GroupBy(p => p.ProductName ?? "Unknown")
                    .Select(g => new {
                        product  = g.Key,
                        count    = g.Count(),
                        revenue  = g.Where(p => p.isClosedWin).Sum(p => p.finalPrice)
                    })
                    .OrderByDescending(x => x.count)
                    .Take(20)
                    .ToList();

                // ── 8. Time-series chart data ──────────────────────────────────
                var now = ToDhakaTime(DateTime.UtcNow);

                // Generate period labels
                var seriesLeads     = BuildTimeSeries(leadsWithStage.Where(l => l.StartDate.HasValue)
                                        .Select(l => (l.StartDate!.Value.Date, l.finalPrice)).ToList(),
                                        period, periodCount, now.Date);

                var seriesRevenue   = BuildTimeSeries(leadsWithStage.Where(l => l.isClosedWin && l.ClosedDate.HasValue)
                                        .Select(l => (l.ClosedDate!.Value.Date, l.finalPrice)).ToList(),
                                        period, periodCount, now.Date);

                var seriesActivities = BuildActivitySeries(
                    meetings.Select(m => m.MeetingDate).ToList(),
                    tasks.Select(t => t.Due ?? DateTime.UtcNow).ToList(),
                    locations.Select(l => l.Due ?? DateTime.UtcNow).ToList(),
                    calls.Select(c => c.CallDate).ToList(),
                    emails.Where(e => e.DateAdded.HasValue).Select(e => e.DateAdded!.Value).ToList(),
                    period, periodCount, now.Date);

                // ── 9. Conversion funnel ───────────────────────────────────────
                var conversionRate = totalLeads > 0
                    ? Math.Round(closedWinLeads * 100.0 / totalLeads, 1) : 0;
                var avgDealSize = closedWinLeads > 0
                    ? Math.Round(leadsWithStage.Where(l => l.isClosedWin).Average(l => l.finalPrice), 0) : 0;

                // ── 10. Activity breakdown ─────────────────────────────────────
                var activityBreakdown = new[] {
                    new { type = "Meeting",   total = totalMeetings,  done = doneMeetings  },
                    new { type = "Task",      total = totalTasks,     done = doneTasks     },
                    new { type = "Site Visit",total = totalLocations, done = doneLocations },
                    new { type = "Call",      total = totalCalls,     done = doneCalls     },
                    new { type = "Email",     total = totalEmails,    done = doneEmails    },
                };

                return Json(new {
                    success = true,
                    summary = new {
                        totalLeads, activeLeads, closedWinLeads, closedLostLeads,
                        totalRevenue, pipelineValue, conversionRate, avgDealSize,
                        totalActivities, doneActivities, activityCompletionRate
                    },
                    leadsByStage,
                    productStats,
                    activityBreakdown,
                    charts = new {
                        leads     = seriesLeads,
                        revenue   = seriesRevenue,
                        activities = seriesActivities
                    }
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // ── Helper: generic time-series builder ───────────────────────────────
        private object BuildTimeSeries(
            List<(DateTime Date, decimal Amount)> items,
            string period, int count, DateTime today)
        {
            var labels  = new List<string>();
            var counts  = new List<int>();
            var amounts = new List<decimal>();

            for (int i = count - 1; i >= 0; i--)
            {
                DateTime pStart, pEnd;
                string label;

                if (period == "weekly")
                {
                    pStart = today.AddDays(-i * 7 - (int)today.DayOfWeek);
                    pEnd   = pStart.AddDays(7).AddSeconds(-1);
                    label  = $"W{System.Globalization.CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(pStart, System.Globalization.CalendarWeekRule.FirstDay, DayOfWeek.Saturday)} {pStart.Year}";
                }
                else if (period == "yearly")
                {
                    var year = today.Year - i;
                    pStart = new DateTime(year, 1, 1);
                    pEnd   = new DateTime(year, 12, 31);
                    label  = year.ToString();
                }
                else // monthly
                {
                    var d   = today.AddMonths(-i);
                    pStart  = new DateTime(d.Year, d.Month, 1);
                    pEnd    = pStart.AddMonths(1).AddSeconds(-1);
                    label   = pStart.ToString("MMM yyyy");
                }

                var inPeriod = items.Where(x => x.Date >= pStart && x.Date <= pEnd).ToList();
                labels.Add(label);
                counts.Add(inPeriod.Count);
                amounts.Add(inPeriod.Sum(x => x.Amount));
            }

            return new { labels, counts, amounts };
        }

        // ── Helper: multi-type activity series ────────────────────────────────
        private object BuildActivitySeries(
            List<DateTime> mDates, List<DateTime> tDates,
            List<DateTime> lDates, List<DateTime> cDates, List<DateTime> eDates,
            string period, int count, DateTime today)
        {
            var labels    = new List<string>();
            var meetings  = new List<int>();
            var tasks     = new List<int>();
            var locations = new List<int>();
            var calls     = new List<int>();
            var emails    = new List<int>();

            for (int i = count - 1; i >= 0; i--)
            {
                DateTime pStart, pEnd;
                string label;

                if (period == "weekly")
                {
                    pStart = today.AddDays(-i * 7 - (int)today.DayOfWeek);
                    pEnd   = pStart.AddDays(7).AddSeconds(-1);
                    label  = $"W{System.Globalization.CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(pStart, System.Globalization.CalendarWeekRule.FirstDay, DayOfWeek.Saturday)}";
                }
                else if (period == "yearly")
                {
                    var year = today.Year - i;
                    pStart = new DateTime(year, 1, 1);
                    pEnd   = new DateTime(year, 12, 31);
                    label  = year.ToString();
                }
                else
                {
                    var d  = today.AddMonths(-i);
                    pStart = new DateTime(d.Year, d.Month, 1);
                    pEnd   = pStart.AddMonths(1).AddSeconds(-1);
                    label  = pStart.ToString("MMM yy");
                }

                labels.Add(label);
                meetings.Add(mDates.Count(d => d >= pStart && d <= pEnd));
                tasks.Add(tDates.Count(d => d >= pStart && d <= pEnd));
                locations.Add(lDates.Count(d => d >= pStart && d <= pEnd));
                calls.Add(cDates.Count(d => d >= pStart && d <= pEnd));
                emails.Add(eDates.Count(d => d >= pStart && d <= pEnd));
            }

            return new { labels, meetings, tasks, locations, calls, emails };
        }

        // API: GET /Dashboard/GetAdminActivities - For admin to see ALL activities
        [HttpGet]
        public async Task<IActionResult> GetAdminActivities(string type = "all", string dateFilter = "all", Guid? leadId = null, string? employeeId = null)
        {
            try
            {
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var currentUserId))
                    return Json(new { success = false, message = "User not found" });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : (Guid?)null;

                CRM.Core.Models.User employeeFilterUser = null;
                if (!string.IsNullOrEmpty(employeeId) && Guid.TryParse(employeeId, out var parsedEmpId))
                {
                    employeeFilterUser = await _context.Users.FindAsync(parsedEmpId);
                }

                // Get ALL leads (not filtered by user) - Admin sees everything
                var leadQuery = _context.Leads
                    .Include(l => l.LeadProducts)
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId));

                if (leadId.HasValue)
                    leadQuery = leadQuery.Where(l => l.Id == leadId);

                var allLeads = await leadQuery.ToListAsync();
                var allLeadIds = allLeads.Select(l => l.Id).ToList();

                // Fetch all Admin user IDs to identify admin-assigned tasks
                var adminUserIds = await _context.Users
                    .AsNoTracking()
                    .Where(u => u.Role == CRM.Core.Enums.UserRole.Admin && (companyId == null || u.CompanyId == companyId))
                    .Select(u => u.Id.ToString())
                    .ToListAsync();

                // Get participant activities for current admin user
                var participantActivityIds = await _context.ActivityParticipants
                    .AsNoTracking()
                    .Where(p => p.UserId == currentUserId && !p.IsDeleted && (companyId == null || p.CompanyId == companyId))
                    .Select(p => new { p.ActivityId, p.ActivityType })
                    .ToListAsync();

                // Date filter
                var dhakaToday = ToDhakaTime(DateTime.UtcNow).Date;
                var startDate = DateTime.MinValue;
                var endDate = DateTime.MaxValue;

                if (!string.IsNullOrEmpty(dateFilter))
                {
                    dateFilter = dateFilter.ToLower();
                    if (dateFilter == "tomorrow") { startDate = dhakaToday.AddDays(1); endDate = dhakaToday.AddDays(2).AddSeconds(-1); }
                    else if (dateFilter == "weekly") { startDate = dhakaToday.AddDays(-(int)dhakaToday.DayOfWeek); endDate = startDate.AddDays(7).AddSeconds(-1); }
                    else if (dateFilter == "monthly") { startDate = new DateTime(dhakaToday.Year, dhakaToday.Month, 1); endDate = startDate.AddMonths(1).AddSeconds(-1); }
                    else if (dateFilter == "today") { startDate = dhakaToday; endDate = dhakaToday.AddDays(1).AddSeconds(-1); }
                    else if (DateTime.TryParse(dateFilter, out var specificDate)) { startDate = specificDate.Date; endDate = specificDate.Date.AddDays(1).AddSeconds(-1); }
                }

                type = type?.ToLower() ?? "all";
                var hasDateFilter = startDate != DateTime.MinValue || endDate != DateTime.MaxValue;
                var empIdStr = employeeFilterUser?.Id.ToString();

                // Fetch activities with Leads joined to avoid fetching ALL leads
                var meetingsQuery = _context.Meetings.AsNoTracking()
                    .Include(m => m.Tags)
                    .Join(_context.Leads.AsNoTracking().Include(l => l.Pipeline), m => m.LeadId, l => l.Id, (m, l) => new { m, l })
                    .Where(x => !x.m.IsDeleted && !x.l.IsDeleted && x.l.CompanyId == companyId);
                
                if (hasDateFilter) meetingsQuery = meetingsQuery.Where(x => x.m.MeetingDate >= startDate && x.m.MeetingDate <= endDate);
                if (empIdStr != null) meetingsQuery = meetingsQuery.Where(x => x.m.CreatedByUserId == empIdStr || x.m.UpdatedByUserId == empIdStr);
                if (type != "all" && type != "meeting") meetingsQuery = meetingsQuery.Where(x => false);
                if (leadId.HasValue) meetingsQuery = meetingsQuery.Where(x => x.l.Id == leadId);

                var callsQuery = _context.Calls.AsNoTracking()
                    .Include(c => c.Tags)
                    .Join(_context.Leads.AsNoTracking().Include(l => l.Pipeline), c => c.LeadId, l => l.Id, (c, l) => new { c, l })
                    .Where(x => !x.c.IsDeleted && !x.l.IsDeleted && x.l.CompanyId == companyId);
                
                if (hasDateFilter) callsQuery = callsQuery.Where(x => x.c.CallDate >= startDate && x.c.CallDate <= endDate);
                if (empIdStr != null) callsQuery = callsQuery.Where(x => x.c.CreatedByUserId == empIdStr || x.c.UpdatedByUserId == empIdStr);
                if (type != "all" && type != "call") callsQuery = callsQuery.Where(x => false);
                if (leadId.HasValue) callsQuery = callsQuery.Where(x => x.l.Id == leadId);

                var tasksQuery = _context.Tasks.AsNoTracking()
                    .Include(t => t.Tags)
                    .Join(_context.Leads.AsNoTracking().Include(l => l.Pipeline), t => t.LeadId, l => l.Id, (t, l) => new { t, l })
                    .Where(x => !x.t.IsDeleted && !x.l.IsDeleted && x.l.CompanyId == companyId);
                
                if (hasDateFilter) tasksQuery = tasksQuery.Where(x => (x.t.EndDate ?? x.t.StartDate ?? x.t.DateAdded) >= startDate && (x.t.EndDate ?? x.t.StartDate ?? x.t.DateAdded) <= endDate);
                if (empIdStr != null) tasksQuery = tasksQuery.Where(x => x.t.CreatedByUserId == empIdStr || x.t.UpdatedByUserId == empIdStr);
                if (type != "all" && type != "task" && type != "new task") tasksQuery = tasksQuery.Where(x => false);
                if (leadId.HasValue) tasksQuery = tasksQuery.Where(x => x.l.Id == leadId);

                var locationsQuery = _context.Locations.AsNoTracking()
                    .Include(loc => loc.Tags)
                    .Join(_context.Leads.AsNoTracking().Include(l => l.Pipeline), loc => loc.LeadId, l => l.Id, (loc, l) => new { loc, l })
                    .Where(x => !x.loc.IsDeleted && !x.l.IsDeleted && x.l.CompanyId == companyId);
                
                if (hasDateFilter) locationsQuery = locationsQuery.Where(x => (x.loc.EndDate ?? x.loc.StartDate ?? x.loc.DateAdded) >= startDate && (x.loc.EndDate ?? x.loc.StartDate ?? x.loc.DateAdded) <= endDate);
                if (empIdStr != null) locationsQuery = locationsQuery.Where(x => x.loc.CreatedByUserId == empIdStr || x.loc.UpdatedByUserId == empIdStr);
                if (type != "all" && type != "location") locationsQuery = locationsQuery.Where(x => false);
                if (leadId.HasValue) locationsQuery = locationsQuery.Where(x => x.l.Id == leadId);

                var emailsQuery = _context.EmailActivities.AsNoTracking()
                    .Join(_context.Leads.AsNoTracking().Include(l => l.Pipeline), e => e.LeadId, l => l.Id, (e, l) => new { e, l })
                    .Where(x => !x.e.IsDeleted && !x.l.IsDeleted && x.l.CompanyId == companyId);
                
                if (hasDateFilter) emailsQuery = emailsQuery.Where(x => x.e.DateAdded >= startDate && x.e.DateAdded <= endDate);
                if (empIdStr != null) emailsQuery = emailsQuery.Where(x => x.e.CreatedByUserId == empIdStr || x.e.UpdatedByUserId == empIdStr);
                if (type != "all" && type != "email") emailsQuery = emailsQuery.Where(x => false);
                if (leadId.HasValue) emailsQuery = emailsQuery.Where(x => x.l.Id == leadId);

                // Execute all queries
                var meetingsFull = await meetingsQuery.ToListAsync();
                var callsFull = await callsQuery.ToListAsync();
                var tasksFull = await tasksQuery.ToListAsync();
                var locationsFull = await locationsQuery.ToListAsync();
                var emailsFull = await emailsQuery.ToListAsync();

                // Simplify for processing
                var meetings = meetingsFull.Select(x => x.m).ToList();
                var calls = callsFull.Select(x => x.c).ToList();
                var tasks = tasksFull.Select(x => x.t).ToList();
                var locations = locationsFull.Select(x => x.loc).ToList();
                var emails = emailsFull.Select(x => x.e).ToList();

                // Fast Lookups
                var leadLookup = meetingsFull.Select(x => x.l)
                    .Concat(callsFull.Select(x => x.l))
                    .Concat(tasksFull.Select(x => x.l))
                    .Concat(locationsFull.Select(x => x.l))
                    .Concat(emailsFull.Select(x => x.l))
                    .DistinctBy(l => l.Id)
                    .ToDictionary(l => l.Id);

                var participantSet = new HashSet<(Guid, string)>(participantActivityIds.Select(p => (p.ActivityId, p.ActivityType)));

                var allActivityIds = meetings.Select(m => m.Id)
                    .Concat(calls.Select(c => c.Id))
                    .Concat(tasks.Select(t => t.Id))
                    .Concat(locations.Select(l => l.Id))
                    .Concat(emails.Select(e => e.Id))
                    .ToList();

                var commentCounts = await _context.ActivityComments.AsNoTracking()
                    .Where(c => allActivityIds.Contains(c.ActivityId) && !c.IsDeleted)
                    .GroupBy(c => new { c.ActivityId, c.ActivityType })
                    .Select(g => new { g.Key.ActivityId, g.Key.ActivityType, Count = g.Count() })
                    .ToDictionaryAsync(x => (x.ActivityId, x.ActivityType), x => x.Count);

                // Fetch latest requirement-fulfillment comment for each activity
                var lastActionsRaw = await _context.ActivityComments.AsNoTracking()
                    .Where(c => allActivityIds.Contains(c.ActivityId) && !c.IsDeleted && !string.IsNullOrEmpty(c.NextAction))
                    .OrderByDescending(c => c.DateAdded)
                    .ToListAsync();

                var lastActionsLookup = lastActionsRaw
                    .GroupBy(c => new { c.ActivityId, c.ActivityType })
                    .ToDictionary(g => (g.Key.ActivityId, g.Key.ActivityType), g => g.First());

                var participantsLookup = await _context.ActivityParticipants.AsNoTracking()
                    .Where(p => allActivityIds.Contains(p.ActivityId) && !p.IsDeleted)
                    .GroupBy(p => new { p.ActivityId, p.ActivityType })
                    .Select(g => new { g.Key.ActivityId, g.Key.ActivityType, Participants = g.Select(p => p.UserFullName).ToList() })
                    .ToDictionaryAsync(x => (x.ActivityId, x.ActivityType), x => x.Participants);


                var allUserIds = meetings.Where(m => !string.IsNullOrEmpty(m.UpdatedByUserId)).Select(m => m.UpdatedByUserId)
                    .Concat(calls.Where(c => !string.IsNullOrEmpty(c.UpdatedByUserId)).Select(c => c.UpdatedByUserId))
                    .Concat(tasks.Where(t => !string.IsNullOrEmpty(t.UpdatedByUserId)).Select(t => t.UpdatedByUserId))
                    .Concat(locations.Where(l => !string.IsNullOrEmpty(l.UpdatedByUserId)).Select(l => l.UpdatedByUserId))
                    .Concat(emails.Where(e => !string.IsNullOrEmpty(e.UpdatedByUserId)).Select(e => e.UpdatedByUserId))
                    .Where(id => Guid.TryParse(id, out _))
                    .Select(Guid.Parse)
                    .Distinct()
                    .ToList();

                var userNames = await _context.Users
                    .Where(u => allUserIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id.ToString(), u => u.FullName);

                var activities = new List<object>();

                // Process meetings
                foreach (var m in meetings)
                {
                    var lead = leadLookup.GetValueOrDefault(m.LeadId);
                    bool isParticipantActivity = participantSet.Contains((m.Id, "Meeting"));
                    string? updaterName = !string.IsNullOrEmpty(m.UpdatedByUserId) && userNames.ContainsKey(m.UpdatedByUserId) ? userNames[m.UpdatedByUserId] : null;
                    var commentCount = commentCounts.TryGetValue((m.Id, "Meeting"), out var cc) ? cc : 0;
                    var meetingParticipants = participantsLookup.TryGetValue((m.Id, "Meeting"), out var mp) ? mp : new List<string>();
                    var act = (dynamic)MapToActivity(m, m.MeetingDate, "Meeting", "green", m.Subject, m.Comments, "bx-phone-call", lead, m.Tags, dhakaToday);
                    
                    if (employeeFilterUser != null)
                    {
                        var empName = employeeFilterUser.FullName ?? employeeFilterUser.ContactEmail;
                        if ((lead?.LeadAssigned != empName) && !meetingParticipants.Contains(empName))
                            continue;
                    }

                    activities.Add(new {
                        activityId = m.Id, activityType = "Meeting",
                        type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName,
                        subject = act.subject, description = act.description, startDate = act.startDate, status = act.status,
                        color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice,
                        stageName = act.stageName, isActive = act.isActive, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate,
                        activityEndDate = m.MeetingDate,
                        nextActions = m.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                        reminderTime = m.ReminderTime.HasValue ? m.ReminderTime.Value.ToString("o") : null,
                        isReminderSet = m.IsReminderSet,
                        commentCount = commentCount, updatedByName = updaterName,
                        dateUpdated = m.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(m.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null,
                        participants = meetingParticipants,
                        isParticipant = isParticipantActivity,
                        isAdminActivity = !string.IsNullOrEmpty(m.CreatedByUserId) && adminUserIds.Contains(m.CreatedByUserId),
                        contactPersonId = m.ContactPersonId,
                        contactPersonName = m.ContactPersonName,
                        lastAction = lastActionsLookup.TryGetValue((m.Id, "Meeting"), out var lam) ? lam.NextAction : null,
                        lastActionDate = lastActionsLookup.TryGetValue((m.Id, "Meeting"), out var ldm) ? ldm.NextActionDate?.ToString("d-M-Y") : null
                    });
                }

                // Process calls
                foreach (var c in calls)
                {
                    var lead = leadLookup.GetValueOrDefault(c.LeadId);
                    bool isParticipantActivity = participantSet.Contains((c.Id, "Call"));
                    string? updaterName = !string.IsNullOrEmpty(c.UpdatedByUserId) && userNames.ContainsKey(c.UpdatedByUserId) ? userNames[c.UpdatedByUserId] : null;
                    var commentCount = commentCounts.TryGetValue((c.Id, "Call"), out var cc) ? cc : 0;
                    var callParticipants = participantsLookup.TryGetValue((c.Id, "Call"), out var cp) ? cp : new List<string>();
                    var act = (dynamic)MapToActivity(c, c.CallDate, "Call", "amber", c.Subject, c.Comments, "bx-phone", lead, c.Tags, dhakaToday);
                    
                    if (employeeFilterUser != null)
                    {
                        var empName = employeeFilterUser.FullName ?? employeeFilterUser.ContactEmail;
                        if ((lead?.LeadAssigned != empName) && !callParticipants.Contains(empName))
                            continue;
                    }

                    activities.Add(new {
                        activityId = c.Id, activityType = "Call",
                        type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName,
                        subject = act.subject, description = act.description, startDate = act.startDate, status = act.status,
                        color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice,
                        stageName = act.stageName, isActive = act.isActive, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate,
                        activityEndDate = c.CallDate,
                        nextActions = c.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                        reminderTime = c.ReminderTime.HasValue ? c.ReminderTime.Value.ToString("o") : null,
                        isReminderSet = c.IsReminderSet,
                        commentCount = commentCount, updatedByName = updaterName,
                        dateUpdated = c.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(c.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null,
                        participants = callParticipants,
                        isParticipant = isParticipantActivity,
                        isAdminActivity = !string.IsNullOrEmpty(c.CreatedByUserId) && adminUserIds.Contains(c.CreatedByUserId),
                        contactPersonId = c.ContactPersonId,
                        contactPersonName = c.ContactPersonName,
                        lastAction = lastActionsLookup.TryGetValue((c.Id, "Call"), out var lac) ? lac.NextAction : null,
                        lastActionDate = lastActionsLookup.TryGetValue((c.Id, "Call"), out var ldc) ? ldc.NextActionDate?.ToString("d-M-Y") : null
                    });
                }

                // Process tasks
                foreach (var t in tasks)
                {
                    var bucketDateDhaka = t.EndDate ?? t.StartDate ?? t.DateAdded ?? DateTime.UtcNow;
                    var lead = leadLookup.GetValueOrDefault(t.LeadId);
                    bool isParticipantActivity = participantSet.Contains((t.Id, "Task"));
                    string? updaterName = !string.IsNullOrEmpty(t.UpdatedByUserId) && userNames.ContainsKey(t.UpdatedByUserId) ? userNames[t.UpdatedByUserId] : null;
                    var commentCount = commentCounts.TryGetValue((t.Id, "Task"), out var cc) ? cc : 0;
                    var taskParticipants = participantsLookup.TryGetValue((t.Id, "Task"), out var tp) ? tp : new List<string>();
                    var act = (dynamic)MapToActivity(t, t.StartDate ?? t.DateAdded, "Task", "purple", t.Subject, t.Description, "bx-check-square", lead, t.Tags, dhakaToday);
                    
                    if (employeeFilterUser != null)
                    {
                        var empName = employeeFilterUser.FullName ?? employeeFilterUser.ContactEmail;
                        if ((lead?.LeadAssigned != empName) && !taskParticipants.Contains(empName))
                            continue;
                    }

                    activities.Add(new {
                        activityId = t.Id, activityType = "Task",
                        type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName,
                        subject = act.subject, description = act.description, startDate = act.startDate, status = act.status,
                        color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice,
                        stageName = act.stageName, isActive = act.isActive, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate,
                        activityEndDate = bucketDateDhaka,
                        nextActions = t.Tags?.Select(tag => tag.Name).ToList() ?? new List<string>(),
                        reminderTime = t.ReminderTime.HasValue ? t.ReminderTime.Value.ToString("o") : null,
                        isReminderSet = t.IsReminderSet,
                        commentCount = commentCount, updatedByName = updaterName,
                        dateUpdated = t.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(t.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null,
                        participants = taskParticipants,
                        isParticipant = isParticipantActivity,
                        isAdminActivity = !string.IsNullOrEmpty(t.CreatedByUserId) && adminUserIds.Contains(t.CreatedByUserId),
                        contactPersonId = t.ContactPersonId,
                        contactPersonName = t.ContactPersonName,
                        lastAction = lastActionsLookup.TryGetValue((t.Id, "Task"), out var lat) ? lat.NextAction : null,
                        lastActionDate = lastActionsLookup.TryGetValue((t.Id, "Task"), out var ldt) ? ldt.NextActionDate?.ToString("d-M-Y") : null
                    });
                }

                // Process locations
                foreach (var l in locations)
                {
                    var bucketDateDhaka = l.EndDate ?? l.StartDate ?? l.DateAdded ?? DateTime.UtcNow;
                    var lead = leadLookup.GetValueOrDefault(l.LeadId);
                    bool isParticipantActivity = participantSet.Contains((l.Id, "Location"));
                    string? updaterName = !string.IsNullOrEmpty(l.UpdatedByUserId) && userNames.ContainsKey(l.UpdatedByUserId) ? userNames[l.UpdatedByUserId] : null;
                    var commentCount = commentCounts.TryGetValue((l.Id, "Location"), out var cc) ? cc : 0;
                    var locParticipants = participantsLookup.TryGetValue((l.Id, "Location"), out var lp) ? lp : new List<string>();
                    var act = (dynamic)MapToActivity(l, l.StartDate, "Site Visit", "orange", l.LocationName, l.Description, "bx-map", lead, l.Tags, dhakaToday);
                    
                    if (employeeFilterUser != null)
                    {
                        var empName = employeeFilterUser.FullName ?? employeeFilterUser.ContactEmail;
                        if ((lead?.LeadAssigned != empName) && !locParticipants.Contains(empName))
                            continue;
                    }

                    activities.Add(new {
                        activityId = l.Id, activityType = "Location",
                        type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName,
                        subject = act.subject, description = act.description, startDate = act.startDate, status = act.status,
                        color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice,
                        stageName = act.stageName, isActive = act.isActive, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate,
                        activityEndDate = bucketDateDhaka,
                        nextActions = l.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                        reminderTime = l.ReminderTime.HasValue ? l.ReminderTime.Value.ToString("o") : null,
                        isReminderSet = l.IsReminderSet,
                        commentCount = commentCount, updatedByName = updaterName,
                        dateUpdated = l.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(l.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null,
                        participants = locParticipants,
                        isParticipant = isParticipantActivity,
                        isAdminActivity = !string.IsNullOrEmpty(l.CreatedByUserId) && adminUserIds.Contains(l.CreatedByUserId),
                        contactPersonId = l.ContactPersonId,
                        contactPersonName = l.ContactPersonName,
                        lastAction = lastActionsLookup.TryGetValue((l.Id, "Location"), out var lal) ? lal.NextAction : null,
                        lastActionDate = lastActionsLookup.TryGetValue((l.Id, "Location"), out var ldl) ? ldl.NextActionDate?.ToString("d-M-Y") : null
                    });
                }

                // Process emails
                foreach (var e in emails)
                {
                    var lead = leadLookup.GetValueOrDefault(e.LeadId);
                    bool isParticipantActivity = participantSet.Contains((e.Id, "Email"));
                    string? updaterName = !string.IsNullOrEmpty(e.UpdatedByUserId) && userNames.ContainsKey(e.UpdatedByUserId) ? userNames[e.UpdatedByUserId] : null;
                    var commentCount = commentCounts.TryGetValue((e.Id, "Email"), out var cc) ? cc : 0;
                    var emailParticipants = participantsLookup.TryGetValue((e.Id, "Email"), out var ep) ? ep : new List<string>();
                    var act = (dynamic)MapToActivity(e, e.DateAdded, "Email", "red", e.Subject, e.BodyHtml, "bx-envelope", lead, null, dhakaToday);
                    
                    if (employeeFilterUser != null)
                    {
                        var empName = employeeFilterUser.FullName ?? employeeFilterUser.ContactEmail;
                        if ((lead?.LeadAssigned != empName) && !emailParticipants.Contains(empName))
                            continue;
                    }

                    activities.Add(new {
                        activityId = e.Id, activityType = "Email",
                        type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName,
                        subject = act.subject, description = act.description, startDate = act.startDate, status = act.status,
                        color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice,
                        stageName = act.stageName, isActive = act.isActive, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate,
                        activityEndDate = act.activityEndDate,
                        nextActions = new List<string>(), reminderTime = (DateTime?)null, isReminderSet = false,
                        commentCount = commentCount, updatedByName = updaterName,
                        dateUpdated = e.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(e.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null,
                        participants = emailParticipants,
                        isParticipant = isParticipantActivity,
                        isAdminActivity = !string.IsNullOrEmpty(e.CreatedByUserId) && adminUserIds.Contains(e.CreatedByUserId),
                        lastAction = lastActionsLookup.TryGetValue((e.Id, "Email"), out var lae) ? lae.NextAction : null,
                        lastActionDate = lastActionsLookup.TryGetValue((e.Id, "Email"), out var lde) ? lde.NextActionDate?.ToString("d-M-Y") : null
                    });
                }

                // Bucketing
                var allActs = activities.Select(a => (dynamic)a).ToList();
                var allActsWithDue = allActs.Select(a => {
                    var due = (DateTime)a.activityEndDate;
                    return new { act = a, due };
                }).ToList();

                var overdueList = allActsWithDue
                    .Where(x => (bool)x.act.isActive && x.due.Date < dhakaToday && !(bool)x.act.isClosed)
                    .OrderByDescending(x => (int)x.act.leadStage).ThenByDescending(x => (decimal)x.act.finalPrice).ThenBy(x => x.due)
                    .Select(x => x.act).ToList();

                var todayList = allActsWithDue
                    .Where(x => (bool)x.act.isActive && x.due.Date == dhakaToday && !(bool)x.act.isClosed)
                    .OrderByDescending(x => (int)x.act.leadStage).ThenByDescending(x => (decimal)x.act.finalPrice).ThenBy(x => x.due)
                    .Select(x => x.act).ToList();

                var tomorrowList = allActsWithDue
                    .Where(x => (bool)x.act.isActive && x.due.Date == dhakaToday.AddDays(1) && !(bool)x.act.isClosed)
                    .OrderByDescending(x => (int)x.act.leadStage).ThenByDescending(x => (decimal)x.act.finalPrice).ThenBy(x => x.due)
                    .Select(x => x.act).ToList();

                var upcomingList = allActsWithDue
                    .Where(x => (bool)x.act.isActive && x.due.Date > dhakaToday.AddDays(1) && x.due.Date <= dhakaToday.AddDays(7) && !(bool)x.act.isClosed)
                    .OrderBy(x => x.due)
                    .Select(x => x.act).ToList();

                var olderList = allActsWithDue
                    .Where(x => ((bool)x.act.isActive && x.due.Date > dhakaToday.AddDays(7)) || (!(bool)x.act.isActive && (string)x.act.status == "Done"))
                    .OrderByDescending(x => !(bool)x.act.isActive)
                    .ThenBy(x => x.due)
                    .Select(x => x.act).ToList();

                var bucketedData = new List<object>
                {
                    new { groupName = "Overdue", count = overdueList.Count, items = overdueList },
                    new { groupName = "Today", count = todayList.Count, items = todayList },
                    new { groupName = "Tomorrow", count = tomorrowList.Count, items = tomorrowList },
                    new { groupName = "Upcoming", count = upcomingList.Count, items = upcomingList },
                    new { groupName = "Older", count = olderList.Count, items = olderList }
                };

                var summary = new {
                    overdueCount = overdueList.Count,
                    todayCount = todayList.Count
                };

                return Json(new { success = true, summary = summary, groups = bucketedData });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error", error = ex.Message });
            }
        }

        // Dhaka timezone offset: UTC+6
        private static readonly TimeZoneInfo DhakaTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka") is TimeZoneInfo tz ? tz : TimeZoneInfo.CreateCustomTimeZone("Asia/Dhaka", TimeSpan.FromHours(6), "Asia/Dhaka", "Asia/Dhaka");

        private static DateTime ToDhakaTime(DateTime utcTime)
        {
            var utc = DateTime.SpecifyKind(utcTime, DateTimeKind.Utc);
            return TimeZoneInfo.ConvertTimeFromUtc(utc, DhakaTimeZone);
        }

        // Helper to calculate status and map object
        private object MapToActivity(dynamic item, DateTime? date, string type, string color, string subject, string description, string icon, CRM.Core.Models.Lead? lead, IEnumerable<CRM.Core.Models.Tag>? tags, DateTime today)
        {
            // Dates stored as Dhaka local time — compare against Dhaka today
            var dhakaToday = ToDhakaTime(DateTime.UtcNow).Date;
            var activityDate = date ?? DateTime.UtcNow.AddHours(6); // fallback to Dhaka now
            
            string? approvalStatus = null;
            try { approvalStatus = item.ApprovalStatus; } catch { }

            var status = "Open";
            if (item.IsActive == false)
            {
                status = (approvalStatus ?? "0") == "PendingApproval" ? "PendingApproval" : "Done";
            }
            else
            {
                if ((approvalStatus ?? "0") == "Rejected") status = "Rejected";
                else if (activityDate.Date < dhakaToday) status = "Overdue";
            }

            var amount = lead?.Amount ?? 0m;
            var discount = lead?.Discount ?? 0m;
            var finalPrice = amount - discount;
            string stageName = lead != null ? GetStageName(lead.Pipeline, lead.CurrentStage) : "";

            // Resolve activityId and activityType from the dynamic item
            Guid activityId = Guid.Empty;
            try { activityId = (Guid)item.Id; } catch { }
            string activityType = type == "Site Visit" ? "Location" : type;

            // Extract contact person information from the activity item
            Guid? contactPersonId = null;
            string? contactPersonName = null;
            try 
            { 
                contactPersonId = item.ContactPersonId;
                contactPersonName = item.ContactPersonName;
            } 
            catch { }

            return new {
                activityId = activityId,
                activityType = activityType,
                type = type,
                leadId = item.LeadId,
                leadNumber = lead?.LeadNumber ?? "N/A",
                companyName = lead?.CompanyName ?? "N/A",
                subject = subject ?? "Task",
                description = description ?? "",
                isActive = item.IsActive,
                approvalStatus = approvalStatus,
                startDate = activityDate,
                activityEndDate = activityDate,
                status = status,
                color = color,
                icon = icon,
                tags = tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                leadStage = lead?.CurrentStage ?? 0,
                finalPrice = finalPrice,
                stageName = stageName,
                isClosed = lead?.IsClosed == true,
                assignee = lead?.LeadAssigned ?? lead?.OwnerName ?? "Unassigned",
                endDate = lead?.EndDate,
                commentCount = 0,
                updatedByName = (string?)null,
                dateUpdated = (string?)null,
                nextActions = tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                contactPersonId = contactPersonId,
                contactPersonName = contactPersonName
            };
        }



        // API: GET /Dashboard/GetSDRCampaigns
        [HttpGet]
        public async Task<IActionResult> GetSDRCampaigns()
        {
            try
            {
                var userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var userName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
                Console.WriteLine($"[GetSDRCampaigns] User: {userName}, UserIdStr from claim: {userIdStr}");

                if (string.IsNullOrEmpty(userIdStr) || !Guid.TryParse(userIdStr, out var userId))
                {
                    Console.WriteLine("[GetSDRCampaigns] Could not parse userId from claims.");
                    return Json(new { success = false, message = "User not found" });
                }

                Console.WriteLine($"[GetSDRCampaigns] Parsed userId: {userId}");

                // Scope to current company
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : (Guid?)null;

                // Check campaigns assigned directly via AssignedToUserId
                var directCount = await _context.Campaigns
                    .CountAsync(c => !c.IsDeleted && c.AssignedToUserId == userId && (companyId == null || c.CompanyId == companyId));
                Console.WriteLine($"[GetSDRCampaigns] Directly assigned campaigns (AssignedToUserId): {directCount}");

                // Get IDs of campaigns shared with this user via CampaignAssignment table
                var sharedCampaignIds = await _context.CampaignAssignments
                    .Where(ca => ca.AssignedToUserId == userId && !ca.IsDeleted)
                    .Select(ca => ca.CampaignId)
                    .Distinct()
                    .ToListAsync();
                Console.WriteLine($"[GetSDRCampaigns] Shared campaign IDs (CampaignAssignment): {sharedCampaignIds.Count}");

                // Fetch campaigns scoped to company, that are either directly assigned, shared, or have leads/prescan leads assigned to this user
                var campaigns = await _context.Campaigns
                    .Include(c => c.Product)
                    .Include(c => c.PreScanLeads)
                    .Include(c => c.Leads)
                    .Where(c => !c.IsDeleted &&
                        (companyId == null || c.CompanyId == companyId) &&
                        (
                            c.AssignedToUserId == userId ||
                            sharedCampaignIds.Contains(c.Id) ||
                            (c.Leads != null && c.Leads.Any(l => !l.IsDeleted && l.LeadAssigned == userName)) ||
                            (c.PreScanLeads != null && c.PreScanLeads.Any(p => !p.IsDeleted && p.LeadAssigned == userName))
                        ))
                    .OrderByDescending(c => c.DateAdded)
                    .ToListAsync();

                Console.WriteLine($"[GetSDRCampaigns] Total campaigns returned: {campaigns.Count}");

                var campaignData = campaigns.Select(c => {
                    // Get only the leads assigned to this SDR, unless they manage the campaign
                    bool isManager = c.AssignedToUserId == userId || sharedCampaignIds.Contains(c.Id);
                    
                    var userPreScan = c.PreScanLeads?.Where(p => !p.IsDeleted && (isManager || p.LeadAssigned == userName)).ToList() ?? new List<CRM.Core.Models.PreScanLead>();
                    var userLeads = c.Leads?.Where(l => !l.IsDeleted && (isManager || l.LeadAssigned == userName)).ToList() ?? new List<CRM.Core.Models.Lead>();

                    var totalPreScan = userPreScan.Count;
                    var convertedLeads = userLeads.Count;
                    var conversionRate = totalPreScan > 0 ? (convertedLeads * 100.0 / totalPreScan) : 0;
                    
                    decimal totalCost = 0;
                    decimal.TryParse(c.TotalCost, out totalCost);
                    
                    var costPerQualified = convertedLeads > 0 ? totalCost / convertedLeads : 0;

                    return new
                    {
                        id = c.Id,
                        campaignName = c.CampaignName ?? "N/A",
                        platformName = c.PlatformName ?? "N/A",
                        productName = c.Product?.ProductName ?? "N/A",
                        totalLeads = totalPreScan,
                        qualifiedLeads = convertedLeads,
                        conversionRate = Math.Round(conversionRate, 1),
                        totalCost = totalCost,
                        costPerQualified = Math.Round(costPerQualified, 2),
                        startDate = c.StartDate,
                        endDate = c.EndDate
                    };
                }).ToList();

                return Json(new { success = true, data = campaignData });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[GetSDRCampaigns] Exception: {ex.Message}");
                return Json(new { success = false, message = "Error retrieving campaigns", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetSDRLeadFunnel
        [HttpGet]
        public async Task<IActionResult> GetSDRLeadFunnel()
        {
            try
            {
                var userName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
                if (string.IsNullOrEmpty(userName))
                {
                    return Json(new { success = false, message = "User not found" });
                }

                var companyIdClaim = User.FindFirst("CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var leads = await _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.LeadAssigned == userName && (companyId == null || l.CompanyId == companyId))
                    .ToListAsync();

                var result = new List<object>();

                var grouped = leads.GroupBy(l => l.CurrentStage).OrderBy(g => g.Key);

                foreach (var g in grouped)
                {
                    var sample = g.FirstOrDefault();
                    var baseStageName = GetStageName(sample?.Pipeline, g.Key);
                    var stages = sample?.Pipeline?.Stage?.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    var isLastStage = stages != null && g.Key == stages.Length - 1;

                    if (isLastStage)
                    {
                        // Split closed stage into Win / Lose separately
                        var closedGroups = g.GroupBy(l => l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus)
                            ? l.ClosedStatus
                            : "Open");

                        foreach (var cg in closedGroups.OrderBy(x => x.Key))
                        {
                            var label = cg.Key == "Open" ? baseStageName : $"{baseStageName} ({cg.Key})";
                            var total = cg.Sum(l => (l.Amount ?? 0m) - (l.Discount ?? 0m));
                            result.Add(new { stage = g.Key, stageName = label, count = cg.Count(), totalAmount = total });
                        }
                    }
                    else
                    {
                        var total = g.Sum(l => (l.Amount ?? 0m) - (l.Discount ?? 0m));
                        result.Add(new { stage = g.Key, stageName = baseStageName, count = g.Count(), totalAmount = total });
                    }
                }

                return Json(new { success = true, data = result });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving funnel data", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetSDRActivitySummary
        [HttpGet]
        public async Task<IActionResult> GetSDRActivitySummary(string activityType = "all", string participantFilter = "false", string adminFilter = "false")
        {
            try
            {
                var userName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
                if (string.IsNullOrEmpty(userName))
                {
                    return Json(new { success = false, message = "User not found" });
                }

                // Get CompanyId from claims
                var companyIdClaim = User.FindFirst("CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                // Parse filter parameters
                bool isParticipantFilter = participantFilter.ToLower() == "true";
                bool isAdminFilter = adminFilter.ToLower() == "true";

                // 1. Get assigned leads
                var assignedLeads = await _context.Leads.AsNoTracking()
                    .Where(l => !l.IsDeleted && l.LeadAssigned == userName && (companyId == null || l.CompanyId == companyId))
                    .ToListAsync();

                // 2. Get leads where user is a participant in any active activity
                var participantMeetingLeadIds = await _context.ActivityParticipants.AsNoTracking()
                    .Where(p => p.ActivityType == "Meeting" && p.User.ContactEmail == userName && !p.IsDeleted)
                    .Join(_context.Meetings, p => p.ActivityId, m => m.Id, (p, m) => m.LeadId)
                    .ToListAsync();

                var participantTaskLeadIds = await _context.ActivityParticipants.AsNoTracking()
                    .Where(p => p.ActivityType == "Task" && p.User.ContactEmail == userName && !p.IsDeleted)
                    .Join(_context.Tasks, p => p.ActivityId, t => t.Id, (p, t) => t.LeadId)
                    .ToListAsync();

                var participantLeadIdsSet = participantMeetingLeadIds.Concat(participantTaskLeadIds).Distinct().ToList();
                
                var participantLeads = await _context.Leads.AsNoTracking()
                    .Where(l => !l.IsDeleted && participantLeadIdsSet.Contains(l.Id) && (companyId == null || l.CompanyId == companyId))
                    .ToListAsync();

                // Merge both lead lists
                var allLeads = assignedLeads.Concat(participantLeads).DistinctBy(l => l.Id).ToList();
                
                var activeLeadIds = allLeads.Where(l => l.IsClosed != true).Select(l => l.Id).ToList();
                var allLeadIds = allLeads.Select(l => l.Id).ToList();

                var dhakaToday = ToDhakaTime(DateTime.UtcNow).Date;
                var todayStart = dhakaToday;
                var todayEnd = dhakaToday.AddDays(1).AddSeconds(-1);
                var yesterdayStart = dhakaToday.AddDays(-1);
                var yesterdayEnd = dhakaToday.AddSeconds(-1);
                var weekStart = dhakaToday.AddDays(-(int)dhakaToday.DayOfWeek);
                var monthStart = new DateTime(dhakaToday.Year, dhakaToday.Month, 1);

                // Helper function to check if activity matches filters
                bool MatchesFilters(bool isParticipantActivity, bool isAdminActivity)
                {
                    if (isParticipantFilter && !isParticipantActivity) return false;
                    if (isAdminFilter && !isAdminActivity) return false;
                    return true;
                }

                // Count overdue activities (past due, not completed, and lead not closed) with filters
                int overdueMeetings = 0;
                if (activityType == "all" || activityType == "meeting")
                {
                    var meetings = await _context.Meetings
                        .Join(_context.Leads, m => m.LeadId, l => l.Id, (m, l) => new { m, l })
                        .Where(x => activeLeadIds.Contains(x.m.LeadId) && !x.m.IsDeleted && x.m.IsActive 
                            && x.m.MeetingDate.Date < dhakaToday && x.l.IsClosed != true)
                        .Select(x => new { x.m.Id, x.m.CreatedByUserId })
                        .ToListAsync();

                    foreach (var meeting in meetings)
                    {
                        bool isParticipant = await _context.ActivityParticipants
                            .AnyAsync(p => p.ActivityId == meeting.Id && p.ActivityType == "Meeting" && p.User.ContactEmail == userName && !p.IsDeleted);
                        bool isAdmin = meeting.CreatedByUserId == userName;
                        
                        if (MatchesFilters(isParticipant, isAdmin))
                            overdueMeetings++;
                    }
                }

                int overdueTasksCount = 0;
                if (activityType == "all" || activityType == "task")
                {
                    var tasks = await _context.Tasks
                        .Join(_context.Leads, t => t.LeadId, l => l.Id, (t, l) => new { t, l })
                        .Where(x => activeLeadIds.Contains(x.t.LeadId) && !x.t.IsDeleted && x.t.IsActive && x.l.IsClosed != true)
                        .Select(x => new { x.t.Id, x.t.EndDate, x.t.StartDate, x.t.DateAdded, x.t.CreatedByUserId })
                        .ToListAsync();

                    foreach (var task in tasks)
                    {
                        var taskDate = task.EndDate ?? task.StartDate ?? task.DateAdded ?? DateTime.UtcNow;
                        if (taskDate.Date >= dhakaToday) continue;

                        bool isParticipant = await _context.ActivityParticipants
                            .AnyAsync(p => p.ActivityId == task.Id && p.ActivityType == "Task" && p.User.ContactEmail == userName && !p.IsDeleted);
                        bool isAdmin = task.CreatedByUserId == userName;
                        
                        if (MatchesFilters(isParticipant, isAdmin))
                            overdueTasksCount++;
                    }
                }

                int overdueLocationsCount = 0;
                if (activityType == "all" || activityType == "location")
                {
                    var locations = await _context.Locations
                        .Join(_context.Leads, loc => loc.LeadId, lead => lead.Id, (loc, lead) => new { loc, lead })
                        .Where(x => activeLeadIds.Contains(x.loc.LeadId) && !x.loc.IsDeleted && x.loc.IsActive && x.lead.IsClosed != true)
                        .Select(x => new { x.loc.Id, x.loc.EndDate, x.loc.StartDate, x.loc.DateAdded, x.loc.CreatedByUserId })
                        .ToListAsync();

                    foreach (var location in locations)
                    {
                        var locDate = location.EndDate ?? location.StartDate ?? location.DateAdded ?? DateTime.UtcNow;
                        if (locDate.Date >= dhakaToday) continue;

                        bool isAdmin = location.CreatedByUserId == userName;
                        // Locations don't have participants, so isParticipant is always false
                        if (MatchesFilters(false, isAdmin))
                            overdueLocationsCount++;
                    }
                }

                int overdueCallsCount = 0;
                if (activityType == "all" || activityType == "call")
                {
                    var calls = await _context.Calls
                        .Join(_context.Leads, c => c.LeadId, l => l.Id, (c, l) => new { c, l })
                        .Where(x => activeLeadIds.Contains(x.c.LeadId) && !x.c.IsDeleted && x.c.IsActive && x.l.IsClosed != true)
                        .Select(x => new { x.c.Id, x.c.CallDate, x.c.CreatedByUserId })
                        .ToListAsync();

                    foreach (var call in calls)
                    {
                        if (call.CallDate.Date >= dhakaToday) continue;

                        bool isAdmin = call.CreatedByUserId == userName;
                        // Calls don't have participants, so isParticipant is always false
                        if (MatchesFilters(false, isAdmin))
                            overdueCallsCount++;
                    }
                }

                int overdueEmailsCount = 0;
                if (activityType == "all" || activityType == "email")
                {
                    var emails = await _context.EmailActivities
                        .Join(_context.Leads, e => e.LeadId, l => l.Id, (e, l) => new { e, l })
                        .Where(x => activeLeadIds.Contains(x.e.LeadId) && !x.e.IsDeleted && x.e.IsActive && x.l.IsClosed != true)
                        .Select(x => new { x.e.Id, x.e.DateAdded, x.e.CreatedByUserId })
                        .ToListAsync();

                    foreach (var email in emails)
                    {
                        var emailDate = email.DateAdded ?? DateTime.UtcNow;
                        if (emailDate.Date >= dhakaToday) continue;

                        bool isAdmin = email.CreatedByUserId == userName;
                        // Emails don't have participants, so isParticipant is always false
                        if (MatchesFilters(false, isAdmin))
                            overdueEmailsCount++;
                    }
                }

                var overdueActivities = overdueMeetings + overdueTasksCount + overdueLocationsCount + overdueCallsCount + overdueEmailsCount;

                // Count new leads today (created today)
                var newLeadsToday = await _context.Leads
                    .Where(l => !l.IsDeleted && l.LeadAssigned == userName && (companyId == null || l.CompanyId == companyId)
                        && l.DateAdded.HasValue && l.DateAdded.Value.Date == dhakaToday)
                    .CountAsync();

                // Count follow-ups due today (activities scheduled for today, not completed)
                var followUpMeetings = await _context.Meetings
                    .Where(m => activeLeadIds.Contains(m.LeadId) && !m.IsDeleted && m.IsActive && m.MeetingDate.Date == dhakaToday)
                    .CountAsync();

                var followUpTasks = await _context.Tasks
                    .Join(_context.Leads, t => t.LeadId, l => l.Id, (t, l) => new { t, l })
                    .Where(x => activeLeadIds.Contains(x.t.LeadId) && !x.t.IsDeleted && x.t.IsActive && x.l.IsClosed != true)
                    .ToListAsync();
                var followUpTasksCount = followUpTasks.Count(x => {
                    var taskDate = x.t.EndDate ?? x.t.StartDate ?? x.t.DateAdded ?? DateTime.UtcNow;
                    return taskDate.Date == dhakaToday;
                });

                var followUpLocations = await _context.Locations
                    .Join(_context.Leads, loc => loc.LeadId, lead => lead.Id, (loc, lead) => new { loc, lead })
                    .Where(x => activeLeadIds.Contains(x.loc.LeadId) && !x.loc.IsDeleted && x.loc.IsActive && x.lead.IsClosed != true)
                    .ToListAsync();
                var followUpLocationsCount = followUpLocations.Count(x => {
                    var locDate = x.loc.EndDate ?? x.loc.StartDate ?? x.loc.DateAdded ?? DateTime.UtcNow;
                    return locDate.Date == dhakaToday;
                });

                var followUpCalls = await _context.Calls
                    .Join(_context.Leads, c => c.LeadId, l => l.Id, (c, l) => new { c, l })
                    .Where(x => activeLeadIds.Contains(x.c.LeadId) && !x.c.IsDeleted && x.c.IsActive && x.l.IsClosed != true)
                    .ToListAsync();
                var followUpCallsCount = followUpCalls.Count(x => {
                    return x.c.CallDate.Date == dhakaToday;
                });

                var followUpsDue = followUpMeetings + followUpTasksCount + followUpLocationsCount + followUpCallsCount;

                // Count meetings booked today
                var meetingsBookedToday = await _context.Meetings
                    .Where(m => activeLeadIds.Contains(m.LeadId) && !m.IsDeleted 
                        && m.DateAdded.HasValue && m.DateAdded.Value.Date == dhakaToday)
                    .CountAsync();

                // Count meetings booked yesterday for comparison
                var meetingsBookedYesterday = await _context.Meetings
                    .Where(m => activeLeadIds.Contains(m.LeadId) && !m.IsDeleted 
                        && m.DateAdded.HasValue && m.DateAdded.Value.Date == yesterdayStart)
                    .CountAsync();

                var meetingsDiff = meetingsBookedToday - meetingsBookedYesterday;

                // Legacy data for backward compatibility - now showing activities scheduled/due today
                var meetingsToday = await _context.Meetings
                    .Where(m => activeLeadIds.Contains(m.LeadId) && !m.IsDeleted)
                    .ToListAsync();
                var meetingsTodayCount = meetingsToday.Count(m => 
                {
                    var meetingDateDhaka = ToDhakaTime(DateTime.SpecifyKind(m.MeetingDate, DateTimeKind.Utc));
                    return meetingDateDhaka >= todayStart && meetingDateDhaka <= todayEnd;
                });

                var meetingsWeek = meetingsToday.Count(m => 
                {
                    var meetingDateDhaka = ToDhakaTime(DateTime.SpecifyKind(m.MeetingDate, DateTimeKind.Utc));
                    return meetingDateDhaka >= weekStart;
                });

                var emailsAll = await _context.EmailActivities
                    .Where(e => activeLeadIds.Contains(e.LeadId) && !e.IsDeleted)
                    .ToListAsync();
                var emailsTodayCount = emailsAll.Count(e =>
                {
                    var emailDate = e.DateAdded ?? DateTime.UtcNow;
                    var emailDateDhaka = ToDhakaTime(DateTime.SpecifyKind(emailDate, DateTimeKind.Utc));
                    return emailDateDhaka >= todayStart && emailDateDhaka <= todayEnd;
                });

                var emailsWeekCount = emailsAll.Count(e =>
                {
                    var emailDate = e.DateAdded ?? DateTime.UtcNow;
                    var emailDateDhaka = ToDhakaTime(DateTime.SpecifyKind(emailDate, DateTimeKind.Utc));
                    return emailDateDhaka >= weekStart;
                });

                var tasksAll = await _context.Tasks
                    .Where(t => activeLeadIds.Contains(t.LeadId) && !t.IsDeleted)
                    .ToListAsync();
                var tasksTodayCount = tasksAll.Count(t =>
                {
                    var taskDate = t.EndDate ?? t.StartDate ?? t.DateAdded ?? DateTime.UtcNow;
                    var taskDateDhaka = ToDhakaTime(DateTime.SpecifyKind(taskDate, DateTimeKind.Utc));
                    return taskDateDhaka >= todayStart && taskDateDhaka <= todayEnd;
                });

                var tasksWeekCount = tasksAll.Count(t =>
                {
                    var taskDate = t.EndDate ?? t.StartDate ?? t.DateAdded ?? DateTime.UtcNow;
                    var taskDateDhaka = ToDhakaTime(DateTime.SpecifyKind(taskDate, DateTimeKind.Utc));
                    return taskDateDhaka >= weekStart;
                });

                var callsAll = await _context.Calls
                    .Where(c => activeLeadIds.Contains(c.LeadId) && !c.IsDeleted)
                    .ToListAsync();
                var callsTodayCount = callsAll.Count(c =>
                {
                    var callDateDhaka = ToDhakaTime(DateTime.SpecifyKind(c.CallDate, DateTimeKind.Utc));
                    return callDateDhaka >= todayStart && callDateDhaka <= todayEnd;
                });

                var callsWeekCount = callsAll.Count(c =>
                {
                    var callDateDhaka = ToDhakaTime(DateTime.SpecifyKind(c.CallDate, DateTimeKind.Utc));
                    return callDateDhaka >= weekStart;
                });

                return Json(new
                {
                    success = true,
                    overdueActivities,
                    newLeadsToday,
                    followUpsDue,
                    meetingsBooked = meetingsBookedToday,
                    meetingsDiff,
                    // Legacy data for backward compatibility - now showing activities scheduled/due today
                    data = new
                    {
                        today = new { meetings = meetingsTodayCount, emails = emailsTodayCount, tasks = tasksTodayCount, calls = callsTodayCount },
                        week = new { meetings = meetingsWeek, emails = emailsWeekCount, tasks = tasksWeekCount, calls = callsWeekCount }
                    }
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving activity summary", error = ex.Message });
            }
        }

        private string GetStageName(CRM.Core.Models.Pipeline? pipeline, int stageIndex)
        {
            if (pipeline == null || string.IsNullOrEmpty(pipeline.Stage))
                return $"Stage {stageIndex}";

            var stages = pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
            if (stageIndex >= 0 && stageIndex < stages.Length)
                return stages[stageIndex].Trim();

            return $"Stage {stageIndex}";
        }

        // API: GET /Dashboard/DiagnoseLeads - Diagnostic endpoint to check leads in date range
        [HttpGet]
        public async Task<IActionResult> DiagnoseLeads(string startDate, string endDate)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                if (!DateTime.TryParse(startDate, out var start) || !DateTime.TryParse(endDate, out var end))
                {
                    return Json(new { error = "Invalid date format" });
                }

                // Get ALL leads (not filtered by StartDate requirement)
                var allLeads = await _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId))
                    .Select(l => new
                    {
                        l.LeadNumber,
                        l.StartDate,
                        l.EndDate,
                        l.ClosedDate,
                        l.Zone,
                        l.Area,
                        l.IsDeleted,
                        l.CompanyId,
                        l.IsClosed,
                        l.ClosedStatus,
                        l.CurrentStage,
                        l.Amount,
                        PipelineStage = l.Pipeline != null ? l.Pipeline.Stage : null
                    })
                    .ToListAsync();

                // Calculate stage names
                var leadsWithStages = allLeads.Select(l => new
                {
                    l.LeadNumber,
                    l.StartDate,
                    l.EndDate,
                    l.ClosedDate,
                    l.Zone,
                    l.Area,
                    l.IsClosed,
                    l.ClosedStatus,
                    l.Amount,
                    StageName = l.PipelineStage != null && !string.IsNullOrEmpty(l.PipelineStage)
                        ? (l.CurrentStage >= 0 && l.CurrentStage < l.PipelineStage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length
                            ? l.PipelineStage.Split(',', StringSplitOptions.RemoveEmptyEntries)[l.CurrentStage].Trim()
                            : "")
                        : "",
                    IsClosedStage = l.PipelineStage != null && !string.IsNullOrEmpty(l.PipelineStage)
                        && l.CurrentStage == l.PipelineStage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length - 1
                }).ToList();

                // Build full stage names
                var leadsWithFullStages = leadsWithStages.Select(l => new
                {
                    l.LeadNumber,
                    l.StartDate,
                    l.EndDate,
                    l.ClosedDate,
                    l.Zone,
                    l.Area,
                    l.Amount,
                    StageName = l.StageName,
                    FullStageName = l.IsClosedStage && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus)
                        ? $"{l.StageName} ({l.ClosedStatus})"
                        : l.StageName,
                    IsClosedWin = !string.IsNullOrEmpty(l.StageName) &&
                        ((l.IsClosedStage && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus)
                            ? $"{l.StageName} ({l.ClosedStatus})"
                            : l.StageName).Contains("Closed", StringComparison.OrdinalIgnoreCase) &&
                         (l.IsClosedStage && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus)
                            ? $"{l.StageName} ({l.ClosedStatus})"
                            : l.StageName).Contains("Win", StringComparison.OrdinalIgnoreCase))
                }).ToList();

                // Check which leads fall in the date range
                var leadsInRange = leadsWithFullStages.Where(l =>
                {
                    var date = l.StartDate ?? l.EndDate ?? l.ClosedDate;
                    return date.HasValue && date.Value.Date >= start.Date && date.Value.Date <= end.Date;
                }).ToList();

                // Check Closed Win leads in range
                var closedWinInRange = leadsInRange.Where(l => l.IsClosedWin).ToList();

                return Json(new
                {
                    totalLeads = allLeads.Count,
                    leadsWithStartDate = allLeads.Count(l => l.StartDate.HasValue),
                    leadsInRangeAnyDate = leadsInRange.Count,
                    closedWinLeadsTotal = leadsWithFullStages.Count(l => l.IsClosedWin),
                    closedWinLeadsInRange = closedWinInRange.Count,
                    dateRange = new { start = start.ToString("yyyy-MM-dd"), end = end.ToString("yyyy-MM-dd") },
                    leadsInRange = leadsInRange.Select(l => new
                    {
                        l.LeadNumber,
                        startDate = l.StartDate?.ToString("yyyy-MM-dd"),
                        endDate = l.EndDate?.ToString("yyyy-MM-dd"),
                        closedDate = l.ClosedDate?.ToString("yyyy-MM-dd"),
                        dateUsed = (l.StartDate ?? l.EndDate ?? l.ClosedDate)?.ToString("yyyy-MM-dd"),
                        l.Zone,
                        l.Area,
                        l.Amount,
                        stageName = l.StageName,
                        fullStageName = l.FullStageName,
                        isClosedWin = l.IsClosedWin
                    })
                });
            }
            catch (Exception ex)
            {
                return Json(new { error = ex.Message, stackTrace = ex.StackTrace });
            }
        }

        // API: GET /Dashboard/GetAvailableLeadStatuses
        [HttpGet]
        public async Task<IActionResult> GetAvailableLeadStatuses()
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var query = _context.Leads
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId))
                    .Include(l => l.Pipeline);
                
                var leadsWithStages = await query
                    .Select(l => new
                    {
                        StageName = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                            ? (l.CurrentStage >= 0 && l.CurrentStage < l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length
                                ? l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries)[l.CurrentStage].Trim()
                                : "")
                            : "",
                        IsClosedStage = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                            && l.CurrentStage == l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length - 1,
                        IsClosed = l.IsClosed,
                        ClosedStatus = l.ClosedStatus
                    })
                    .ToListAsync();
                
                // Get unique stage names
                var statuses = leadsWithStages
                    .Select(l =>
                    {
                        var stageName = l.StageName;
                        
                        // If it's closed stage, append the closed status
                        if (l.IsClosedStage && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus))
                        {
                            stageName = $"{stageName} ({l.ClosedStatus})";
                        }
                        
                        return stageName;
                    })
                    .Where(s => !string.IsNullOrEmpty(s))
                    .Distinct()
                    .OrderBy(s => s)
                    .ToList();
                
                return Json(new { statuses });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetAvailableLeadStatuses: {ex.Message}");
                return StatusCode(500, new { message = "Error retrieving lead statuses", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetFilteredLeads
        [HttpGet]
        public async Task<IActionResult> GetFilteredLeads(string? zone = null, string? area = null, string? leadStatus = null, DateTime? startDate = null, DateTime? endDate = null)
        {
            try
            {
                var query = _context.Leads
                    .Include(l => l.Pipeline)
                    .Include(l => l.LeadProducts)
                    .Where(l => !l.IsDeleted);

                // Filter by zone if provided
                if (!string.IsNullOrEmpty(zone))
                {
                    query = query.Where(l => l.Zone == zone);
                }

                // Filter by area if provided
                if (!string.IsNullOrEmpty(area))
                {
                    query = query.Where(l => l.Area == area);
                }

                // Filter by date range if provided
                if (startDate.HasValue && endDate.HasValue)
                {
                    query = query.Where(l => l.StartDate >= startDate && l.StartDate <= endDate);
                }

                var leads = await query.OrderByDescending(l => l.DateAdded).ToListAsync();

                // Filter by lead status (pipeline stage) if provided
                var leadData = leads.Select(l => {
                    // Get current stage name
                    string currentStageName = "";
                    if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                    {
                        var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                        {
                            currentStageName = stages[l.CurrentStage].Trim();
                            if (l.CurrentStage == stages.Length - 1 && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus))
                            {
                                currentStageName = $"{currentStageName} ({l.ClosedStatus})";
                            }
                        }
                    }

                    // Get product name from LeadProducts if not set on Lead
                    string productName = l.ProductName;
                    if (string.IsNullOrEmpty(productName) && l.LeadProducts != null && l.LeadProducts.Any())
                    {
                        productName = l.LeadProducts.First().ProductName;
                    }

                    return new
                    {
                        id = l.Id,
                        no = l.LeadNumber ?? "N/A",
                        company = l.CompanyName,
                        productName = productName,
                        leadStatus = !string.IsNullOrEmpty(currentStageName) ? currentStageName : "No Stage",
                        leadAssigned = l.LeadAssigned,
                        startDate = l.StartDate,
                        endDate = l.EndDate,
                        dateAdded = l.DateAdded,
                        stageName = currentStageName
                    };
                }).ToList();

                // Apply lead status filter if provided
                if (!string.IsNullOrEmpty(leadStatus))
                {
                    leadData = leadData.Where(l => l.stageName.Equals(leadStatus, StringComparison.OrdinalIgnoreCase)).ToList();
                }

                return Json(leadData);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetFilteredLeads: {ex.Message}");
                return StatusCode(500, new { message = "Error retrieving filtered leads", error = ex.Message });
            }
        }

        /// <summary>
        /// API: GET /Dashboard/GetFilteredLeadsPaginated
        /// Efficient pagination with server-side caching for large datasets (50k+ leads)
        /// - Uses memory cache with 5-minute absolute expiration
        /// - Cache key based on filter combination
        /// - Returns paginated results without re-querying database
        /// - Supports offset-based pagination via Tabulator remote mode
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetFilteredLeadsPaginated(
            [FromQuery] List<string>? zone = null,
            [FromQuery] List<string>? area = null,
            [FromQuery] List<string>? leadStatus = null,
            DateTime? startDate = null,
            DateTime? endDate = null,
            bool revenueOnly = false,
            string? customRanges = null,
            [FromQuery] List<string>? employee = null,
            string dateType = "start",
            int page = 1,
            int size = 10,
            [FromQuery] List<string>? amountRange = null,
            [FromQuery] List<string>? productCategory = null,
            bool stale = false)
        {
            try
            {
                // Get current user's CompanyId from claims
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                {
                    return Json(new { data = new List<object>(), last_page = 0, total = 0, current_page = page, per_page = size });
                }

                // Generate cache key based on filters AND companyId
                var cacheKey = $"FilteredLeads_{companyId}_{string.Join(",", zone ?? [])}_{string.Join(",", area ?? [])}_{string.Join(",", leadStatus ?? [])}_{string.Join(",", employee ?? [])}_{string.Join(",", amountRange ?? [])}_{string.Join(",", productCategory ?? [])}_{startDate?.ToString("yyyyMMdd")}_{endDate?.ToString("yyyyMMdd")}_{revenueOnly}_{customRanges}_{dateType}_{stale}";
                
                List<object> allFilteredLeads;

                // Try to get from cache
                if (!_cache.TryGetValue(cacheKey, out allFilteredLeads))
                {
                    // Not in cache, query database with CompanyId filter
                    var query = _context.Leads
                        .Include(l => l.Pipeline)
                        .Include(l => l.LeadProducts)
                        .Where(l => !l.IsDeleted && l.CompanyId == companyId);

                    // Apply filters
                    if (zone != null && zone.Count > 0)
                    {
                        query = query.Where(l => zone.Contains(l.Zone));
                    }

                    if (area != null && area.Count > 0)
                    {
                        query = query.Where(l => area.Contains(l.Area));
                    }

                    if (employee != null && employee.Count > 0)
                    {
                        query = query.Where(l => employee.Contains(l.LeadAssigned));
                    }

                    var leads = await query.OrderByDescending(l => l.DateAdded).ToListAsync();

                    // Apply date filtering
                    if (!string.IsNullOrEmpty(customRanges) && startDate.HasValue && endDate.HasValue)
                    {
                        // Chart-bar click + custom ranges → intersect both
                        var ranges = DeserializeCustomRanges(customRanges);
                        leads = leads.Where(lead => {
                            var fd = dateType == "created" ? lead.DateAdded : (dateType == "end" ? lead.EndDate : lead.StartDate);
                            if (!fd.HasValue) return false;
                            if (dateType == "end" && lead.IsClosed == true) return false;
                            if (fd.Value.Date < startDate.Value.Date || fd.Value.Date > endDate.Value.Date) return false;
                            return ranges?.Any(r =>
                                DateTime.TryParse(r.Start, out var rs) &&
                                DateTime.TryParse(r.End, out var re) &&
                                fd.Value.Date >= rs.Date && fd.Value.Date <= re.Date) ?? false;
                        }).ToList();
                    }
                    else if (!string.IsNullOrEmpty(customRanges))
                    {
                        try
                        {
                            var ranges = DeserializeCustomRanges(customRanges);
                            if (ranges != null && ranges.Any())
                            {
                                leads = leads.Where(lead => {
                                    var filterDate = dateType == "created" ? lead.DateAdded : (dateType == "end" ? lead.EndDate : lead.StartDate);
                                    if (dateType == "end" && lead.IsClosed == true) return false;
                                    return filterDate.HasValue &&
                                        ranges.Any(range =>
                                        {
                                            if (DateTime.TryParse(range.Start, out var rangeStart) &&
                                                DateTime.TryParse(range.End, out var rangeEnd))
                                            {
                                                return filterDate.Value.Date >= rangeStart.Date &&
                                                       filterDate.Value.Date <= rangeEnd.Date;
                                            }
                                            return false;
                                        });
                                }).ToList();
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"Error parsing custom ranges: {ex.Message}");
                        }
                    }
                    else if (startDate.HasValue && endDate.HasValue)
                    {
                        leads = leads.Where(l =>
                        {
                            if (dateType == "end" && l.IsClosed == true) return false;
                            var filterDate = dateType == "created" ? l.DateAdded : (dateType == "end" ? l.EndDate : l.StartDate);
                            return filterDate.HasValue &&
                                   filterDate.Value.Date >= startDate.Value.Date &&
                                   filterDate.Value.Date <= endDate.Value.Date;
                        }).ToList();
                    }

                    var leadIds = leads.Select(l => l.Id).ToList();

                    // Batch fetch last contact dates and activity counts for all leads
                    var allActivities = await _context.Meetings
                        .Where(m => leadIds.Contains(m.LeadId) && !m.IsDeleted)
                        .Select(m => new { m.LeadId, Date = (DateTime?)m.MeetingDate })
                        .Concat(_context.Calls.Where(c => leadIds.Contains(c.LeadId) && !c.IsDeleted).Select(c => new { c.LeadId, Date = (DateTime?)c.CallDate }))
                        .Concat(_context.Tasks.Where(t => leadIds.Contains(t.LeadId) && !t.IsDeleted).Select(t => new { t.LeadId, Date = t.StartDate ?? t.DateAdded }))
                        .Concat(_context.Locations.Where(l => leadIds.Contains(l.LeadId) && !l.IsDeleted).Select(l => new { l.LeadId, Date = l.StartDate ?? l.DateAdded }))
                        .ToListAsync();

                    var lastContactDates = allActivities
                        .GroupBy(a => a.LeadId)
                        .ToDictionary(g => g.Key, g => g.Max(a => a.Date));

                    var activityCountMap = allActivities
                        .GroupBy(a => a.LeadId)
                        .ToDictionary(g => g.Key, g => g.Count());

                    // Transform data
                    var leadData = leads.Select(l => {
                        string currentStageName = "";
                        if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                        {
                            var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                            if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                            {
                                currentStageName = stages[l.CurrentStage].Trim();
                                if (l.CurrentStage == stages.Length - 1 && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus))
                                {
                                    currentStageName = $"{currentStageName} ({l.ClosedStatus})";
                                }
                            }
                        }

                        string productName = l.ProductName;
                        if (string.IsNullOrEmpty(productName) && l.LeadProducts != null && l.LeadProducts.Any())
                        {
                            productName = l.LeadProducts.First().ProductName;
                        }

                        return new
                        {
                            id = l.Id,
                            no = l.LeadNumber ?? "N/A",
                            company = l.CompanyName,
                            productName = productName,
                            amount = l.Amount ?? 0,
                            leadStatus = !string.IsNullOrEmpty(currentStageName) ? currentStageName : "No Stage",
                            leadAssigned = l.LeadAssigned,
                            startDate = l.StartDate,
                            endDate = l.EndDate,
                            dateAdded = l.DateAdded,
                            stageName = currentStageName,
                            lastContactedAt = lastContactDates.ContainsKey(l.Id) ? lastContactDates[l.Id] : (DateTime?)null,
                            activityCount = activityCountMap.ContainsKey(l.Id) ? activityCountMap[l.Id] : 0
                        };
                    }).ToList();

                    // Apply stale leads filter (no activity in last 7 days)
                    if (stale)
                    {
                        var cutoff = DateTime.UtcNow.AddDays(-7);
                        leadData = leadData.Where(l =>
                            (l.lastContactedAt == null && l.dateAdded != null && l.dateAdded < cutoff) ||
                            (l.lastContactedAt != null && l.lastContactedAt < cutoff)
                        ).ToList();
                    }

                    // Apply revenue filter if requested (Closed Win leads only)
                    if (revenueOnly)
                    {
                        leadData = leadData.Where(l => 
                            !string.IsNullOrEmpty(l.stageName) &&
                            l.stageName.Contains("Closed", StringComparison.OrdinalIgnoreCase) &&
                            l.stageName.Contains("Win", StringComparison.OrdinalIgnoreCase)
                        ).ToList();
                    }
                    // Apply lead status filter if provided
                    else if (leadStatus != null && leadStatus.Count > 0)
                    {
                        leadData = leadData.Where(l => leadStatus.Any(s => l.stageName.Equals(s, StringComparison.OrdinalIgnoreCase))).ToList();
                    }

                    // Apply amount range filter if provided
                    if (amountRange != null && amountRange.Count > 0)
                    {
                        leadData = leadData.Where(l => {
                            var amount = l.amount;
                            return amountRange.Any(range => {
                                var parts = range.Split('-');
                                if (parts.Length == 2 && 
                                    decimal.TryParse(parts[0], out var min) && 
                                    decimal.TryParse(parts[1], out var max))
                                {
                                    return amount >= min && amount <= max;
                                }
                                return false;
                            });
                        }).ToList();
                    }

                    // Apply product category filter if provided
                    if (productCategory != null && productCategory.Count > 0)
                    {
                        // Get lead IDs that have products with matching categories
                        var leadsWithMatchingProducts = await _context.LeadProducts
                            .Include(lp => lp.Product)
                            .Where(lp => leadIds.Contains(lp.LeadId) && 
                                        lp.Product != null && 
                                        !lp.Product.IsDeleted &&
                                        productCategory.Contains(lp.Product.Category.ToString()))
                            .Select(lp => lp.LeadId)
                            .Distinct()
                            .ToListAsync();

                        leadData = leadData.Where(l => leadsWithMatchingProducts.Contains(l.id)).ToList();
                    }

                    allFilteredLeads = leadData.Cast<object>().ToList();

                    // Cache for 5 minutes
                    var cacheOptions = new MemoryCacheEntryOptions()
                        .SetAbsoluteExpiration(TimeSpan.FromMinutes(5))
                        .SetSlidingExpiration(TimeSpan.FromMinutes(2));

                    _cache.Set(cacheKey, allFilteredLeads, cacheOptions);
                }

                // Calculate pagination
                var totalCount = allFilteredLeads.Count;
                var totalPages = (int)Math.Ceiling(totalCount / (double)size);
                var skip = (page - 1) * size;
                
                var paginatedData = allFilteredLeads
                    .Skip(skip)
                    .Take(size)
                    .ToList();

                return Json(new
                {
                    data = paginatedData,
                    last_page = totalPages,
                    total = totalCount,
                    current_page = page,
                    per_page = size
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetFilteredLeadsPaginated: {ex.Message}");
                return StatusCode(500, new { message = "Error retrieving filtered leads", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetLeadStats
        [HttpGet]
        public async Task<IActionResult> GetLeadStats(string period = "monthly", DateTime? startDate = null, DateTime? endDate = null, [FromQuery] List<string>? zone = null, [FromQuery] List<string>? area = null, [FromQuery] List<string>? leadStatus = null, string? customRanges = null, [FromQuery] List<string>? employee = null, string dateType = "start", [FromQuery] List<string>? amountRange = null, [FromQuery] List<string>? productCategory = null)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var userName = User.Identity?.Name;
                Console.WriteLine($"========== GetLeadStats START ==========");
                Console.WriteLine($"Called by user: {userName}");
                Console.WriteLine($"Parameters: period={period}, zone={string.Join(",", zone ?? [])}, area={string.Join(",", area ?? [])}, leadStatus={string.Join(",", leadStatus ?? [])}");
                Console.WriteLine($"CustomRanges parameter: {customRanges}");
                Console.WriteLine($"========================================");
                
                var query = _context.Leads
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId));

                var totalLeadsBeforeFilter = await query.CountAsync();
                Console.WriteLine($"Total leads before filtering: {totalLeadsBeforeFilter}");

                // Filter by zone if provided
                if (zone != null && zone.Count > 0)
                {
                    query = query.Where(l => zone.Contains(l.Zone));
                    var afterZoneFilter = await query.CountAsync();
                    Console.WriteLine($"After zone filter ({string.Join(",", zone)}): {afterZoneFilter} leads");
                }

                // Filter by area if provided
                if (area != null && area.Count > 0)
                {
                    query = query.Where(l => area.Contains(l.Area));
                    var afterAreaFilter = await query.CountAsync();
                    Console.WriteLine($"After area filter ({string.Join(",", area)}): {afterAreaFilter} leads");
                }

                // Filter by employee if provided
                if (employee != null && employee.Count > 0)
                {
                    query = query.Where(l => employee.Contains(l.LeadAssigned));
                }

                // Filter by amount range if provided
                if (amountRange != null && amountRange.Count > 0)
                {
                    var amountFilters = new List<System.Linq.Expressions.Expression<Func<CRM.Core.Models.Lead, bool>>>();
                    
                    foreach (var range in amountRange)
                    {
                        var parts = range.Split('-');
                        if (parts.Length == 2 && decimal.TryParse(parts[0], out var min) && decimal.TryParse(parts[1], out var max))
                        {
                            amountFilters.Add(l => l.Amount >= min && l.Amount <= max);
                        }
                    }
                    
                    if (amountFilters.Any())
                    {
                        // Combine all amount filters with OR logic
                        var combinedFilter = amountFilters.Aggregate((expr1, expr2) => 
                        {
                            var param = System.Linq.Expressions.Expression.Parameter(typeof(CRM.Core.Models.Lead), "l");
                            var body = System.Linq.Expressions.Expression.OrElse(
                                System.Linq.Expressions.Expression.Invoke(expr1, param),
                                System.Linq.Expressions.Expression.Invoke(expr2, param)
                            );
                            return System.Linq.Expressions.Expression.Lambda<Func<CRM.Core.Models.Lead, bool>>(body, param);
                        });
                        
                        query = query.Where(combinedFilter);
                    }
                }

                // Filter by product category if provided
                if (productCategory != null && productCategory.Count > 0)
                {
                    // Include LeadProducts to filter by product category
                    query = query.Include(l => l.LeadProducts).ThenInclude(lp => lp.Product);
                    
                    // Filter leads that have products with matching categories
                    query = query.Where(l => l.LeadProducts.Any(lp => 
                        lp.Product != null && productCategory.Contains(lp.Product.Category.ToString())));
                }

                // Filter by lead status if provided
                if (leadStatus != null && leadStatus.Count > 0)
                {
                    Console.WriteLine($"Filtering by leadStatus: {string.Join(",", leadStatus)}");
                    
                    // Include the pipeline to access stage information
                    query = query.Include(l => l.Pipeline);
                    
                    // Get all leads with their pipeline stages to filter
                    var leadsWithStages = await query
                        .Select(l => new
                        {
                            Lead = l,
                            StageName = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                                ? (l.CurrentStage >= 0 && l.CurrentStage < l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length
                                    ? l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries)[l.CurrentStage].Trim()
                                    : "")
                                : "",
                            IsClosedStage = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                                && l.CurrentStage == l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length - 1,
                            PipelineStages = l.Pipeline != null ? l.Pipeline.Stage : null,
                            CurrentStageIndex = l.CurrentStage
                        })
                        .ToListAsync();
                    
                    Console.WriteLine($"Total leads before stage filtering: {leadsWithStages.Count}");
                    
                    // Debug: Show sample stage names
                    var sampleStages = leadsWithStages
                        .Where(l => !string.IsNullOrEmpty(l.StageName))
                        .GroupBy(l => l.StageName)
                        .Select(g => new { StageName = g.Key, Count = g.Count() })
                        .OrderByDescending(x => x.Count)
                        .Take(20)
                        .ToList();
                    Console.WriteLine($"Stage names in database: {string.Join(", ", sampleStages.Select(s => $"{s.StageName}({s.Count})"))}");
                    
                    // Filter by the stage name that matches the selected status
                    var filteredLeads = leadsWithStages.Where(l =>
                    {
                        var stageName = l.StageName;
                        
                        // Build the full stage name with closed status if applicable
                        var fullStageName = stageName;
                        if (l.IsClosedStage && l.Lead.IsClosed == true && !string.IsNullOrEmpty(l.Lead.ClosedStatus))
                        {
                            fullStageName = $"{stageName} ({l.Lead.ClosedStatus})";
                        }
                        
                        // Match by full stage name (case-insensitive) against any selected status
                        return !string.IsNullOrEmpty(fullStageName) && 
                               leadStatus!.Any(s => fullStageName.Equals(s, StringComparison.OrdinalIgnoreCase));
                    }).ToList();
                    
                    Console.WriteLine($"After stage name filtering ({string.Join(",", leadStatus!)}): {filteredLeads.Count} leads");
                    
                    if (filteredLeads.Count == 0)
                    {
                        Console.WriteLine($"No leads found for statuses '{string.Join(",", leadStatus!)}'. Available stages: {string.Join(", ", sampleStages.Select(s => s.StageName))}");
                    }
                    
                    // Extract just the leads
                    var leadsRaw = (dateType == "created"
                        ? filteredLeads
                            .Where(l => l.Lead.DateAdded.HasValue)
                            .Select(l => l.Lead.DateAdded!.Value)
                        : dateType == "end"
                        ? filteredLeads
                            .Where(l => l.Lead.EndDate.HasValue)
                            .Select(l => l.Lead.EndDate!.Value)
                        : filteredLeads
                            .Where(l => l.Lead.StartDate.HasValue)
                            .Select(l => l.Lead.StartDate!.Value)
                        ).ToList();

                    // Normalize dates - use Date part only to avoid timezone issues
                    var leads = leadsRaw.Select(d => d.Date).ToList();

                    Console.WriteLine($"Found {leads.Count} leads after filtering");

                    // Apply custom date ranges filter if provided
                    if (!string.IsNullOrEmpty(customRanges))
                    {
                        try
                        {
                            Console.WriteLine($"Attempting to parse customRanges: {customRanges}");
                            var ranges = DeserializeCustomRanges(customRanges);
                            Console.WriteLine($"Deserialized {ranges?.Count ?? 0} ranges");
                            
                            if (ranges != null && ranges.Any())
                            {
                                foreach (var range in ranges)
                                {
                                    Console.WriteLine($"Range: {range.Start} to {range.End}");
                                }
                                
                                var beforeFilter = leads.Count;
                                leads = leads.Where(leadDate => 
                                    ranges.Any(range => 
                                    {
                                        if (DateTime.TryParse(range.Start, out var rangeStart) && 
                                            DateTime.TryParse(range.End, out var rangeEnd))
                                        {
                                            var matches = leadDate.Date >= rangeStart.Date && leadDate.Date <= rangeEnd.Date;
                                            if (matches)
                                            {
                                                Console.WriteLine($"Lead date {leadDate:yyyy-MM-dd} matches range {rangeStart:yyyy-MM-dd} to {rangeEnd:yyyy-MM-dd}");
                                            }
                                            return matches;
                                        }
                                        Console.WriteLine($"Failed to parse range: {range.Start} to {range.End}");
                                        return false;
                                    })
                                ).ToList();
                                Console.WriteLine($"After custom ranges filtering: {leads.Count} leads (was {beforeFilter})");
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"Error parsing custom ranges: {ex.Message}");
                            Console.WriteLine($"Stack trace: {ex.StackTrace}");
                        }
                    }
                    // Filter by date range if provided (and no custom ranges)
                    else if (startDate.HasValue && endDate.HasValue)
                    {
                        leads = leads.Where(l => l >= startDate && l <= endDate).ToList();
                        Console.WriteLine($"After date filtering: {leads.Count} leads");
                    }

                    var groupedData = period.ToLower() switch
                    {
                        "weekly" => GroupByWeek(leads, startDate, endDate),
                        "monthly" => GroupByMonth(leads, startDate, endDate),
                        "quarterly" => GroupByQuarter(leads, startDate, endDate),
                        "yearly" => GroupByYear(leads, startDate, endDate),
                        "none" when !string.IsNullOrEmpty(customRanges) => GroupByCustomRanges(leads, customRanges),
                        "custom" => GroupByMonth(leads, startDate, endDate),
                        _ => GroupByMonth(leads, startDate, endDate)
                    };

                    Console.WriteLine($"Returning grouped data for period: {period}");
                    return Json(groupedData);
                }
                else
                {
                    // No lead status filter - use original logic with amounts
                    var rawLeadDataRaw = (dateType == "created"
                        ? await query.Where(l => l.DateAdded.HasValue)
                              .Select(l => new { Date = l.DateAdded!.Value, Amount = l.Amount ?? 0m })
                              .ToListAsync()
                        : dateType == "end"
                        ? await query.Where(l => l.EndDate.HasValue)
                              .Select(l => new { Date = l.EndDate!.Value, Amount = l.Amount ?? 0m })
                              .ToListAsync()
                        : await query.Where(l => l.StartDate.HasValue)
                              .Select(l => new { Date = l.StartDate!.Value, Amount = l.Amount ?? 0m })
                              .ToListAsync());

                    // Normalize DateAdded - use Date part only to avoid timezone issues
                    var rawLeadData = rawLeadDataRaw.Select(l => new { Date = l.Date.Date, Amount = l.Amount }).ToList();

                    Console.WriteLine($"Found {rawLeadData.Count} leads");
                    
                    // Debug: Log dates for "created" mode
                    if (dateType == "created" && rawLeadData.Count > 0)
                    {
                        Console.WriteLine("=== CREATED DATE DEBUG ===");
                        foreach (var item in rawLeadData.Take(10))
                        {
                            var weekNum = System.Globalization.CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(
                                item.Date, System.Globalization.CalendarWeekRule.FirstDay, DayOfWeek.Saturday);
                            Console.WriteLine($"Date: {item.Date:yyyy-MM-dd} ({item.Date.DayOfWeek}) -> Week {weekNum}, {item.Date.Year}");
                        }
                        Console.WriteLine("=== END DEBUG ===");
                    }

                    // Apply custom date ranges filter if provided
                    if (!string.IsNullOrEmpty(customRanges))
                    {
                        try
                        {
                            Console.WriteLine($"Attempting to parse customRanges: {customRanges}");
                            var ranges = DeserializeCustomRanges(customRanges);
                            Console.WriteLine($"Deserialized {ranges?.Count ?? 0} ranges");
                            
                            if (ranges != null && ranges.Any())
                            {
                                foreach (var range in ranges)
                                {
                                    Console.WriteLine($"Range: {range.Start} to {range.End}");
                                }
                                
                                var beforeFilter = rawLeadData.Count;
                                rawLeadData = rawLeadData.Where(l => 
                                    ranges.Any(range => 
                                    {
                                        if (DateTime.TryParse(range.Start, out var rangeStart) && 
                                            DateTime.TryParse(range.End, out var rangeEnd))
                                        {
                                            var matches = l.Date.Date >= rangeStart.Date && l.Date.Date <= rangeEnd.Date;
                                            if (matches)
                                            {
                                                Console.WriteLine($"Lead date {l.Date:yyyy-MM-dd} matches range {rangeStart:yyyy-MM-dd} to {rangeEnd:yyyy-MM-dd}");
                                            }
                                            return matches;
                                        }
                                        Console.WriteLine($"Failed to parse range: {range.Start} to {range.End}");
                                        return false;
                                    })
                                ).ToList();
                                Console.WriteLine($"After custom ranges filtering: {rawLeadData.Count} leads (was {beforeFilter})");
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"Error parsing custom ranges: {ex.Message}");
                            Console.WriteLine($"Stack trace: {ex.StackTrace}");
                        }
                    }
                    // Filter by date range if provided (and no custom ranges)
                    else if (startDate.HasValue && endDate.HasValue)
                    {
                        rawLeadData = rawLeadData.Where(l => l.Date >= startDate && l.Date <= endDate).ToList();
                        Console.WriteLine($"After date filtering: {rawLeadData.Count} leads");
                    }

                    // Group with amounts included
                    var groupedData = period.ToLower() switch
                    {
                        "weekly"    => GroupByWeekWithAmounts(rawLeadData.Select(l => (l.Date, l.Amount)).ToList()),
                        "quarterly" => GroupByQuarterWithAmounts(rawLeadData.Select(l => (l.Date, l.Amount)).ToList()),
                        "yearly"    => GroupByYearWithAmounts(rawLeadData.Select(l => (l.Date, l.Amount)).ToList()),
                        "none" when !string.IsNullOrEmpty(customRanges)
                                    => GroupByCustomRangesWithAmounts(rawLeadData.Select(l => (l.Date, l.Amount)).ToList(), customRanges),
                        _           => GroupByMonthWithAmounts(rawLeadData.Select(l => (l.Date, l.Amount)).ToList()),
                    };

                    // Debug: Log the grouped data for weekly
                    if (period.ToLower() == "weekly")
                    {
                        Console.WriteLine("=== WEEKLY GROUPING DEBUG ===");
                        foreach (var item in rawLeadData)
                        {
                            var weekNum = System.Globalization.CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(
                                item.Date, System.Globalization.CalendarWeekRule.FirstDay, DayOfWeek.Friday);
                            Console.WriteLine($"Date: {item.Date:yyyy-MM-dd} ({item.Date.DayOfWeek}) -> Week {weekNum}, {item.Date.Year}");
                        }
                        Console.WriteLine("=== END DEBUG ===");
                    }

                    Console.WriteLine($"Returning grouped data for period: {period}");
                    return Json(groupedData);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetLeadStats: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return StatusCode(500, new { message = "Error retrieving lead stats", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetZonesAndAreas
        [HttpGet]
        public async Task<IActionResult> GetZonesAndAreas()
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var zones = await _context.Leads
                    .Where(l => !l.IsDeleted && !string.IsNullOrEmpty(l.Zone) && (companyId == null || l.CompanyId == companyId))
                    .Select(l => l.Zone!)
                    .Distinct()
                    .OrderBy(z => z)
                    .ToListAsync();

                var areas = await _context.Leads
                    .Where(l => !l.IsDeleted && !string.IsNullOrEmpty(l.Area) && (companyId == null || l.CompanyId == companyId))
                    .Select(l => l.Area!)
                    .Distinct()
                    .OrderBy(a => a)
                    .ToListAsync();

                return Json(new { zones, areas });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving zones and areas", error = ex.Message });
            }
        }
        // API: GET /Dashboard/GetAmountStats
        [HttpGet]
        public async Task<IActionResult> GetAmountStats(string period = "monthly", DateTime? startDate = null, DateTime? endDate = null, [FromQuery] List<string>? zone = null, [FromQuery] List<string>? area = null, string? customRanges = null, [FromQuery] List<string>? leadStatus = null, [FromQuery] List<string>? employee = null, string dateType = "start", [FromQuery] List<string>? amountRange = null, [FromQuery] List<string>? productCategory = null)
        {
            try
            {
                Console.WriteLine($"========== GetAmountStats START ==========");
                Console.WriteLine($"Parameters: period={period}, zone={string.Join(",", zone ?? [])}, area={string.Join(",", area ?? [])}");
                Console.WriteLine($"CustomRanges: {customRanges}");
                Console.WriteLine($"==========================================");
                
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var query = _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId));

                if (zone != null && zone.Count > 0) query = query.Where(l => zone.Contains(l.Zone));
                if (area != null && area.Count > 0) query = query.Where(l => area.Contains(l.Area));
                if (employee != null && employee.Count > 0) query = query.Where(l => employee.Contains(l.LeadAssigned));

                // Filter by amount range if provided
                if (amountRange != null && amountRange.Count > 0)
                {
                    var amountFilters = new List<System.Linq.Expressions.Expression<Func<CRM.Core.Models.Lead, bool>>>();
                    
                    foreach (var range in amountRange)
                    {
                        var parts = range.Split('-');
                        if (parts.Length == 2 && decimal.TryParse(parts[0], out var min) && decimal.TryParse(parts[1], out var max))
                        {
                            amountFilters.Add(l => l.Amount >= min && l.Amount <= max);
                        }
                    }
                    
                    if (amountFilters.Any())
                    {
                        // Combine all amount filters with OR logic
                        var combinedFilter = amountFilters.Aggregate((expr1, expr2) => 
                        {
                            var param = System.Linq.Expressions.Expression.Parameter(typeof(CRM.Core.Models.Lead), "l");
                            var body = System.Linq.Expressions.Expression.OrElse(
                                System.Linq.Expressions.Expression.Invoke(expr1, param),
                                System.Linq.Expressions.Expression.Invoke(expr2, param)
                            );
                            return System.Linq.Expressions.Expression.Lambda<Func<CRM.Core.Models.Lead, bool>>(body, param);
                        });
                        
                        query = query.Where(combinedFilter);
                    }
                }

                // Filter by product category if provided
                if (productCategory != null && productCategory.Count > 0)
                {
                    // Include LeadProducts to filter by product category
                    query = query.Include(l => l.LeadProducts).ThenInclude(lp => lp.Product);
                    
                    // Filter leads that have products with matching categories
                    query = query.Where(l => l.LeadProducts.Any(lp => 
                        lp.Product != null && productCategory.Contains(lp.Product.Category.ToString())));
                }

                var leadsWithStages = await query.Select(l => new
                {
                    Lead = l,
                    StageName = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                        ? (l.CurrentStage >= 0 && l.CurrentStage < l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length
                            ? l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries)[l.CurrentStage].Trim()
                            : "")
                        : "",
                    IsClosedStage = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                        && l.CurrentStage == l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length - 1
                }).ToListAsync();

                Console.WriteLine($"GetAmountStats: Total leads in query (before Closed Win filter): {leadsWithStages.Count}");

                var closedWinLeads = leadsWithStages.Where(l =>
                {
                    var stageName = l.StageName;
                    var fullStageName = stageName;
                    if (l.IsClosedStage && l.Lead.IsClosed == true && !string.IsNullOrEmpty(l.Lead.ClosedStatus))
                    {
                        fullStageName = $"{stageName} ({l.Lead.ClosedStatus})";
                    }
                    if (leadStatus != null && leadStatus.Count > 0)
                    {
                        return leadStatus.Any(s => string.Equals(fullStageName, s, StringComparison.OrdinalIgnoreCase));
                    }
                    return true; // No status filter: include ALL leads
                }).ToList();
                
                Console.WriteLine($"GetAmountStats: Found {closedWinLeads.Count} Closed Win leads");
                
                // Log all stage names to understand what stages exist
                var allStages = leadsWithStages
                    .Select(l => {
                        var stageName = l.StageName;
                        if (l.IsClosedStage && l.Lead.IsClosed == true && !string.IsNullOrEmpty(l.Lead.ClosedStatus))
                        {
                            return $"{stageName} ({l.Lead.ClosedStatus})";
                        }
                        return stageName;
                    })
                    .Where(s => !string.IsNullOrEmpty(s))
                    .GroupBy(s => s)
                    .Select(g => new { Stage = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count)
                    .Take(10)
                    .ToList();
                Console.WriteLine($"GetAmountStats: Top stages in database: {string.Join(", ", allStages.Select(s => $"{s.Stage}({s.Count})"))}");
                
                foreach (var lead in closedWinLeads.Take(5))
                {
                    Console.WriteLine($"  Lead {lead.Lead.LeadNumber}: ClosedDate={lead.Lead.ClosedDate}, EndDate={lead.Lead.EndDate}, StartDate={lead.Lead.StartDate}, Amount={lead.Lead.Amount}");
                }

                // First, let's check ALL leads with dates in the system (for debugging)
                var allLeadsWithDates = leadsWithStages
                    .Select(l => new
                    {
                        Date = l.Lead.StartDate ?? l.Lead.EndDate ?? l.Lead.ClosedDate,
                        Stage = l.IsClosedStage && l.Lead.IsClosed == true && !string.IsNullOrEmpty(l.Lead.ClosedStatus)
                            ? $"{l.StageName} ({l.Lead.ClosedStatus})"
                            : l.StageName,
                        IsClosed = l.Lead.IsClosed,
                        ClosedStatus = l.Lead.ClosedStatus,
                        Amount = l.Lead.Amount ?? 0,
                        LeadNumber = l.Lead.LeadNumber
                    })
                    .Where(l => l.Date.HasValue)
                    .ToList();
                
                Console.WriteLine($"GetAmountStats: Total leads with dates: {allLeadsWithDates.Count}");
                
                // Check if any leads fall in the custom range
                if (!string.IsNullOrEmpty(customRanges))
                {
                    try
                    {
                        var ranges = DeserializeCustomRanges(customRanges);
                        if (ranges != null && ranges.Any())
                        {
                            Console.WriteLine($"GetAmountStats: Checking {allLeadsWithDates.Count} leads against {ranges.Count} custom ranges");
                            foreach (var range in ranges)
                            {
                                if (DateTime.TryParse(range.Start, out var rangeStart) && 
                                    DateTime.TryParse(range.End, out var rangeEnd))
                                {
                                    var leadsInRange = allLeadsWithDates
                                        .Where(l => l.Date!.Value.Date >= rangeStart.Date && l.Date!.Value.Date <= rangeEnd.Date)
                                        .ToList();
                                    Console.WriteLine($"GetAmountStats: ALL leads (any stage) in range {rangeStart:yyyy-MM-dd} to {rangeEnd:yyyy-MM-dd}: {leadsInRange.Count}");
                                    
                                    // Show Closed Win leads specifically
                                    var closedWinInRange = leadsInRange.Where(l => 
                                        !string.IsNullOrEmpty(l.Stage) &&
                                        l.Stage.Contains("Closed", StringComparison.OrdinalIgnoreCase) &&
                                        l.Stage.Contains("Win", StringComparison.OrdinalIgnoreCase)
                                    ).ToList();
                                    Console.WriteLine($"GetAmountStats: Closed Win leads in range: {closedWinInRange.Count}");
                                    
                                    foreach (var lead in leadsInRange.Take(10))
                                    {
                                        Console.WriteLine($"  Lead {lead.LeadNumber}: Date={lead.Date:yyyy-MM-dd}, Stage='{lead.Stage}', IsClosed={lead.IsClosed}, ClosedStatus='{lead.ClosedStatus}', Amount={lead.Amount}");
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error checking leads in range: {ex.Message}");
                    }
                }

                var leadData = (dateType == "created"
                    ? closedWinLeads.Where(l => l.Lead.DateAdded.HasValue)
                        .Select(l => new { Date = l.Lead.DateAdded!.Value, Amount = l.Lead.Amount ?? 0, LeadId = l.Lead.Id })
                    : dateType == "end"
                    ? closedWinLeads.Where(l => l.Lead.IsClosed != true && l.Lead.EndDate.HasValue)
                        .Select(l => new { Date = l.Lead.EndDate!.Value, Amount = l.Lead.Amount ?? 0, LeadId = l.Lead.Id })
                    : closedWinLeads.Where(l => l.Lead.StartDate.HasValue)
                        .Select(l => new { Date = l.Lead.StartDate!.Value, Amount = l.Lead.Amount ?? 0, LeadId = l.Lead.Id })
                    ).ToList();

                Console.WriteLine($"GetAmountStats: Found {leadData.Count} Closed Win leads with valid dates");
                if (leadData.Any())
                {
                    Console.WriteLine($"GetAmountStats: Sample Closed Win leads with dates:");
                    foreach (var lead in leadData.Take(5))
                    {
                        Console.WriteLine($"  LeadId={lead.LeadId}, Date={lead.Date:yyyy-MM-dd}, Amount={lead.Amount}");
                    }
                }
                Console.WriteLine($"GetAmountStats: Date range filter - Start: {startDate}, End: {endDate}, CustomRanges: {customRanges}");

                // Apply custom date ranges filter if provided
                if (!string.IsNullOrEmpty(customRanges))
                {
                    try
                    {
                        var ranges = DeserializeCustomRanges(customRanges);
                        if (ranges != null && ranges.Any())
                        {
                            var beforeFilter = leadData.Count;
                            leadData = leadData.Where(l => 
                                ranges.Any(range => 
                                {
                                    if (DateTime.TryParse(range.Start, out var rangeStart) && 
                                        DateTime.TryParse(range.End, out var rangeEnd))
                                    {
                                        return l.Date.Date >= rangeStart.Date && l.Date.Date <= rangeEnd.Date;
                                    }
                                    return false;
                                })
                            ).ToList();
                            Console.WriteLine($"GetAmountStats: After custom ranges filter - {leadData.Count} leads (was {beforeFilter})");
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error parsing custom ranges: {ex.Message}");
                    }
                }
                // Apply date filtering if no custom ranges
                else if (startDate.HasValue && endDate.HasValue)
                {
                    var beforeFilter = leadData.Count;
                    leadData = leadData.Where(l => l.Date.Date >= startDate.Value.Date && l.Date.Date <= endDate.Value.Date).ToList();
                    Console.WriteLine($"GetAmountStats: After date filter - {leadData.Count} leads (was {beforeFilter})");
                    
                    if (leadData.Any())
                    {
                        Console.WriteLine($"GetAmountStats: Date range in filtered data - Min: {leadData.Min(l => l.Date)}, Max: {leadData.Max(l => l.Date)}");
                    }
                }
                else
                {
                    Console.WriteLine($"GetAmountStats: No date filter applied, showing all {leadData.Count} leads");
                    if (leadData.Any())
                    {
                        Console.WriteLine($"GetAmountStats: Date range in all data - Min: {leadData.Min(l => l.Date)}, Max: {leadData.Max(l => l.Date)}");
                    }
                }

                // Group data by period
                var labels = new List<string>();
                var amounts = new List<decimal>();
                var leadCounts = new List<int>();

                Console.WriteLine($"GetAmountStats: Grouping by period '{period}' with {leadData.Count} leads");

                switch (period.ToLower())
                {
                    case "none":
                        // No grouping - return total for all filtered data
                        if (!string.IsNullOrEmpty(customRanges))
                        {
                            var noneResult = (dynamic)GroupByCustomRangesAmount(
                                leadData.Select(l => (l.Date, l.Amount)).ToList(), customRanges);
                            foreach (var lbl in noneResult.labels) labels.Add((string)lbl);
                            foreach (var amt in noneResult.amounts) amounts.Add((decimal)amt);
                            foreach (var cnt in noneResult.leadCounts) leadCounts.Add((int)cnt);
                        }
                        else
                        {
                            // Return single aggregated result
                            labels.Add("Total");
                            amounts.Add(leadData.Sum(l => l.Amount));
                            leadCounts.Add(leadData.Count);
                            Console.WriteLine($"GetAmountStats: None period - Total Amount: {leadData.Sum(l => l.Amount)}, Count: {leadData.Count}");
                        }
                        break;

                    case "custom":
                        // For custom period, group by month
                        var customGroups = leadData
                            .GroupBy(l => new { l.Date.Year, l.Date.Month })
                            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                            .ToList();
                        
                        Console.WriteLine($"GetAmountStats: Custom period - found {customGroups.Count} month groups");
                        
                        foreach (var group in customGroups)
                        {
                            labels.Add($"{new DateTime(group.Key.Year, group.Key.Month, 1):MMM yyyy}");
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                        }
                        break;

                    case "weekly":
                        var weeklyGroups = leadData
                            .GroupBy(l => new { Year = l.Date.Year, Week = System.Globalization.CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(l.Date, System.Globalization.CalendarWeekRule.FirstDay, DayOfWeek.Saturday) })
                            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Week)
                            .ToList();
                        
                        Console.WriteLine($"GetAmountStats: Weekly - found {weeklyGroups.Count} week groups");
                        
                        foreach (var group in weeklyGroups)
                        {
                            var firstDay = group.Min(l => l.Date);
                            var lastDay = group.Max(l => l.Date);
                            labels.Add($"{firstDay:dd MMM yyyy} - {lastDay:dd MMM yyyy}");
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                            Console.WriteLine($"  Week: {firstDay:dd MMM yyyy} - {lastDay:dd MMM yyyy}, Amount: {group.Sum(l => l.Amount)}, Count: {group.Count()}");
                        }
                        break;

                    case "monthly":
                        var monthlyGroups = leadData
                            .GroupBy(l => new { l.Date.Year, l.Date.Month })
                            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                            .ToList();
                        
                        Console.WriteLine($"GetAmountStats: Monthly - found {monthlyGroups.Count} month groups");
                        
                        foreach (var group in monthlyGroups)
                        {
                            labels.Add($"{new DateTime(group.Key.Year, group.Key.Month, 1):MMM yyyy}");
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                            Console.WriteLine($"  Month: {new DateTime(group.Key.Year, group.Key.Month, 1):MMM yyyy}, Amount: {group.Sum(l => l.Amount)}, Count: {group.Count()}");
                        }
                        break;

                    case "quarterly":
                        var quarterlyGroups = leadData
                            .GroupBy(l => new { l.Date.Year, Quarter = (l.Date.Month - 1) / 3 + 1 })
                            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Quarter)
                            .ToList();
                        
                        Console.WriteLine($"GetAmountStats: Quarterly - found {quarterlyGroups.Count} quarter groups");
                        
                        foreach (var group in quarterlyGroups)
                        {
                            labels.Add($"Q{group.Key.Quarter} {group.Key.Year}");
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                            Console.WriteLine($"  Quarter: Q{group.Key.Quarter} {group.Key.Year}, Amount: {group.Sum(l => l.Amount)}, Count: {group.Count()}");
                        }
                        break;

                    case "yearly":
                        var yearlyGroups = leadData
                            .GroupBy(l => l.Date.Year)
                            .OrderBy(g => g.Key)
                            .ToList();
                        
                        Console.WriteLine($"GetAmountStats: Yearly - found {yearlyGroups.Count} year groups");
                        
                        foreach (var group in yearlyGroups)
                        {
                            labels.Add(group.Key.ToString());
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                            Console.WriteLine($"  Year: {group.Key}, Amount: {group.Sum(l => l.Amount)}, Count: {group.Count()}");
                        }
                        break;

                    default:
                        // Default to monthly
                        var defaultGroups = leadData
                            .GroupBy(l => new { l.Date.Year, l.Date.Month })
                            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                            .ToList();
                        foreach (var group in defaultGroups)
                        {
                            labels.Add($"{new DateTime(group.Key.Year, group.Key.Month, 1):MMM yyyy}");
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                        }
                        break;
                }

                Console.WriteLine($"GetAmountStats: Returning {labels.Count} data points");

                return Json(new { labels, amounts, leadCounts });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetAmountStats: {ex.Message}");
                return StatusCode(500, new { message = "Error retrieving amount stats", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetManagerLeadStats (manager-scoped lead count trends)
        [HttpGet]
        public async Task<IActionResult> GetManagerLeadStats(string period = "monthly", string? employee = null, string? leadStatus = null, string dateType = "start", string? customRanges = null, DateTime? startDate = null, DateTime? endDate = null)
        {
            try
            {
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userIdClaim, out var managerId))
                    return Json(new { labels = new List<string>(), data = new List<int>() });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { labels = new List<string>(), data = new List<int>() });

                // Get all SDR (Id, Name) pairs for this manager's team
                var teamSdrs = await GetTeamSdrAsync(managerId, companyId);
                if (!teamSdrs.Any())
                    return Json(new { labels = new List<string>(), data = new List<int>() });

                // If employee filter provided, intersect with team members
                var effectiveSdrs = !string.IsNullOrEmpty(employee)
                    ? teamSdrs.Where(s => s.Name.Equals(employee, StringComparison.OrdinalIgnoreCase)).ToList()
                    : teamSdrs;

                if (!effectiveSdrs.Any())
                    return Json(new { labels = new List<string>(), data = new List<int>() });

                var effectiveIds   = effectiveSdrs.Select(s => s.Id).ToList();
                var effectiveNames = effectiveSdrs.Select(s => s.Name).ToList();

                var query = _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && ((l.LeadAssignedUserId != null && effectiveIds.Contains(l.LeadAssignedUserId.Value))
                                 || (l.LeadAssignedUserId == null && effectiveNames.Contains(l.LeadAssigned))));

                // Filter by lead status if provided
                if (!string.IsNullOrEmpty(leadStatus))
                {
                    var leadsWithStages = await query
                        .Select(l => new
                        {
                            Lead = l,
                            StageName = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                                ? (l.CurrentStage >= 0 && l.CurrentStage < l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length
                                    ? l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries)[l.CurrentStage].Trim()
                                    : "")
                                : "",
                            IsClosedStage = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                                && l.CurrentStage == l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length - 1
                        })
                        .ToListAsync();

                    var filteredLeads = leadsWithStages.Where(l =>
                    {
                        var stageName = l.StageName;
                        var fullStageName = stageName;
                        if (l.IsClosedStage && l.Lead.IsClosed == true && !string.IsNullOrEmpty(l.Lead.ClosedStatus))
                        {
                            fullStageName = $"{stageName} ({l.Lead.ClosedStatus})";
                        }
                        return fullStageName.Equals(leadStatus, StringComparison.OrdinalIgnoreCase);
                    }).ToList();

                    var leads = filteredLeads
                        .Where(l => dateType == "created" ? l.Lead.DateAdded.HasValue : (dateType == "end" ? l.Lead.EndDate.HasValue : l.Lead.StartDate.HasValue))
                        .Select(l => (dateType == "created" ? l.Lead.DateAdded!.Value : (dateType == "end" ? l.Lead.EndDate!.Value : l.Lead.StartDate!.Value)).Date)
                        .ToList();

                    // Apply date filter
                    if (!string.IsNullOrEmpty(customRanges))
                    {
                        var ranges = DeserializeCustomRanges(customRanges);
                        if (ranges != null && ranges.Any())
                            leads = leads.Where(d => ranges.Any(r =>
                                DateTime.TryParse(r.Start, out var rs) && DateTime.TryParse(r.End, out var re) &&
                                d >= rs.Date && d <= re.Date)).ToList();
                    }
                    else if (startDate.HasValue && endDate.HasValue)
                    {
                        leads = leads.Where(d => d >= startDate.Value.Date && d <= endDate.Value.Date).ToList();
                    }

                    var groupedData = period.ToLower() switch
                    {
                        "weekly"    => GroupByWeek(leads, null, null),
                        "monthly"   => GroupByMonth(leads, null, null),
                        "quarterly" => GroupByQuarter(leads, null, null),
                        "yearly"    => GroupByYear(leads, null, null),
                        "none" when !string.IsNullOrEmpty(customRanges) => GroupByCustomRanges(leads, customRanges),
                        _           => GroupByMonth(leads, null, null)
                    };

                    return Json(groupedData);
                }
                else
                {
                    // No status filter - get all leads with dates
                    var rawLeadData = await query
                        .Where(l => dateType == "created" ? l.DateAdded.HasValue : (dateType == "end" ? l.EndDate.HasValue : l.StartDate.HasValue))
                        .Select(l => new { Date = (dateType == "created" ? l.DateAdded!.Value : (dateType == "end" ? l.EndDate!.Value : l.StartDate!.Value)).Date, Amount = l.Amount ?? 0m })
                        .ToListAsync();

                    // Apply date filter
                    var filteredRaw = rawLeadData.AsEnumerable();
                    if (!string.IsNullOrEmpty(customRanges))
                    {
                        var ranges = DeserializeCustomRanges(customRanges);
                        if (ranges != null && ranges.Any())
                            filteredRaw = filteredRaw.Where(l => ranges.Any(r =>
                                DateTime.TryParse(r.Start, out var rs) && DateTime.TryParse(r.End, out var re) &&
                                l.Date >= rs.Date && l.Date <= re.Date));
                    }
                    else if (startDate.HasValue && endDate.HasValue)
                    {
                        filteredRaw = filteredRaw.Where(l => l.Date >= startDate.Value.Date && l.Date <= endDate.Value.Date);
                    }
                    var finalRaw = filteredRaw.Select(l => (l.Date, l.Amount)).ToList();

                    var groupedData = period.ToLower() switch
                    {
                        "weekly"    => GroupByWeekWithAmounts(finalRaw),
                        "quarterly" => GroupByQuarterWithAmounts(finalRaw),
                        "yearly"    => GroupByYearWithAmounts(finalRaw),
                        "none" when !string.IsNullOrEmpty(customRanges) => GroupByCustomRangesWithAmounts(finalRaw, customRanges),
                        _           => GroupByMonthWithAmounts(finalRaw)
                    };

                    return Json(groupedData);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetManagerLeadStats: {ex.Message}");
                return StatusCode(500, new { message = "Error retrieving manager lead stats", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetManagerAmountStats (manager-scoped revenue trends)
        [HttpGet]
        public async Task<IActionResult> GetManagerAmountStats(string period = "monthly", string? employee = null, string? leadStatus = null, string dateType = "start", string? customRanges = null, DateTime? startDate = null, DateTime? endDate = null)
        {
            try
            {
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userIdClaim, out var managerId))
                    return Json(new { labels = new List<string>(), amounts = new List<decimal>(), leadCounts = new List<int>() });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { labels = new List<string>(), amounts = new List<decimal>(), leadCounts = new List<int>() });

                // Get all SDR (Id, Name) pairs for this manager's team
                var teamSdrs = await GetTeamSdrAsync(managerId, companyId);
                if (!teamSdrs.Any())
                    return Json(new { labels = new List<string>(), amounts = new List<decimal>(), leadCounts = new List<int>() });

                // If employee filter provided, intersect with team members
                var effectiveSdrs = !string.IsNullOrEmpty(employee)
                    ? teamSdrs.Where(s => s.Name.Equals(employee, StringComparison.OrdinalIgnoreCase)).ToList()
                    : teamSdrs;

                if (!effectiveSdrs.Any())
                    return Json(new { labels = new List<string>(), amounts = new List<decimal>(), leadCounts = new List<int>() });

                var effectiveIds   = effectiveSdrs.Select(s => s.Id).ToList();
                var effectiveNames = effectiveSdrs.Select(s => s.Name).ToList();

                var query = _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && ((l.LeadAssignedUserId != null && effectiveIds.Contains(l.LeadAssignedUserId.Value))
                                 || (l.LeadAssignedUserId == null && effectiveNames.Contains(l.LeadAssigned))));

                var leadsWithStages = await query.Select(l => new
                {
                    Lead = l,
                    StageName = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                        ? (l.CurrentStage >= 0 && l.CurrentStage < l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length
                            ? l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries)[l.CurrentStage].Trim()
                            : "")
                        : "",
                    IsClosedStage = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                        && l.CurrentStage == l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length - 1
                }).ToListAsync();

                // Filter by lead status if provided, otherwise include all leads
                var filteredLeads = leadsWithStages.Where(l =>
                {
                    var stageName = l.StageName;
                    var fullStageName = stageName;
                    if (l.IsClosedStage && l.Lead.IsClosed == true && !string.IsNullOrEmpty(l.Lead.ClosedStatus))
                    {
                        fullStageName = $"{stageName} ({l.Lead.ClosedStatus})";
                    }
                    if (!string.IsNullOrEmpty(leadStatus))
                    {
                        return fullStageName.Equals(leadStatus, StringComparison.OrdinalIgnoreCase);
                    }
                    return true; // No status filter: include all leads
                }).ToList();

                var leadData = filteredLeads
                    .Where(l => dateType == "created" ? l.Lead.DateAdded.HasValue : (dateType == "end" ? l.Lead.EndDate.HasValue : l.Lead.StartDate.HasValue))
                    .Select(l => new { Date = dateType == "created" ? l.Lead.DateAdded!.Value : (dateType == "end" ? l.Lead.EndDate!.Value : l.Lead.StartDate!.Value), Amount = l.Lead.Amount ?? 0, LeadId = l.Lead.Id })
                    .ToList();

                // Apply date filter
                var filteredLeadData = leadData.AsEnumerable();
                if (!string.IsNullOrEmpty(customRanges))
                {
                    var ranges = DeserializeCustomRanges(customRanges);
                    if (ranges != null && ranges.Any())
                        filteredLeadData = filteredLeadData.Where(l => ranges.Any(r =>
                            DateTime.TryParse(r.Start, out var rs) && DateTime.TryParse(r.End, out var re) &&
                            l.Date.Date >= rs.Date && l.Date.Date <= re.Date));
                }
                else if (startDate.HasValue && endDate.HasValue)
                {
                    filteredLeadData = filteredLeadData.Where(l => l.Date.Date >= startDate.Value.Date && l.Date.Date <= endDate.Value.Date);
                }
                leadData = filteredLeadData.ToList();

                // Group data by period
                var labels = new List<string>();
                var amounts = new List<decimal>();
                var leadCounts = new List<int>();

                // Handle "none" period with custom ranges
                if (period.ToLower() == "none" && !string.IsNullOrEmpty(customRanges))
                {
                    var noneResult = (dynamic)GroupByCustomRangesAmount(
                        leadData.Select(l => (l.Date, (decimal)l.Amount)).ToList(), customRanges);
                    foreach (var lbl in noneResult.labels) labels.Add((string)lbl);
                    foreach (var amt in noneResult.amounts) amounts.Add((decimal)amt);
                    foreach (var cnt in noneResult.leadCounts) leadCounts.Add((int)cnt);
                    return Json(new { labels, amounts, leadCounts });
                }

                switch (period.ToLower())
                {
                    case "weekly":
                        var weeklyGroups = leadData
                            .GroupBy(l => new { Year = l.Date.Year, Week = System.Globalization.CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(l.Date, System.Globalization.CalendarWeekRule.FirstDay, DayOfWeek.Saturday) })
                            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Week)
                            .ToList();

                        foreach (var group in weeklyGroups)
                        {
                            var firstDay = group.Min(l => l.Date);
                            var lastDay = group.Max(l => l.Date);
                            labels.Add($"{firstDay:dd MMM yyyy} - {lastDay:dd MMM yyyy}");
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                        }
                        break;

                    case "monthly":
                        var monthlyGroups = leadData
                            .GroupBy(l => new { l.Date.Year, l.Date.Month })
                            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                            .ToList();

                        foreach (var group in monthlyGroups)
                        {
                            labels.Add($"{new DateTime(group.Key.Year, group.Key.Month, 1):MMM yyyy}");
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                        }
                        break;

                    case "quarterly":
                        var quarterlyGroups = leadData
                            .GroupBy(l => new { l.Date.Year, Quarter = (l.Date.Month - 1) / 3 + 1 })
                            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Quarter)
                            .ToList();

                        foreach (var group in quarterlyGroups)
                        {
                            labels.Add($"Q{group.Key.Quarter} {group.Key.Year}");
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                        }
                        break;

                    case "yearly":
                        var yearlyGroups = leadData
                            .GroupBy(l => l.Date.Year)
                            .OrderBy(g => g.Key)
                            .ToList();

                        foreach (var group in yearlyGroups)
                        {
                            labels.Add(group.Key.ToString());
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                        }
                        break;

                    default:
                        // Default to monthly
                        var defaultGroups = leadData
                            .GroupBy(l => new { l.Date.Year, l.Date.Month })
                            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                            .ToList();
                        foreach (var group in defaultGroups)
                        {
                            labels.Add($"{new DateTime(group.Key.Year, group.Key.Month, 1):MMM yyyy}");
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                        }
                        break;
                }

                return Json(new { labels, amounts, leadCounts });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetManagerAmountStats: {ex.Message}");
                return StatusCode(500, new { message = "Error retrieving manager amount stats", error = ex.Message });
            }
        }



        // API: GET /Dashboard/GetAreasByZone
        [HttpGet]
        public async Task<IActionResult> GetAreasByZone(string zone)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var query = _context.Leads
                    .Where(l => !l.IsDeleted && !string.IsNullOrEmpty(l.Area) && (companyId == null || l.CompanyId == companyId));

                if (!string.IsNullOrEmpty(zone))
                {
                    query = query.Where(l => l.Zone == zone);
                }

                var areas = await query
                    .Select(l => l.Area!)
                    .Distinct()
                    .OrderBy(a => a)
                    .ToListAsync();

                return Json(new { areas });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving areas", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetProductCategories
        [HttpGet]
        public async Task<IActionResult> GetProductCategories()
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                // Get distinct product categories from Products table
                var categories = await _context.Products
                    .Where(p => !p.IsDeleted && (companyId == null || p.CompanyId == companyId))
                    .Select(p => p.Category.ToString())
                    .Distinct()
                    .OrderBy(c => c)
                    .ToListAsync();

                return Json(new { categories });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving product categories", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetComparisonData
        [HttpGet]
        public async Task<IActionResult> GetComparisonData(string period = "monthly", DateTime? startDate = null, DateTime? endDate = null)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                // Determine date range based on period
                var now = DateTime.UtcNow;
                var rangeStart = startDate ?? GetPeriodStart(period, now);
                var rangeEnd = endDate ?? now;

                // Get all leads in the date range
                var leads = await _context.Leads
                    .Where(l => !l.IsDeleted && l.DateAdded >= rangeStart && l.DateAdded <= rangeEnd && (companyId == null || l.CompanyId == companyId))
                    .ToListAsync();

                // Get all deals in the date range
                var deals = await _context.Deals
                    .Where(d => !d.IsDeleted && d.DateAdded >= rangeStart && d.DateAdded <= rangeEnd && (companyId == null || d.CompanyId == companyId))
                    .ToListAsync();

                // Get all campaigns in the date range
                var campaigns = await _context.Campaigns
                    .Where(c => !c.IsDeleted && c.DateAdded >= rangeStart && c.DateAdded <= rangeEnd && (companyId == null || c.CompanyId == companyId))
                    .ToListAsync();

                // Group data by period
                var groupedData = GroupComparisonData(leads, deals, campaigns, period, rangeStart, rangeEnd);

                return Json(groupedData);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetComparisonData: {ex.Message}");
                return StatusCode(500, new { message = "Error retrieving comparison data", error = ex.Message });
            }
        }

        private DateTime GetPeriodStart(string period, DateTime now)
        {
            return period.ToLower() switch
            {
                "daily" => now.AddDays(-30),
                "monthly" => now.AddMonths(-12),
                "quarterly" => now.AddMonths(-24),
                "yearly" => now.AddYears(-5),
                _ => now.AddMonths(-12)
            };
        }

        private object GroupComparisonData(List<CRM.Core.Models.Lead> leads, List<CRM.Core.Models.Deal> deals, List<CRM.Core.Models.Campaign> campaigns, string period, DateTime rangeStart, DateTime rangeEnd)
        {
            var labels = new List<string>();
            var leadsCreated = new List<int>();
            var leadsAssigned = new List<int>();
            var leadsClosed = new List<int>();
            var leadsWon = new List<int>();
            var dealsCreated = new List<int>();
            var dealsClosed = new List<int>();
            var campaignsCreated = new List<int>();

            switch (period.ToLower())
            {
                case "daily":
                    for (var date = rangeStart.Date; date <= rangeEnd.Date; date = date.AddDays(1))
                    {
                        labels.Add(date.ToString("dd MMM"));
                        var nextDate = date.AddDays(1);

                        leadsCreated.Add(leads.Count(l => l.DateAdded >= date && l.DateAdded < nextDate));
                        leadsAssigned.Add(leads.Count(l => !string.IsNullOrEmpty(l.LeadAssigned) && l.DateAdded >= date && l.DateAdded < nextDate));
                        leadsClosed.Add(leads.Count(l => l.IsClosed == true && l.DateAdded >= date && l.DateAdded < nextDate));
                        leadsWon.Add(leads.Count(l => l.IsClosed == true && l.ClosedStatus == "Won" && l.DateAdded >= date && l.DateAdded < nextDate));
                        dealsCreated.Add(deals.Count(d => d.DateAdded >= date && d.DateAdded < nextDate));
                        dealsClosed.Add(0); // Deal model doesn't have IsClosed property
                        campaignsCreated.Add(campaigns.Count(c => c.DateAdded >= date && c.DateAdded < nextDate));
                    }
                    break;

                case "monthly":
                    var monthStart = new DateTime(rangeStart.Year, rangeStart.Month, 1);
                    var monthEnd = new DateTime(rangeEnd.Year, rangeEnd.Month, 1).AddMonths(1);

                    for (var date = monthStart; date < monthEnd; date = date.AddMonths(1))
                    {
                        labels.Add(date.ToString("MMM yyyy"));
                        var nextMonth = date.AddMonths(1);

                        leadsCreated.Add(leads.Count(l => l.DateAdded >= date && l.DateAdded < nextMonth));
                        leadsAssigned.Add(leads.Count(l => !string.IsNullOrEmpty(l.LeadAssigned) && l.DateAdded >= date && l.DateAdded < nextMonth));
                        leadsClosed.Add(leads.Count(l => l.IsClosed == true && l.DateAdded >= date && l.DateAdded < nextMonth));
                        leadsWon.Add(leads.Count(l => l.IsClosed == true && l.ClosedStatus == "Won" && l.DateAdded >= date && l.DateAdded < nextMonth));
                        dealsCreated.Add(deals.Count(d => d.DateAdded >= date && d.DateAdded < nextMonth));
                        dealsClosed.Add(0); // Deal model doesn't have IsClosed property
                        campaignsCreated.Add(campaigns.Count(c => c.DateAdded >= date && c.DateAdded < nextMonth));
                    }
                    break;

                case "quarterly":
                    var quarterStart = new DateTime(rangeStart.Year, ((rangeStart.Month - 1) / 3) * 3 + 1, 1);
                    var quarterEnd = new DateTime(rangeEnd.Year, ((rangeEnd.Month - 1) / 3) * 3 + 1, 1).AddMonths(3);

                    for (var date = quarterStart; date < quarterEnd; date = date.AddMonths(3))
                    {
                        var quarter = ((date.Month - 1) / 3) + 1;
                        labels.Add($"Q{quarter} {date.Year}");
                        var nextQuarter = date.AddMonths(3);

                        leadsCreated.Add(leads.Count(l => l.DateAdded >= date && l.DateAdded < nextQuarter));
                        leadsAssigned.Add(leads.Count(l => !string.IsNullOrEmpty(l.LeadAssigned) && l.DateAdded >= date && l.DateAdded < nextQuarter));
                        leadsClosed.Add(leads.Count(l => l.IsClosed == true && l.DateAdded >= date && l.DateAdded < nextQuarter));
                        leadsWon.Add(leads.Count(l => l.IsClosed == true && l.ClosedStatus == "Won" && l.DateAdded >= date && l.DateAdded < nextQuarter));
                        dealsCreated.Add(deals.Count(d => d.DateAdded >= date && d.DateAdded < nextQuarter));
                        dealsClosed.Add(0); // Deal model doesn't have IsClosed property
                        campaignsCreated.Add(campaigns.Count(c => c.DateAdded >= date && c.DateAdded < nextQuarter));
                    }
                    break;

                case "yearly":
                    for (var year = rangeStart.Year; year <= rangeEnd.Year; year++)
                    {
                        labels.Add(year.ToString());
                        var yearStart = new DateTime(year, 1, 1);
                        var yearEnd = new DateTime(year + 1, 1, 1);

                        leadsCreated.Add(leads.Count(l => l.DateAdded >= yearStart && l.DateAdded < yearEnd));
                        leadsAssigned.Add(leads.Count(l => !string.IsNullOrEmpty(l.LeadAssigned) && l.DateAdded >= yearStart && l.DateAdded < yearEnd));
                        leadsClosed.Add(leads.Count(l => l.IsClosed == true && l.DateAdded >= yearStart && l.DateAdded < yearEnd));
                        leadsWon.Add(leads.Count(l => l.IsClosed == true && l.ClosedStatus == "Won" && l.DateAdded >= yearStart && l.DateAdded < yearEnd));
                        dealsCreated.Add(deals.Count(d => d.DateAdded >= yearStart && d.DateAdded < yearEnd));
                        dealsClosed.Add(0); // Deal model doesn't have IsClosed property
                        campaignsCreated.Add(campaigns.Count(c => c.DateAdded >= yearStart && c.DateAdded < yearEnd));
                    }
                    break;

                default: // custom or monthly
                    var customMonthStart = new DateTime(rangeStart.Year, rangeStart.Month, 1);
                    var customMonthEnd = new DateTime(rangeEnd.Year, rangeEnd.Month, 1).AddMonths(1);

                    for (var date = customMonthStart; date < customMonthEnd; date = date.AddMonths(1))
                    {
                        labels.Add(date.ToString("MMM yyyy"));
                        var nextMonth = date.AddMonths(1);

                        leadsCreated.Add(leads.Count(l => l.DateAdded >= date && l.DateAdded < nextMonth));
                        leadsAssigned.Add(leads.Count(l => !string.IsNullOrEmpty(l.LeadAssigned) && l.DateAdded >= date && l.DateAdded < nextMonth));
                        leadsClosed.Add(leads.Count(l => l.IsClosed == true && l.DateAdded >= date && l.DateAdded < nextMonth));
                        leadsWon.Add(leads.Count(l => l.IsClosed == true && l.ClosedStatus == "Won" && l.DateAdded >= date && l.DateAdded < nextMonth));
                        dealsCreated.Add(deals.Count(d => d.DateAdded >= date && d.DateAdded < nextMonth));
                        dealsClosed.Add(0); // Deal model doesn't have IsClosed property
                        campaignsCreated.Add(campaigns.Count(c => c.DateAdded >= date && c.DateAdded < nextMonth));
                    }
                    break;
            }

            return new
            {
                labels = labels.ToArray(),
                leadsCreated = leadsCreated.ToArray(),
                leadsAssigned = leadsAssigned.ToArray(),
                leadsClosed = leadsClosed.ToArray(),
                leadsWon = leadsWon.ToArray(),
                dealsCreated = dealsCreated.ToArray(),
                campaignsCreated = campaignsCreated.ToArray()
            };
        }

        // Groups leads into one bucket per custom date range (for "None" period mode)
        private object GroupByCustomRanges(List<DateTime> leads, string customRangesJson)
        {
            var labels = new List<string>();
            var data = new List<int>();

            try
            {
                var ranges = DeserializeCustomRanges(customRangesJson);
                if (ranges == null || !ranges.Any())
                    return new { labels = labels.ToArray(), data = data.ToArray() };

                foreach (var range in ranges)
                {
                    if (!DateTime.TryParse(range.Start, out var rangeStart) ||
                        !DateTime.TryParse(range.End, out var rangeEnd))
                        continue;

                    var count = leads.Count(d => d.Date >= rangeStart.Date && d.Date <= rangeEnd.Date);
                    var label = rangeStart == rangeEnd
                        ? rangeStart.ToString("dd MMM yyyy")
                        : $"{rangeStart:dd MMM yyyy} – {rangeEnd:dd MMM yyyy}";

                    labels.Add(label);
                    data.Add(count);
                }
            }
            catch { }

            return new { labels = labels.ToArray(), data = data.ToArray() };
        }

        // Same as above but for amount data
        private object GroupByCustomRangesAmount(List<(DateTime Date, decimal Amount)> leads, string customRangesJson)
        {
            var labels = new List<string>();
            var amounts = new List<decimal>();
            var leadCounts = new List<int>();

            try
            {
                var ranges = DeserializeCustomRanges(customRangesJson);
                if (ranges == null || !ranges.Any())
                    return new { labels = labels.ToArray(), amounts = amounts.ToArray(), leadCounts = leadCounts.ToArray() };

                foreach (var range in ranges)
                {
                    if (!DateTime.TryParse(range.Start, out var rangeStart) ||
                        !DateTime.TryParse(range.End, out var rangeEnd))
                        continue;

                    var inRange = leads.Where(l => l.Date.Date >= rangeStart.Date && l.Date.Date <= rangeEnd.Date).ToList();
                    var label = rangeStart == rangeEnd
                        ? rangeStart.ToString("dd MMM yyyy")
                        : $"{rangeStart:dd MMM yyyy} – {rangeEnd:dd MMM yyyy}";

                    labels.Add(label);
                    amounts.Add(inRange.Sum(l => l.Amount));
                    leadCounts.Add(inRange.Count);
                }
            }
            catch { }

            return new { labels = labels.ToArray(), amounts = amounts.ToArray(), leadCounts = leadCounts.ToArray() };
        }

        private object GroupByWeek(List<DateTime> leads, DateTime? startDate, DateTime? endDate)
        {
            var grouped = leads
                .GroupBy(l => new
                {
                    Year = l.Year,
                    Week = System.Globalization.CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(
                        l,
                        System.Globalization.CalendarWeekRule.FirstDay,
                        DayOfWeek.Saturday)
                })
                .Select(g => new
                {
                    label = $"{g.Min():yyyy-MM-dd}|{g.Max():yyyy-MM-dd}|Week {g.Key.Week}, {g.Key.Year}",
                    count = g.Count(),
                    date  = g.Min()
                })
                .OrderBy(x => x.date)
                .ToList();

            return new
            {
                labels = grouped.Select(x => x.label).ToArray(),
                data   = grouped.Select(x => x.count).ToArray()
            };
        }

        private object GroupByMonth(List<DateTime> leads, DateTime? startDate, DateTime? endDate)
        {
            var grouped = leads
                .GroupBy(l => new
                {
                    Year = l.Year,
                    Month = l.Month
                })
                .Select(g => new
                {
                    label = $"{System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(g.Key.Month)} {g.Key.Year}",
                    count = g.Count(),
                    year = g.Key.Year,
                    month = g.Key.Month
                })
                .OrderBy(x => x.year).ThenBy(x => x.month)
                .ToList();

            return new
            {
                labels = grouped.Select(x => x.label).ToArray(),
                data = grouped.Select(x => x.count).ToArray()
            };
        }

        private object GroupByQuarter(List<DateTime> leads, DateTime? startDate, DateTime? endDate)
        {
            var grouped = leads
                .GroupBy(l => new
                {
                    Year = l.Year,
                    Quarter = (l.Month - 1) / 3 + 1
                })
                .Select(g => new
                {
                    label = $"Q{g.Key.Quarter} {g.Key.Year}",
                    count = g.Count(),
                    year = g.Key.Year,
                    quarter = g.Key.Quarter
                })
                .OrderBy(x => x.year).ThenBy(x => x.quarter)
                .ToList();

            return new
            {
                labels = grouped.Select(x => x.label).ToArray(),
                data = grouped.Select(x => x.count).ToArray()
            };
        }

        private object GroupByYear(List<DateTime> leads, DateTime? startDate, DateTime? endDate)
        {
            var grouped = leads
                .GroupBy(l => l.Year)
                .Select(g => new
                {
                    label = g.Key.ToString(),
                    count = g.Count(),
                    year = g.Key
                })
                .OrderBy(x => x.year)
                .ToList();

            return new
            {
                labels = grouped.Select(x => x.label).ToArray(),
                data = grouped.Select(x => x.count).ToArray()
            };
        }

        // GroupBy methods with amounts for lead chart tooltips
        private object GroupByWeekWithAmounts(List<(DateTime Date, decimal Amount)> leads)
        {
            var grouped = leads
                .GroupBy(l => new {
                    l.Date.Year,
                    Week = System.Globalization.CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(
                        l.Date, System.Globalization.CalendarWeekRule.FirstDay, DayOfWeek.Saturday)
                })
                .Select(g => new {
                    // Embed actual start/end dates so JS can use them directly for click-filtering
                    label   = $"{g.Min(l => l.Date):yyyy-MM-dd}|{g.Max(l => l.Date):yyyy-MM-dd}|Week {g.Key.Week}, {g.Key.Year}",
                    count   = g.Count(),
                    amount  = g.Sum(l => l.Amount),
                    sortKey = g.Min(l => l.Date)
                })
                .OrderBy(x => x.sortKey)
                .ToList();

            return new {
                labels  = grouped.Select(x => x.label).ToArray(),
                data    = grouped.Select(x => x.count).ToArray(),
                amounts = grouped.Select(x => x.amount).ToArray()
            };
        }

        private object GroupByMonthWithAmounts(List<(DateTime Date, decimal Amount)> leads)
        {
            var grouped = leads
                .GroupBy(l => new { l.Date.Year, l.Date.Month })
                .Select(g => new {
                    label  = $"{System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(g.Key.Month)} {g.Key.Year}",
                    count  = g.Count(),
                    amount = g.Sum(l => l.Amount),
                    year   = g.Key.Year,
                    month  = g.Key.Month
                })
                .OrderBy(x => x.year).ThenBy(x => x.month)
                .ToList();

            return new {
                labels  = grouped.Select(x => x.label).ToArray(),
                data    = grouped.Select(x => x.count).ToArray(),
                amounts = grouped.Select(x => x.amount).ToArray()
            };
        }

        private object GroupByQuarterWithAmounts(List<(DateTime Date, decimal Amount)> leads)
        {
            var grouped = leads
                .GroupBy(l => new { l.Date.Year, Quarter = (l.Date.Month - 1) / 3 + 1 })
                .Select(g => new {
                    label   = $"Q{g.Key.Quarter} {g.Key.Year}",
                    count   = g.Count(),
                    amount  = g.Sum(l => l.Amount),
                    year    = g.Key.Year,
                    quarter = g.Key.Quarter
                })
                .OrderBy(x => x.year).ThenBy(x => x.quarter)
                .ToList();

            return new {
                labels  = grouped.Select(x => x.label).ToArray(),
                data    = grouped.Select(x => x.count).ToArray(),
                amounts = grouped.Select(x => x.amount).ToArray()
            };
        }

        private object GroupByYearWithAmounts(List<(DateTime Date, decimal Amount)> leads)
        {
            var grouped = leads
                .GroupBy(l => l.Date.Year)
                .Select(g => new {
                    label  = g.Key.ToString(),
                    count  = g.Count(),
                    amount = g.Sum(l => l.Amount),
                    year   = g.Key
                })
                .OrderBy(x => x.year)
                .ToList();

            return new {
                labels  = grouped.Select(x => x.label).ToArray(),
                data    = grouped.Select(x => x.count).ToArray(),
                amounts = grouped.Select(x => x.amount).ToArray()
            };
        }

        private object GroupByCustomRangesWithAmounts(List<(DateTime Date, decimal Amount)> leads, string customRangesJson)
        {
            var labels  = new List<string>();
            var counts  = new List<int>();
            var amounts = new List<decimal>();

            try
            {
                var ranges = DeserializeCustomRanges(customRangesJson);
                if (ranges == null || !ranges.Any())
                    return new { labels = labels.ToArray(), data = counts.ToArray(), amounts = amounts.ToArray() };

                foreach (var range in ranges)
                {
                    if (!DateTime.TryParse(range.Start, out var rs) ||
                        !DateTime.TryParse(range.End, out var re)) continue;

                    var inRange = leads.Where(l => l.Date.Date >= rs.Date && l.Date.Date <= re.Date).ToList();
                    labels.Add(rs == re
                        ? rs.ToString("dd MMM yyyy")
                        : $"{rs:dd MMM yyyy} – {re:dd MMM yyyy}");
                    counts.Add(inRange.Count);
                    amounts.Add(inRange.Sum(l => l.Amount));
                }
            }
            catch { /* swallow parse errors */ }

            return new { labels = labels.ToArray(), data = counts.ToArray(), amounts = amounts.ToArray() };
        }

        // API: GET /Dashboard/GetSDRPreScanLeads
        [HttpGet]
        public async Task<IActionResult> GetSDRPreScanLeads()
        {
            try
            {
                var userName = User.Identity?.Name;
                if (string.IsNullOrEmpty(userName))
                {
                    return Json(new { success = false, message = "User not authenticated" });
                }

                // Get PreScanLeads assigned to this SDR
                var assignedPreScanLeads = await _context.PreScanLeadAssignments
                    .Where(a => !a.IsDeleted && a.AssignedToUser.FullName == userName)
                    .Include(a => a.PreScanLead)
                    .ThenInclude(p => p.Campaign)
                    .Include(a => a.AssignedToUser)
                    .Select(a => new
                    {
                        id = a.PreScanLead.Id,
                        no = a.PreScanLead.Id.ToString().Substring(0, 8),
                        campaignId = a.PreScanLead.CampaignId,
                        campaignName = a.PreScanLead.Campaign.CampaignName,
                        companyName = a.PreScanLead.CompanyName,
                        productName = a.PreScanLead.ProductName,
                        productCode = a.PreScanLead.ProductCode,
                        contactPerson = a.PreScanLead.ContactPerson,
                        designation = a.PreScanLead.Designation,
                        email = a.PreScanLead.Email,
                        phone = a.PreScanLead.Phone,
                        employee = a.PreScanLead.Employee,
                        leadSource = a.PreScanLead.LeadSource,
                        demonstration = a.PreScanLead.Demonstration,
                        zone = a.PreScanLead.Zone,
                        area = a.PreScanLead.Area,
                        query = a.PreScanLead.Query,
                        startDate = a.PreScanLead.StartDate,
                        endDate = a.PreScanLead.EndDate,
                        extraData = a.PreScanLead.ExtraData,
                        remarks = a.PreScanLead.Remarks,
                        dateAdded = a.PreScanLead.DateAdded,
                        isConverted = a.PreScanLead.IsConverted,
                        assignedToUserId = a.AssignedToUserId,
                        assignedToUserName = a.AssignedToUser.FullName,
                        assignedAt = a.SharedAt
                    })
                    .ToListAsync();

                return Json(new { success = true, data = assignedPreScanLeads });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving assigned PreScan leads", error = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> DebugLeadStatuses()
        {
            try
            {
                var leadStatusData = await _context.Leads
                    .Where(l => !l.IsDeleted && l.StartDate.HasValue)
                    .Take(20) // Just get first 20 for debugging
                    .Select(l => new {
                        l.Id,
                        l.CompanyName,
                        l.LeadStatus,
                        l.StartDate,
                        LeadStatusString = l.LeadStatus.HasValue ? l.LeadStatus.ToString() : "NULL"
                    })
                    .ToListAsync();

                var statusCounts = await _context.Leads
                    .Where(l => !l.IsDeleted && l.StartDate.HasValue)
                    .GroupBy(l => l.LeadStatus)
                    .Select(g => new {
                        Status = g.Key.HasValue ? g.Key.ToString() : "NULL",
                        Count = g.Count()
                    })
                    .ToListAsync();

                return Json(new { 
                    sampleLeads = leadStatusData,
                    statusCounts = statusCounts
                });
            }
            catch (Exception ex)
            {
                return Json(new { error = ex.Message });
            }
        }

        // SDR-specific API methods - filtered by assigned user
        
        [HttpGet]
        public async Task<IActionResult> GetSDRLeadStats(string period = "monthly", DateTime? startDate = null, DateTime? endDate = null, string? zone = null, string? area = null, string? leadStatus = null, string? customRanges = null, string dateType = "start")
        {
            try
            {
                var userName = User.Identity?.Name;
                if (string.IsNullOrEmpty(userName))
                {
                    return Json(new { labels = new List<string>(), data = new List<int>() });
                }

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var query = _context.Leads
                    .Where(l => !l.IsDeleted && l.LeadAssigned == userName && (companyId == null || l.CompanyId == companyId));

                if (!string.IsNullOrEmpty(zone)) query = query.Where(l => l.Zone == zone);
                if (!string.IsNullOrEmpty(area)) query = query.Where(l => l.Area == area);

                // Handle custom ranges
                List<DateRangeDto>? ranges = null;
                if (!string.IsNullOrEmpty(customRanges))
                {
                    try
                    {
                        ranges = DeserializeCustomRanges(customRanges);
                    }
                    catch { }
                }

                if (!string.IsNullOrEmpty(leadStatus))
                {
                    query = query.Include(l => l.Pipeline);
                    var leadsWithStages = await query.Select(l => new
                    {
                        Lead = l,
                        StageName = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                            ? (l.CurrentStage >= 0 && l.CurrentStage < l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length
                                ? l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries)[l.CurrentStage].Trim()
                                : "")
                            : "",
                        IsClosedStage = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                            && l.CurrentStage == l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length - 1
                    }).ToListAsync();

                    var filteredLeads = leadsWithStages.Where(l =>
                    {
                        var stageName = l.StageName;
                        var fullStageName = stageName;
                        if (l.IsClosedStage && l.Lead.IsClosed == true && !string.IsNullOrEmpty(l.Lead.ClosedStatus))
                        {
                            fullStageName = $"{stageName} ({l.Lead.ClosedStatus})";
                        }
                        return !string.IsNullOrEmpty(fullStageName) && fullStageName.Equals(leadStatus, StringComparison.OrdinalIgnoreCase);
                    }).ToList();

                    // Extract (date, amount) tuples using dateType — needed for WithAmounts grouping
                    var leadData = filteredLeads
                        .Select(l => new
                        {
                            Date = dateType == "created" ? l.Lead.DateAdded : (dateType == "end" ? l.Lead.EndDate : l.Lead.StartDate),
                            Amount = l.Lead.Amount ?? 0m
                        })
                        .Where(l => l.Date.HasValue)
                        .Select(l => (Date: l.Date!.Value, Amount: l.Amount))
                        .ToList();

                    // Apply custom date ranges filter if provided
                    if (ranges != null && ranges.Any())
                    {
                        leadData = leadData.Where(l =>
                            ranges.Any(range =>
                            {
                                if (DateTime.TryParse(range.Start, out var rangeStart) &&
                                    DateTime.TryParse(range.End, out var rangeEnd))
                                {
                                    return l.Date.Date >= rangeStart.Date && l.Date.Date <= rangeEnd.Date;
                                }
                                return false;
                            })
                        ).ToList();
                    }
                    else if (startDate.HasValue && endDate.HasValue)
                    {
                        leadData = leadData.Where(l => l.Date >= startDate && l.Date <= endDate).ToList();
                    }

                    var groupedData = period.ToLower() switch
                    {
                        "weekly"    => GroupByWeekWithAmounts(leadData),
                        "monthly"   => GroupByMonthWithAmounts(leadData),
                        "quarterly" => GroupByQuarterWithAmounts(leadData),
                        "yearly"    => GroupByYearWithAmounts(leadData),
                        "none" when !string.IsNullOrEmpty(customRanges) => GroupByCustomRangesWithAmounts(leadData, customRanges),
                        _           => GroupByMonthWithAmounts(leadData)
                    };
                    return Json(groupedData);
                }
                else
                {
                    // Materialize leads as (date, amount) tuples using dateType
                    var rawData = await query
                        .Select(l => new { DateAdded = l.DateAdded, StartDate = l.StartDate, EndDate = l.EndDate, Amount = l.Amount ?? 0m })
                        .ToListAsync();

                    var leadData = rawData
                        .Select(l => new
                        {
                            Date = dateType == "created" ? l.DateAdded : (dateType == "end" ? l.EndDate : l.StartDate),
                            Amount = l.Amount
                        })
                        .Where(l => l.Date.HasValue)
                        .Select(l => (Date: l.Date!.Value, Amount: l.Amount))
                        .ToList();

                    // Apply custom date ranges filter if provided
                    if (ranges != null && ranges.Any())
                    {
                        leadData = leadData.Where(l =>
                            ranges.Any(range =>
                            {
                                if (DateTime.TryParse(range.Start, out var rangeStart) &&
                                    DateTime.TryParse(range.End, out var rangeEnd))
                                {
                                    return l.Date.Date >= rangeStart.Date && l.Date.Date <= rangeEnd.Date;
                                }
                                return false;
                            })
                        ).ToList();
                    }
                    else if (startDate.HasValue && endDate.HasValue)
                    {
                        leadData = leadData.Where(l => l.Date >= startDate && l.Date <= endDate).ToList();
                    }

                    var groupedData = period.ToLower() switch
                    {
                        "weekly"    => GroupByWeekWithAmounts(leadData),
                        "monthly"   => GroupByMonthWithAmounts(leadData),
                        "quarterly" => GroupByQuarterWithAmounts(leadData),
                        "yearly"    => GroupByYearWithAmounts(leadData),
                        "none" when !string.IsNullOrEmpty(customRanges) => GroupByCustomRangesWithAmounts(leadData, customRanges),
                        _           => GroupByMonthWithAmounts(leadData)
                    };
                    return Json(groupedData);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetSDRLeadStats: {ex.Message}");
                return StatusCode(500, new { message = "Error retrieving lead stats", error = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetSDRAmountStats(string period = "monthly", DateTime? startDate = null, DateTime? endDate = null, string? zone = null, string? area = null, string? customRanges = null, string? leadStatus = null, string dateType = "start")
        {
            try
            {
                var userName = User.Identity?.Name;
                if (string.IsNullOrEmpty(userName))
                {
                    return Json(new { labels = new List<string>(), amounts = new List<decimal>(), leadCounts = new List<int>() });
                }

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var query = _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.LeadAssigned == userName && (companyId == null || l.CompanyId == companyId));

                if (!string.IsNullOrEmpty(zone)) query = query.Where(l => l.Zone == zone);
                if (!string.IsNullOrEmpty(area)) query = query.Where(l => l.Area == area);

                // Handle custom ranges
                List<DateRangeDto>? ranges = null;
                if (!string.IsNullOrEmpty(customRanges))
                {
                    try
                    {
                        ranges = DeserializeCustomRanges(customRanges);
                    }
                    catch { }
                }

                var leadsWithStages = await query.Select(l => new
                {
                    Lead = l,
                    StageName = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                        ? (l.CurrentStage >= 0 && l.CurrentStage < l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length
                            ? l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries)[l.CurrentStage].Trim()
                            : "")
                        : "",
                    IsClosedStage = l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage)
                        && l.CurrentStage == l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries).Length - 1
                }).ToListAsync();

                // // Filter by lead status: if a specific status is selected use it, otherwise default to Closed(Win)
                // var closedWinLeads = leadsWithStages.Where(l =>
                // {
                //     var stageName = l.StageName;
                //     var fullStageName = stageName;
                //     if (l.IsClosedStage && l.Lead.IsClosed == true && !string.IsNullOrEmpty(l.Lead.ClosedStatus))
                //     {
                //         fullStageName = $"{stageName} ({l.Lead.ClosedStatus})";
                //     }
                //     if (!string.IsNullOrEmpty(leadStatus))
                //     {
                //         return string.Equals(fullStageName, leadStatus, StringComparison.OrdinalIgnoreCase);
                //     }
                //     return !string.IsNullOrEmpty(fullStageName) &&
                //            (fullStageName.Contains("Closed", StringComparison.OrdinalIgnoreCase) &&
                //             fullStageName.Contains("Win", StringComparison.OrdinalIgnoreCase));
                // }).ToList();
                // Filter by lead status: if a specific status is selected use it, otherwise show ALL leads
                var closedWinLeads = leadsWithStages.Where(l =>
                {
                    var stageName = l.StageName;
                    var fullStageName = stageName;
                    if (l.IsClosedStage && l.Lead.IsClosed == true && !string.IsNullOrEmpty(l.Lead.ClosedStatus))
                    {
                        fullStageName = $"{stageName} ({l.Lead.ClosedStatus})";
                    }
                    if (!string.IsNullOrEmpty(leadStatus))
                    {
                        return string.Equals(fullStageName, leadStatus, StringComparison.OrdinalIgnoreCase);
                    }
                    return true; // No status filter: include ALL leads
                }).ToList();

                // Extract dates using dateType
                var leadData = closedWinLeads
                    .Select(l => new
                    {
                        Date = dateType == "created" ? l.Lead.DateAdded : (dateType == "end" ? l.Lead.EndDate : l.Lead.StartDate),
                        Amount = l.Lead.Amount ?? 0,
                        LeadId = l.Lead.Id
                    })
                    .Where(l => l.Date.HasValue)
                    .Select(l => new
                    {
                        Date = l.Date!.Value,
                        l.Amount,
                        l.LeadId
                    })
                    .ToList();

                // Apply custom date ranges filter if provided
                if (ranges != null && ranges.Any())
                {
                    leadData = leadData.Where(l => 
                        ranges.Any(range => 
                        {
                            if (DateTime.TryParse(range.Start, out var rangeStart) && 
                                DateTime.TryParse(range.End, out var rangeEnd))
                            {
                                return l.Date.Date >= rangeStart.Date && l.Date.Date <= rangeEnd.Date;
                            }
                            return false;
                        })
                    ).ToList();
                }
                else if (startDate.HasValue && endDate.HasValue)
                {
                    leadData = leadData.Where(l => l.Date >= startDate && l.Date <= endDate).ToList();
                }

                // Group data by period
                var labels = new List<string>();
                var amounts = new List<decimal>();
                var leadCounts = new List<int>();

                switch (period.ToLower())
                {
                    case "none" when !string.IsNullOrEmpty(customRanges):
                        var noneResult = (dynamic)GroupByCustomRangesAmount(
                            leadData.Select(l => (l.Date, l.Amount)).ToList(), customRanges);
                        foreach (var lbl in noneResult.labels) labels.Add((string)lbl);
                        foreach (var amt in noneResult.amounts) amounts.Add((decimal)amt);
                        foreach (var cnt in noneResult.leadCounts) leadCounts.Add((int)cnt);
                        break;

                    case "weekly":
                        var weeklyGroups = leadData
                            .GroupBy(l => new { Year = l.Date.Year, Week = System.Globalization.CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(l.Date, System.Globalization.CalendarWeekRule.FirstDay, DayOfWeek.Saturday) })
                            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Week)
                            .ToList();
                        foreach (var group in weeklyGroups)
                        {
                            var firstDay = group.Min(l => l.Date);
                            var lastDay = group.Max(l => l.Date);
                            labels.Add($"{firstDay:dd MMM} - {lastDay:dd MMM}");
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                        }
                        break;

                    case "monthly":
                        var monthlyGroups = leadData
                            .GroupBy(l => new { l.Date.Year, l.Date.Month })
                            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                            .ToList();
                        foreach (var group in monthlyGroups)
                        {
                            labels.Add($"{new DateTime(group.Key.Year, group.Key.Month, 1):MMM yyyy}");
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                        }
                        break;

                    case "quarterly":
                        var quarterlyGroups = leadData
                            .GroupBy(l => new { l.Date.Year, Quarter = (l.Date.Month - 1) / 3 + 1 })
                            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Quarter)
                            .ToList();
                        foreach (var group in quarterlyGroups)
                        {
                            labels.Add($"Q{group.Key.Quarter} {group.Key.Year}");
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                        }
                        break;

                    case "yearly":
                        var yearlyGroups = leadData
                            .GroupBy(l => l.Date.Year)
                            .OrderBy(g => g.Key)
                            .ToList();
                        foreach (var group in yearlyGroups)
                        {
                            labels.Add(group.Key.ToString());
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                        }
                        break;

                    default:
                        // Default to monthly
                        var defaultGroups = leadData
                            .GroupBy(l => new { l.Date.Year, l.Date.Month })
                            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                            .ToList();
                        foreach (var group in defaultGroups)
                        {
                            labels.Add($"{new DateTime(group.Key.Year, group.Key.Month, 1):MMM yyyy}");
                            amounts.Add(group.Sum(l => l.Amount));
                            leadCounts.Add(group.Count());
                        }
                        break;
                }

                return Json(new { labels, amounts, leadCounts });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetSDRAmountStats: {ex.Message}");
                return StatusCode(500, new { message = "Error retrieving amount stats", error = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetSDRZonesAndAreas()
        {
            try
            {
                var userName = User.Identity?.Name;
                if (string.IsNullOrEmpty(userName))
                {
                    return Json(new { zones = new List<string>() });
                }

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var zones = await _context.Leads
                    .Where(l => !l.IsDeleted && l.LeadAssigned == userName && !string.IsNullOrEmpty(l.Zone) && (companyId == null || l.CompanyId == companyId))
                    .Select(l => l.Zone!)
                    .Distinct()
                    .OrderBy(z => z)
                    .ToListAsync();

                return Json(new { zones });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving zones", error = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetSDRAreasByZone(string zone)
        {
            try
            {
                var userName = User.Identity?.Name;
                if (string.IsNullOrEmpty(userName))
                {
                    return Json(new { areas = new List<string>() });
                }

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var areas = await _context.Leads
                    .Where(l => !l.IsDeleted && l.LeadAssigned == userName && l.Zone == zone && !string.IsNullOrEmpty(l.Area) && (companyId == null || l.CompanyId == companyId))
                    .Select(l => l.Area!)
                    .Distinct()
                    .OrderBy(a => a)
                    .ToListAsync();

                return Json(new { areas });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving areas", error = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetSDRAvailableLeadStatuses()
        {
            try
            {
                var userName = User.Identity?.Name;
                if (string.IsNullOrEmpty(userName))
                {
                    return Json(new { statuses = new List<string>() });
                }

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var leads = await _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.LeadAssigned == userName && (companyId == null || l.CompanyId == companyId))
                    .ToListAsync();

                var statuses = leads
                    .Select(l =>
                    {
                        if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                        {
                            var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                            if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                            {
                                var stageName = stages[l.CurrentStage].Trim();
                                var isClosedStage = l.CurrentStage == stages.Length - 1;
                                if (isClosedStage && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus))
                                {
                                    return $"{stageName} ({l.ClosedStatus})";
                                }
                                return stageName;
                            }
                        }
                        return "";
                    })
                    .Where(s => !string.IsNullOrEmpty(s))
                    .Distinct()
                    .OrderBy(s => s)
                    .ToList();

                return Json(new { statuses });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving lead statuses", error = ex.Message });
            }
        }

        // Helper method to clear dashboard cache (call this when leads are updated)
        private void ClearDashboardCache()
        {
            // Get all cache keys that start with "FilteredLeads_"
            // Note: In production, consider using a more sophisticated cache key tracking mechanism
            // For now, you can call this method from Lead update/create/delete actions
        }

        // API: GET /Dashboard/GetLeadActivitySummary - Returns leads ranked by total activity count
        [HttpGet]
        public async Task<IActionResult> GetLeadActivitySummary(string? employeeId = null)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var meetingsQuery = _context.Meetings.Where(m => !m.IsDeleted && (companyId == null || m.CompanyId == companyId));
                var callsQuery = _context.Calls.Where(c => !c.IsDeleted && (companyId == null || c.CompanyId == companyId));
                var tasksQuery = _context.Tasks.Where(t => !t.IsDeleted && (companyId == null || t.CompanyId == companyId));
                var locationsQuery = _context.Locations.Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId));
                var emailsQuery = _context.EmailActivities.Where(e => !e.IsDeleted && (companyId == null || e.CompanyId == companyId));

                if (!string.IsNullOrEmpty(employeeId))
                {
                    meetingsQuery = meetingsQuery.Where(m => m.CreatedByUserId == employeeId || m.UpdatedByUserId == employeeId);
                    callsQuery = callsQuery.Where(c => c.CreatedByUserId == employeeId || c.UpdatedByUserId == employeeId);
                    tasksQuery = tasksQuery.Where(t => t.CreatedByUserId == employeeId || t.UpdatedByUserId == employeeId);
                    locationsQuery = locationsQuery.Where(l => l.CreatedByUserId == employeeId || l.UpdatedByUserId == employeeId);
                    emailsQuery = emailsQuery.Where(e => e.CreatedByUserId == employeeId || e.UpdatedByUserId == employeeId);
                }

                var meetingCounts = await meetingsQuery.GroupBy(m => m.LeadId).Select(g => new { LeadId = g.Key, Count = g.Count() }).ToListAsync();
                var callCounts = await callsQuery.GroupBy(c => c.LeadId).Select(g => new { LeadId = g.Key, Count = g.Count() }).ToListAsync();
                var taskCounts = await tasksQuery.GroupBy(t => t.LeadId).Select(g => new { LeadId = g.Key, Count = g.Count() }).ToListAsync();
                var locationCounts = await locationsQuery.GroupBy(l => l.LeadId).Select(g => new { LeadId = g.Key, Count = g.Count() }).ToListAsync();
                var emailCounts = await emailsQuery.GroupBy(e => e.LeadId).Select(g => new { LeadId = g.Key, Count = g.Count() }).ToListAsync();

                var leadIds = meetingCounts.Select(x => x.LeadId)
                    .Concat(callCounts.Select(x => x.LeadId))
                    .Concat(taskCounts.Select(x => x.LeadId))
                    .Concat(locationCounts.Select(x => x.LeadId))
                    .Concat(emailCounts.Select(x => x.LeadId))
                    .Distinct().ToList();

                var leads = await _context.Leads.AsNoTracking()
                    .Where(l => leadIds.Contains(l.Id))
                    .Select(l => new { l.Id, l.LeadNumber, l.CompanyName })
                    .ToListAsync();

                var summary = leads.Select(l =>
                {
                    var meetings = meetingCounts.FirstOrDefault(x => x.LeadId == l.Id)?.Count ?? 0;
                    var calls = callCounts.FirstOrDefault(x => x.LeadId == l.Id)?.Count ?? 0;
                    var tasks = taskCounts.FirstOrDefault(x => x.LeadId == l.Id)?.Count ?? 0;
                    var locations = locationCounts.FirstOrDefault(x => x.LeadId == l.Id)?.Count ?? 0;
                    var emails = emailCounts.FirstOrDefault(x => x.LeadId == l.Id)?.Count ?? 0;
                    var total = meetings + calls + tasks + locations + emails;

                    return new
                    {
                        leadId = l.Id,
                        leadNumber = l.LeadNumber ?? "N/A",
                        companyName = l.CompanyName ?? "N/A",
                        meetings,
                        calls,
                        tasks,
                        siteVisits = locations,
                        emails,
                        total
                    };
                })
                .OrderByDescending(x => x.total)
                .Take(100)
                .ToList();

                return Json(new { success = true, data = summary });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // API: GET /Dashboard/GetLeadContactPersonActivities?leadId=xxx - Returns activity breakdown by contact person for a lead
        [HttpGet]
        public async Task<IActionResult> GetLeadContactPersonActivities(Guid leadId)
        {
            try
            {
                var lead = await _context.Leads.AsNoTracking().FirstOrDefaultAsync(l => l.Id == leadId);
                if (lead == null)
                    return Json(new { success = false, message = "Lead not found" });

                // Gather all activities for this lead with their contact person info
                var meetings = await _context.Meetings.AsNoTracking()
                    .Where(m => !m.IsDeleted && m.LeadId == leadId)
                    .Select(m => new { Type = "Meeting", m.ContactPersonId, m.ContactPersonName, Subject = m.Subject, Date = (DateTime?)m.MeetingDate })
                    .ToListAsync();

                var calls = await _context.Calls.AsNoTracking()
                    .Where(c => !c.IsDeleted && c.LeadId == leadId)
                    .Select(c => new { Type = "Call", c.ContactPersonId, c.ContactPersonName, Subject = c.Subject, Date = (DateTime?)c.CallDate })
                    .ToListAsync();

                var tasks = await _context.Tasks.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.LeadId == leadId)
                    .Select(t => new { Type = "Task", t.ContactPersonId, t.ContactPersonName, Subject = t.Subject ?? t.TaskName, Date = t.StartDate ?? t.DateAdded })
                    .ToListAsync();

                var locations = await _context.Locations.AsNoTracking()
                    .Where(l => !l.IsDeleted && l.LeadId == leadId)
                    .Select(l => new { Type = "Site Visit", l.ContactPersonId, l.ContactPersonName, Subject = l.LocationName, Date = l.StartDate ?? l.DateAdded })
                    .ToListAsync();

                // Collect all ContactPersonIds that need name resolution
                var allRawActivities = meetings.Select(a => new { a.Type, a.ContactPersonId, a.ContactPersonName, a.Subject, a.Date })
                    .Concat(calls.Select(a => new { a.Type, a.ContactPersonId, a.ContactPersonName, a.Subject, a.Date }))
                    .Concat(tasks.Select(a => new { a.Type, a.ContactPersonId, a.ContactPersonName, a.Subject, Date = (DateTime?)a.Date }))
                    .Concat(locations.Select(a => new { a.Type, a.ContactPersonId, a.ContactPersonName, a.Subject, Date = (DateTime?)a.Date }))
                    .ToList();

                // Look up missing contact person names from ContactPersons table
                var missingNameIds = allRawActivities
                    .Where(a => string.IsNullOrEmpty(a.ContactPersonName) && a.ContactPersonId.HasValue)
                    .Select(a => a.ContactPersonId!.Value)
                    .Distinct()
                    .ToList();

                var contactPersonLookup = new Dictionary<Guid, string>();
                if (missingNameIds.Any())
                {
                    contactPersonLookup = await _context.ContactPersons
                        .AsNoTracking()
                        .Where(cp => missingNameIds.Contains(cp.Id))
                        .ToDictionaryAsync(cp => cp.Id, cp => cp.Name ?? "Unknown");
                }

                // Resolve names: use ContactPersonName, then lookup, then "General"
                var allActivities = allRawActivities.Select(a =>
                {
                    var name = a.ContactPersonName;
                    if (string.IsNullOrEmpty(name) && a.ContactPersonId.HasValue)
                        contactPersonLookup.TryGetValue(a.ContactPersonId.Value, out name);
                    if (string.IsNullOrEmpty(name))
                        name = "General";
                    return new { a.Type, ContactPersonName = name, a.Subject, a.Date };
                }).ToList();

                // Group by contact person
                var grouped = allActivities
                    .GroupBy(a => a.ContactPersonName)
                    .Select(g => new
                    {
                        contactPerson = g.Key,
                        total = g.Count(),
                        meetings = g.Count(a => a.Type == "Meeting"),
                        calls = g.Count(a => a.Type == "Call"),
                        tasks = g.Count(a => a.Type == "Task"),
                        siteVisits = g.Count(a => a.Type == "Site Visit"),
                        activities = g.OrderByDescending(a => a.Date).Take(5).Select(a => new
                        {
                            type = a.Type,
                            subject = a.Subject ?? "N/A",
                            date = a.Date
                        }).ToList()
                    })
                    .OrderByDescending(g => g.total)
                    .ToList();

                return Json(new
                {
                    success = true,
                    leadNumber = lead.LeadNumber ?? "N/A",
                    companyName = lead.CompanyName ?? "N/A",
                    data = grouped
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
        [HttpGet]
                public async Task<IActionResult> GetUserActivities(string? userId = null, string type = "all", string dateFilter = "all")
                {
                    try
                    {
                        // Get current user's CompanyId from claims
                        var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                        if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                        {
                            return Json(new { success = false, message = "Company not found" });
                        }

                        // If userId is not provided, use current user
                        var targetUserId = userId ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

                        if (string.IsNullOrEmpty(targetUserId))
                        {
                            return Json(new { success = false, message = "User not found" });
                        }

                        var activities = new List<object>();
                        var today = DateTime.UtcNow.Date;
                        var startDate = DateTime.MinValue;
                        var endDate = DateTime.MaxValue;

                        if (!string.IsNullOrEmpty(dateFilter))
                        {
                            dateFilter = dateFilter.ToLower();
                            if (dateFilter == "tomorrow")
                            {
                                startDate = today.AddDays(1);
                                endDate = today.AddDays(1).AddSeconds(86399);
                            }
                            else if (dateFilter == "weekly")
                            {
                                startDate = today.AddDays(-(int)today.DayOfWeek);
                                endDate = startDate.AddDays(7).AddSeconds(-1);
                            }
                            else if (dateFilter == "monthly")
                            {
                                startDate = new DateTime(today.Year, today.Month, 1);
                                endDate = startDate.AddMonths(1).AddSeconds(-1);
                            }
                            else if (dateFilter == "quarterly")
                            {
                                int currentQuarter = (today.Month - 1) / 3 + 1;
                                startDate = new DateTime(today.Year, (currentQuarter - 1) * 3 + 1, 1);
                                endDate = startDate.AddMonths(3).AddSeconds(-1);
                            }
                            else if (dateFilter == "all")
                            {
                                // keep min/max
                            }
                            else if (dateFilter == "today")
                            {
                                startDate = today;
                                endDate = today.AddDays(1).AddSeconds(-1);
                            }
                        }

                        type = type?.ToLower() ?? "all";

                        // Get meetings created by this user for leads in the current company
                        if (type == "all" || type == "meeting" || type == "call")
                        {
                            var meetings = await _context.Meetings
                                .Include(m => m.Tags)
                                .Where(m => m.CreatedByUserId == targetUserId && !m.IsDeleted && m.MeetingDate >= startDate && m.MeetingDate <= endDate)
                                .OrderByDescending(m => m.MeetingDate)
                                .Take(100)
                                .ToListAsync();

                            // Filter meetings by company through their associated leads
                            var companyLeadIds = await _context.Leads
                                .Where(l => l.CompanyId == companyId && !l.IsDeleted)
                                .Select(l => l.Id)
                                .ToListAsync();

                            meetings = meetings.Where(m => companyLeadIds.Contains(m.LeadId)).ToList();

                            foreach (var m in meetings)
                            {
                                var lead = await _context.Leads.FindAsync(m.LeadId);
                                var nextActions = m.Tags?.Select(t => t.Name).ToList() ?? new List<string>();
                                string? mUpdaterName = null;
                                if (!string.IsNullOrEmpty(m.UpdatedByUserId) && Guid.TryParse(m.UpdatedByUserId, out var mUid))
                                    mUpdaterName = (await _context.Users.FindAsync(mUid))?.FullName;
                                var mCommentCount = await _context.ActivityComments.CountAsync(c => c.ActivityId == m.Id && c.ActivityType == "Meeting" && !c.IsDeleted);

                                activities.Add(new
                                {
                                    activityId = m.Id,
                                    activityType = "Meeting",
                                    type = "Meeting",
                                    leadId = m.LeadId,
                                    leadNumber = lead?.LeadNumber ?? "N/A",
                                    companyName = lead?.CompanyName ?? "N/A",
                                    subject = m.Subject,
                                    description = m.Comments,
                                    startDate = m.MeetingDate,
                                    endDate = m.MeetingDate,
                                    reminderTime = m.ReminderTime,
                                    isReminderSet = m.IsReminderSet,
                                    nextActions = nextActions,
                                    tags = m.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                                    color = "green",
                                    dateUpdated = m.DateUpdated.HasValue ? DateTime.SpecifyKind(m.DateUpdated.Value, DateTimeKind.Utc).ToString("o") : null,
                                    updatedByName = mUpdaterName,
                                    commentCount = mCommentCount,
                                    stageName = m.StageName
                                });
                            }
                        }

                        // Get tasks created by this user for leads in the current company
                        if (type == "all" || type == "new task" || type == "task")
                        {
                            var tasks = await _context.Tasks
                                .Include(t => t.Tags)
                                .Where(t => t.CreatedByUserId == targetUserId && !t.IsDeleted)
                                .OrderByDescending(t => t.StartDate ?? t.DateAdded)
                                .Take(100)
                                .ToListAsync();

                            // Filter tasks by company through their associated leads
                            var companyLeadIds = await _context.Leads
                                .Where(l => l.CompanyId == companyId && !l.IsDeleted)
                                .Select(l => l.Id)
                                .ToListAsync();

                            tasks = tasks.Where(t => companyLeadIds.Contains(t.LeadId)).ToList();

                            foreach (var t in tasks)
                            {
                                var lead = await _context.Leads.FindAsync(t.LeadId);
                                var nextActions = t.Tags?.Select(tag => tag.Name).ToList() ?? new List<string>();
                                string? tUpdaterName = null;
                                if (!string.IsNullOrEmpty(t.UpdatedByUserId) && Guid.TryParse(t.UpdatedByUserId, out var tUid))
                                    tUpdaterName = (await _context.Users.FindAsync(tUid))?.FullName;
                                var tCommentCount = await _context.ActivityComments.CountAsync(c => c.ActivityId == t.Id && c.ActivityType == "Task" && !c.IsDeleted);

                                activities.Add(new
                                {
                                    activityId = t.Id,
                                    activityType = "Task",
                                    type = "Task",
                                    leadId = t.LeadId,
                                    leadNumber = lead?.LeadNumber ?? "N/A",
                                    companyName = lead?.CompanyName ?? "N/A",
                                    subject = t.Subject ?? t.TaskName ?? "Task",
                                    description = t.Description,
                                    startDate = t.StartDate ?? t.DateAdded,
                                    endDate = t.EndDate ?? (t.StartDate ?? t.DateAdded),
                                    reminderTime = t.ReminderTime,
                                    isReminderSet = t.IsReminderSet,
                                    nextActions = nextActions,
                                    tags = t.Tags?.Select(tag => tag.Name).ToList() ?? new List<string>(),
                                    color = "purple",
                                    dateUpdated = t.DateUpdated.HasValue ? DateTime.SpecifyKind(t.DateUpdated.Value, DateTimeKind.Utc).ToString("o") : null,
                                    updatedByName = tUpdaterName,
                                    commentCount = tCommentCount,
                                    stageName = t.StageName
                                });
                            }
                        }

                        // Get locations created by this user for leads in the current company
                        if (type == "all" || type == "location")
                        {
                            var locations = await _context.Locations
                                .Include(l => l.Tags)
                                .Where(l => l.CreatedByUserId == targetUserId && !l.IsDeleted && ((l.StartDate != null && l.StartDate >= startDate && l.StartDate <= endDate) || (l.StartDate == null && l.DateAdded >= startDate && l.DateAdded <= endDate)))
                                .OrderByDescending(l => l.StartDate ?? l.DateAdded)
                                .Take(100)
                                .ToListAsync();

                            // Filter locations by company through their associated leads
                            var companyLeadIds = await _context.Leads
                                .Where(l => l.CompanyId == companyId && !l.IsDeleted)
                                .Select(l => l.Id)
                                .ToListAsync();

                            locations = locations.Where(loc => companyLeadIds.Contains(loc.LeadId)).ToList();

                            foreach (var loc in locations)
                            {
                                var lead = await _context.Leads.FindAsync(loc.LeadId);
                                var nextActions = loc.Tags?.Select(t => t.Name).ToList() ?? new List<string>();
                                string? lUpdaterName = null;
                                if (!string.IsNullOrEmpty(loc.UpdatedByUserId) && Guid.TryParse(loc.UpdatedByUserId, out var lUid))
                                    lUpdaterName = (await _context.Users.FindAsync(lUid))?.FullName;
                                var lCommentCount = await _context.ActivityComments.CountAsync(c => c.ActivityId == loc.Id && c.ActivityType == "Location" && !c.IsDeleted);

                                activities.Add(new
                                {
                                    activityId = loc.Id,
                                    activityType = "Location",
                                    type = "Site Visit",
                                    leadId = loc.LeadId,
                                    leadNumber = lead?.LeadNumber ?? "N/A",
                                    companyName = lead?.CompanyName ?? "N/A",
                                    subject = loc.LocationName,
                                    description = loc.Description,
                                    startDate = loc.StartDate ?? loc.DateAdded,
                                    endDate = loc.EndDate ?? (loc.StartDate ?? loc.DateAdded),
                                    reminderTime = loc.ReminderTime,
                                    isReminderSet = loc.IsReminderSet,
                                    nextActions = nextActions,
                                    tags = loc.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
                                    color = "gray",
                                    dateUpdated = loc.DateUpdated.HasValue ? DateTime.SpecifyKind(loc.DateUpdated.Value, DateTimeKind.Utc).ToString("o") : null,
                                    updatedByName = lUpdaterName,
                                    commentCount = lCommentCount,
                                    stageName = loc.StageName
                                });
                            }
                        }

                        // Get emails created by this user for leads in the current company
                        if (type == "all" || type == "email")
                        {
                            var emails = await _context.EmailActivities
                                .Where(e => e.CreatedByUserId == targetUserId && !e.IsDeleted && e.DateAdded >= startDate && e.DateAdded <= endDate)
                                .OrderByDescending(e => e.DateAdded)
                                .Take(100)
                                .ToListAsync();

                            // Filter emails by company through their associated leads
                            var companyLeadIds = await _context.Leads
                                .Where(l => l.CompanyId == companyId && !l.IsDeleted)
                                .Select(l => l.Id)
                                .ToListAsync();

                            emails = emails.Where(e => companyLeadIds.Contains(e.LeadId)).ToList();

                            foreach (var e in emails)
                            {
                                var lead = await _context.Leads.FindAsync(e.LeadId);
                                string? eUpdaterName = null;
                                if (!string.IsNullOrEmpty(e.UpdatedByUserId) && Guid.TryParse(e.UpdatedByUserId, out var eUid))
                                    eUpdaterName = (await _context.Users.FindAsync(eUid))?.FullName;
                                var eCommentCount = await _context.ActivityComments.CountAsync(c => c.ActivityId == e.Id && c.ActivityType == "Email" && !c.IsDeleted);
                                activities.Add(new
                                {
                                    activityId = e.Id,
                                    activityType = "Email",
                                    type = "Email",
                                    leadId = e.LeadId,
                                    leadNumber = lead?.LeadNumber ?? "N/A",
                                    companyName = lead?.CompanyName ?? "N/A",
                                    subject = e.Subject,
                                    description = $"To: {e.Recipients}",
                                    startDate = e.DateAdded,
                                    endDate = e.DateAdded,
                                    reminderTime = (DateTime?)null,
                                    isReminderSet = false,
                                    nextActions = new List<string>(),
                                    tags = new List<string>(),
                                    color = "orange",
                                    dateUpdated = e.DateUpdated.HasValue ? DateTime.SpecifyKind(e.DateUpdated.Value, DateTimeKind.Utc).ToString("o") : null,
                                    updatedByName = eUpdaterName,
                                    commentCount = eCommentCount,
                                    stageName = e.StageName
                                });
                            }
                        }

                        // Sort all activities by date descending
                        var sortedActivities = activities.OrderByDescending(a => ((dynamic)a).startDate).Take(50).ToList();

                        return Json(new { success = true, data = sortedActivities });
                    }
                    catch (Exception ex)
                    {
                        return Json(new { success = false, message = "Error retrieving activities", error = ex.Message });
                    }
                }

        // API: GET /Dashboard/GetSDRWeeklyActivity?days=0|7|30|-1&from=yyyy-MM-dd&to=yyyy-MM-dd
        // days=0 → today, days=7 → last 7 days, days=30 → last 30 days, days=-1 → all time
        // from/to → custom date range (takes priority over days when both provided)
        [HttpGet]
        public async Task<IActionResult> GetSDRWeeklyActivity(int days = 0, string? from = null, string? to = null)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                DateTime? since = null;
                DateTime? until = null;

                if (!string.IsNullOrEmpty(from) && DateTime.TryParse(from, out var fromDate))
                {
                    since = fromDate.Date;
                    until = !string.IsNullOrEmpty(to) && DateTime.TryParse(to, out var toDate)
                        ? toDate.Date.AddDays(1)   // inclusive end
                        : since.Value.AddDays(1);
                }
                else
                {
                    since = days switch
                    {
                        0  => DateTime.UtcNow.Date,
                        -1 => null,
                        _  => DateTime.UtcNow.AddDays(-days)
                    };
                }

                // Get all SDR users in this company
                var sdrs = await _context.Users.AsNoTracking()
                    .Where(u => !u.IsDeleted && u.Role == CRM.Core.Enums.UserRole.SDR
                        && (companyId == null || u.CompanyId == companyId))
                    .Select(u => new { u.Id, u.FullName })
                    .ToListAsync();

                var sdrIds = sdrs.Select(u => u.Id.ToString()).ToList();
                var sdrNames = sdrs.Select(u => u.FullName).ToList();

                // 1. Stage changes counts
                var stageChangesCounts = await _context.LeadStageHistories.AsNoTracking()
                    .Where(h => sdrIds.Contains(h.ChangedByUserId)
                        && (since == null || h.ChangedAt >= since)
                        && (until == null || h.ChangedAt < until)
                        && (companyId == null || h.CompanyId == companyId))
                    .GroupBy(h => h.ChangedByUserId)
                    .Select(g => new { UserId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.UserId, x => x.Count);

                // 2. Map LeadAssigned (name) to LeadIds
                var leadIdsBySdr = await _context.Leads.AsNoTracking()
                    .Where(l => !l.IsDeleted && sdrNames.Contains(l.LeadAssigned)
                        && (companyId == null || l.CompanyId == companyId))
                    .Select(l => new { l.Id, l.LeadAssigned })
                    .ToListAsync();

                var sdrToLeads = leadIdsBySdr.GroupBy(l => l.LeadAssigned)
                    .ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToList());

                var allSdrLeadIds = leadIdsBySdr.Select(l => l.Id).Distinct().ToList();

                // 3. Activities counts
                var tasksCounts = await _context.Tasks.AsNoTracking()
                    .Where(t => allSdrLeadIds.Contains(t.LeadId) && !t.IsDeleted
                        && (since == null || t.DateAdded >= since)
                        && (until == null || t.DateAdded < until))
                    .GroupBy(t => t.LeadId)
                    .Select(g => new { LeadId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.LeadId, x => x.Count);

                var meetingsCounts = await _context.Meetings.AsNoTracking()
                    .Where(m => allSdrLeadIds.Contains(m.LeadId) && !m.IsDeleted
                        && (since == null || m.DateAdded >= since)
                        && (until == null || m.DateAdded < until))
                    .GroupBy(m => m.LeadId)
                    .Select(g => new { LeadId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.LeadId, x => x.Count);

                var locationsCounts = await _context.Locations.AsNoTracking()
                    .Where(l => allSdrLeadIds.Contains(l.LeadId) && !l.IsDeleted
                        && (since == null || l.DateAdded >= since)
                        && (until == null || l.DateAdded < until))
                    .GroupBy(l => l.LeadId)
                    .Select(g => new { LeadId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.LeadId, x => x.Count);

                var emailsCounts = await _context.EmailActivities.AsNoTracking()
                    .Where(e => allSdrLeadIds.Contains(e.LeadId) && !e.IsDeleted
                        && (since == null || e.DateAdded >= since)
                        && (until == null || e.DateAdded < until))
                    .GroupBy(e => e.LeadId)
                    .Select(g => new { LeadId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.LeadId, x => x.Count);

                var result = sdrs.Select(sdr => {
                    var sdrUserId = sdr.Id.ToString();
                    var sc = stageChangesCounts.TryGetValue(sdrUserId, out var c1) ? c1 : 0;
                    
                    int ac = 0;
                    if (sdrToLeads.TryGetValue(sdr.FullName, out var leads)) {
                        foreach (var lid in leads) {
                            ac += tasksCounts.TryGetValue(lid, out var t) ? t : 0;
                            ac += meetingsCounts.TryGetValue(lid, out var m) ? m : 0;
                            ac += locationsCounts.TryGetValue(lid, out var l) ? l : 0;
                            ac += emailsCounts.TryGetValue(lid, out var e) ? e : 0;
                        }
                    }

                    return new {
                        userId = sdr.Id,
                        userName = sdr.FullName,
                        stageChanges = sc,
                        tasksAdded = ac
                    };
                }).OrderByDescending(x => x.tasksAdded + x.stageChanges).ToList();

                return Json(new { success = true, data = result });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // API: GET /Dashboard/GetSDRStageChanges?userId=...
        [HttpGet]
        public async Task<IActionResult> GetSDRStageChanges(string userId)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var since = DateTime.UtcNow.AddDays(-7);

                var histories = await _context.LeadStageHistories
                    .Include(h => h.Lead)
                    .Where(h => h.ChangedByUserId == userId
                        && h.ChangedAt >= since
                        && (companyId == null || h.CompanyId == companyId))
                    .OrderByDescending(h => h.ChangedAt)
                    .ToListAsync();

                var data = histories.Select(h => new
                {
                    leadId = h.LeadId,
                    leadNumber = h.Lead?.LeadNumber ?? "N/A",
                    companyName = h.Lead?.CompanyName ?? "N/A",
                    fromStageName = h.FromStageName,
                    toStageName = h.ToStageName,
                    changedAt = h.ChangedAt
                });

                return Json(new { success = true, data });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // API: GET /Dashboard/GetSDRTasksAdded?userId=...
        [HttpGet]
        public async Task<IActionResult> GetSDRTasksAdded(string userId)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                var since = DateTime.UtcNow.AddDays(-7);

                var sdrUser = await _context.Users.FirstOrDefaultAsync(u => u.Id.ToString() == userId);
                if (sdrUser == null)
                    return Json(new { success = false, message = "User not found" });

                var leadInfos = await _context.Leads
                    .Where(l => !l.IsDeleted && l.LeadAssigned == sdrUser.FullName
                        && (companyId == null || l.CompanyId == companyId))
                    .Select(l => new { l.Id, l.LeadNumber, l.CompanyName })
                    .ToListAsync();

                var leadIdMap = leadInfos.ToDictionary(l => l.Id, l => new { l.LeadNumber, l.CompanyName });
                var ids = leadInfos.Select(l => l.Id).ToList();

                var activities = new List<object>();

                // Tasks
                var tasks = await _context.Tasks
                    .Where(t => ids.Contains(t.LeadId) && !t.IsDeleted && t.DateAdded >= since)
                    .OrderByDescending(t => t.DateAdded)
                    .ToListAsync();
                activities.AddRange(tasks.Select(t => (object)new
                {
                    leadId = t.LeadId,
                    leadNumber = leadIdMap.ContainsKey(t.LeadId) ? leadIdMap[t.LeadId].LeadNumber : "N/A",
                    companyName = leadIdMap.ContainsKey(t.LeadId) ? leadIdMap[t.LeadId].CompanyName : "N/A",
                    subject = t.Subject ?? t.TaskName ?? "Task",
                    activityType = "Task",
                    taskType = t.Type,
                    dateAdded = t.DateAdded
                }));

                // Meetings
                var meetings = await _context.Meetings
                    .Where(m => ids.Contains(m.LeadId) && !m.IsDeleted && m.DateAdded >= since)
                    .OrderByDescending(m => m.DateAdded)
                    .ToListAsync();
                activities.AddRange(meetings.Select(m => (object)new
                {
                    leadId = m.LeadId,
                    leadNumber = leadIdMap.ContainsKey(m.LeadId) ? leadIdMap[m.LeadId].LeadNumber : "N/A",
                    companyName = leadIdMap.ContainsKey(m.LeadId) ? leadIdMap[m.LeadId].CompanyName : "N/A",
                    subject = m.Subject ?? "Meeting",
                    activityType = "Meeting",
                    taskType = (string?)null,
                    dateAdded = m.DateAdded
                }));

                // Site Visits
                var locations = await _context.Locations
                    .Where(l => ids.Contains(l.LeadId) && !l.IsDeleted && l.DateAdded >= since)
                    .OrderByDescending(l => l.DateAdded)
                    .ToListAsync();
                activities.AddRange(locations.Select(l => (object)new
                {
                    leadId = l.LeadId,
                    leadNumber = leadIdMap.ContainsKey(l.LeadId) ? leadIdMap[l.LeadId].LeadNumber : "N/A",
                    companyName = leadIdMap.ContainsKey(l.LeadId) ? leadIdMap[l.LeadId].CompanyName : "N/A",
                    subject = l.LocationName ?? "Site Visit",
                    activityType = "Site Visit",
                    taskType = (string?)null,
                    dateAdded = l.DateAdded
                }));

                // Emails
                var emails = await _context.EmailActivities
                    .Where(e => ids.Contains(e.LeadId) && !e.IsDeleted && e.DateAdded >= since)
                    .OrderByDescending(e => e.DateAdded)
                    .ToListAsync();
                activities.AddRange(emails.Select(e => (object)new
                {
                    leadId = e.LeadId,
                    leadNumber = leadIdMap.ContainsKey(e.LeadId) ? leadIdMap[e.LeadId].LeadNumber : "N/A",
                    companyName = leadIdMap.ContainsKey(e.LeadId) ? leadIdMap[e.LeadId].CompanyName : "N/A",
                    subject = e.Subject ?? "Email",
                    activityType = "Email",
                    taskType = (string?)null,
                    dateAdded = e.DateAdded
                }));

                var data = activities
                    .OrderByDescending(a => ((dynamic)a).dateAdded)
                    .ToList();

                return Json(new { success = true, data });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // API: GET /Dashboard/GetSDRActivityChart - Get activity distribution by period
        [HttpGet]
        public async Task<IActionResult> GetSDRActivityChart(string period = "weekly")
        {
            try
            {
                var userName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
                if (string.IsNullOrEmpty(userName))
                {
                    return Json(new { success = false, message = "User not found" });
                }

                // Get CompanyId from claims
                var companyIdClaim = User.FindFirst("CompanyId")?.Value;
                Guid? companyId = Guid.TryParse(companyIdClaim, out var cid) ? cid : null;

                // Get leads assigned to this SDR
                var leadIds = await _context.Leads
                    .Where(l => !l.IsDeleted && l.LeadAssigned == userName && (companyId == null || l.CompanyId == companyId))
                    .Select(l => l.Id)
                    .ToListAsync();

                var dhakaToday = ToDhakaTime(DateTime.UtcNow).Date;
                DateTime startDate, endDate;
                
                // Calculate date range based on period
                switch (period.ToLower())
                {
                    case "monthly":
                        startDate = new DateTime(dhakaToday.Year, dhakaToday.Month, 1);
                        endDate = startDate.AddMonths(1).AddSeconds(-1);
                        break;
                    case "quarterly":
                        int currentQuarter = (dhakaToday.Month - 1) / 3 + 1;
                        startDate = new DateTime(dhakaToday.Year, (currentQuarter - 1) * 3 + 1, 1);
                        endDate = startDate.AddMonths(3).AddSeconds(-1);
                        break;
                    case "weekly":
                    default:
                        var dayOfWeek = (int)dhakaToday.DayOfWeek;
                        startDate = dhakaToday.AddDays(-(dayOfWeek == 0 ? 6 : dayOfWeek - 1)); // Monday
                        endDate = startDate.AddDays(6).AddDays(1).AddSeconds(-1); // Sunday end
                        break;
                }

                // Fetch all activities for the period
                var meetings = await _context.Meetings
                    .Where(m => leadIds.Contains(m.LeadId) && !m.IsDeleted 
                        && m.MeetingDate >= startDate && m.MeetingDate <= endDate)
                    .Select(m => new { Date = m.MeetingDate, Type = "Meeting", IsActive = m.IsActive })
                    .ToListAsync();

                var tasks = await _context.Tasks
                    .Where(t => leadIds.Contains(t.LeadId) && !t.IsDeleted)
                    .ToListAsync();
                var taskActivities = tasks
                    .Where(t => {
                        var taskDate = t.EndDate ?? t.StartDate ?? t.DateAdded ?? DateTime.UtcNow;
                        return taskDate >= startDate && taskDate <= endDate;
                    })
                    .Select(t => new { Date = t.EndDate ?? t.StartDate ?? t.DateAdded ?? DateTime.UtcNow, Type = "Task", IsActive = t.IsActive })
                    .ToList();

                var locations = await _context.Locations
                    .Where(l => leadIds.Contains(l.LeadId) && !l.IsDeleted)
                    .ToListAsync();
                var locationActivities = locations
                    .Where(l => {
                        var locDate = l.EndDate ?? l.StartDate ?? l.DateAdded ?? DateTime.UtcNow;
                        return locDate >= startDate && locDate <= endDate;
                    })
                    .Select(l => new { Date = l.EndDate ?? l.StartDate ?? l.DateAdded ?? DateTime.UtcNow, Type = "Location", IsActive = l.IsActive })
                    .ToList();

                var emails = await _context.EmailActivities
                    .Where(e => leadIds.Contains(e.LeadId) && !e.IsDeleted 
                        && e.DateAdded.HasValue && e.DateAdded >= startDate && e.DateAdded <= endDate)
                    .Select(e => new { Date = e.DateAdded ?? DateTime.UtcNow, Type = "Email", IsActive = e.IsActive })
                    .ToListAsync();

                var calls = await _context.Calls
                    .Where(c => leadIds.Contains(c.LeadId) && !c.IsDeleted 
                        && c.CallDate >= startDate && c.CallDate <= endDate)
                    .Select(c => new { Date = c.CallDate, Type = "Call", IsActive = c.IsActive })
                    .ToListAsync();

                var chartData = new List<object>();

                if (period.ToLower() == "weekly")
                {
                    // Group by day of week
                    var weekDays = new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
                    for (int i = 0; i < 7; i++)
                    {
                        var currentDay = startDate.AddDays(i);
                        
                        var dayMeetings = meetings.Count(m => m.Date.Date == currentDay);
                        var dayTasks = taskActivities.Count(t => t.Date.Date == currentDay);
                        var dayLocations = locationActivities.Count(l => l.Date.Date == currentDay);
                        var dayEmails = emails.Count(e => e.Date.Date == currentDay);
                        var dayCalls = calls.Count(c => c.Date.Date == currentDay);

                        var doneMeetings = meetings.Count(m => m.Date.Date == currentDay && !m.IsActive);
                        var doneTasks = taskActivities.Count(t => t.Date.Date == currentDay && !t.IsActive);
                        var doneLocations = locationActivities.Count(l => l.Date.Date == currentDay && !l.IsActive);
                        var doneEmails = emails.Count(e => e.Date.Date == currentDay && !e.IsActive);
                        var doneCalls = calls.Count(c => c.Date.Date == currentDay && !c.IsActive);

                        chartData.Add(new
                        {
                            label = weekDays[i],
                            date = currentDay.ToString("yyyy-MM-dd"),
                            email = dayEmails,
                            doneEmail = doneEmails,
                            location = dayLocations,
                            doneLocation = doneLocations,
                            task = dayTasks,
                            doneTask = doneTasks,
                            meeting = dayMeetings,
                            doneMeeting = doneMeetings,
                            call = dayCalls,
                            doneCall = doneCalls,
                            total = dayEmails + dayLocations + dayTasks + dayMeetings + dayCalls,
                            doneTotal = doneEmails + doneLocations + doneTasks + doneMeetings + doneCalls
                        });
                    }
                }
                else if (period.ToLower() == "monthly")
                {
                    // Group by week in the month
                    var currentDate = startDate;
                    int weekNum = 1;
                    
                    while (currentDate <= endDate)
                    {
                        var weekEnd = currentDate.AddDays(6) > endDate ? endDate : currentDate.AddDays(6);
                        
                        var weekMeetings = meetings.Count(m => m.Date.Date >= currentDate && m.Date.Date <= weekEnd);
                        var weekTasks = taskActivities.Count(t => t.Date.Date >= currentDate && t.Date.Date <= weekEnd);
                        var weekLocations = locationActivities.Count(l => l.Date.Date >= currentDate && l.Date.Date <= weekEnd);
                        var weekEmails = emails.Count(e => e.Date.Date >= currentDate && e.Date.Date <= weekEnd);
                        var weekCalls = calls.Count(c => c.Date.Date >= currentDate && c.Date.Date <= weekEnd);

                        var doneWeekMeetings = meetings.Count(m => m.Date.Date >= currentDate && m.Date.Date <= weekEnd && !m.IsActive);
                        var doneWeekTasks = taskActivities.Count(t => t.Date.Date >= currentDate && t.Date.Date <= weekEnd && !t.IsActive);
                        var doneWeekLocations = locationActivities.Count(l => l.Date.Date >= currentDate && l.Date.Date <= weekEnd && !l.IsActive);
                        var doneWeekEmails = emails.Count(e => e.Date.Date >= currentDate && e.Date.Date <= weekEnd && !e.IsActive);
                        var doneWeekCalls = calls.Count(c => c.Date.Date >= currentDate && c.Date.Date <= weekEnd && !c.IsActive);

                        chartData.Add(new
                        {
                            label = $"Week {weekNum}",
                            date = $"{currentDate:MMM dd} - {weekEnd:MMM dd}",
                            email = weekEmails,
                            doneEmail = doneWeekEmails,
                            location = weekLocations,
                            doneLocation = doneWeekLocations,
                            task = weekTasks,
                            doneTask = doneWeekTasks,
                            meeting = weekMeetings,
                            doneMeeting = doneWeekMeetings,
                            call = weekCalls,
                            doneCall = doneWeekCalls,
                            total = weekEmails + weekLocations + weekTasks + weekMeetings + weekCalls,
                            doneTotal = doneWeekEmails + doneWeekLocations + doneWeekTasks + doneWeekMeetings + doneWeekCalls
                        });
                        
                        currentDate = currentDate.AddDays(7);
                        weekNum++;
                    }
                }
                else if (period.ToLower() == "quarterly")
                {
                    // Group by month in the quarter
                    for (int i = 0; i < 3; i++)
                    {
                        var monthStart = startDate.AddMonths(i);
                        var monthEnd = monthStart.AddMonths(1).AddSeconds(-1);
                        
                        var monthMeetings = meetings.Count(m => m.Date >= monthStart && m.Date <= monthEnd);
                        var monthTasks = taskActivities.Count(t => t.Date >= monthStart && t.Date <= monthEnd);
                        var monthLocations = locationActivities.Count(l => l.Date >= monthStart && l.Date <= monthEnd);
                        var monthEmails = emails.Count(e => e.Date >= monthStart && e.Date <= monthEnd);
                        var monthCalls = calls.Count(c => c.Date >= monthStart && c.Date <= monthEnd);

                        var doneMonthMeetings = meetings.Count(m => m.Date >= monthStart && m.Date <= monthEnd && !m.IsActive);
                        var doneMonthTasks = taskActivities.Count(t => t.Date >= monthStart && t.Date <= monthEnd && !t.IsActive);
                        var doneMonthLocations = locationActivities.Count(l => l.Date >= monthStart && l.Date <= monthEnd && !l.IsActive);
                        var doneMonthEmails = emails.Count(e => e.Date >= monthStart && e.Date <= monthEnd && !e.IsActive);
                        var doneMonthCalls = calls.Count(c => c.Date >= monthStart && c.Date <= monthEnd && !c.IsActive);

                        chartData.Add(new
                        {
                            label = monthStart.ToString("MMM"),
                            date = monthStart.ToString("MMMM yyyy"),
                            email = monthEmails,
                            doneEmail = doneMonthEmails,
                            location = monthLocations,
                            doneLocation = doneMonthLocations,
                            task = monthTasks,
                            doneTask = doneMonthTasks,
                            meeting = monthMeetings,
                            doneMeeting = doneMonthMeetings,
                            call = monthCalls,
                            doneCall = doneMonthCalls,
                            total = monthEmails + monthLocations + monthTasks + monthMeetings + monthCalls,
                            doneTotal = doneMonthEmails + doneMonthLocations + doneMonthTasks + doneMonthMeetings + doneMonthCalls
                        });
                    }
                }

                return Json(new { success = true, data = chartData });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving activity chart data", error = ex.Message });
            }
        }

        // =====================================================
        // MANAGER DASHBOARD
        // =====================================================

        // GET: /Dashboard/Manager
        public async Task<IActionResult> Manager()
        {
            var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            if (userRole != "CMO" && userRole != "CSO")
                return RedirectToAction("Index");

            var userName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
            ViewBag.UserName = userName;
            ViewBag.UserRole = userRole;
            return View();
        }

        // Helper: get all SDR full names assigned to the current manager in the current company
        private async Task<List<string>> GetTeamSdrNamesAsync(Guid managerId, Guid companyId)
        {
            var sdrIds = await _context.ManagerSdrAssignments
                .Where(a => a.ManagerUserId == managerId && a.CompanyId == companyId)
                .Select(a => a.SdrUserId)
                .ToListAsync();

            return await _context.Users
                .Where(u => sdrIds.Contains(u.Id) && u.IsActive && !u.IsDeleted)
                .Select(u => u.FullName ?? u.ContactEmail ?? "")
                .Where(n => !string.IsNullOrEmpty(n))
                .ToListAsync();
        }

        // Helper: get SDR (Id, Name) pairs for ID-primary / name-fallback lead filtering
        private async Task<List<(Guid Id, string Name)>> GetTeamSdrAsync(Guid managerId, Guid companyId)
        {
            var assignedIds = await _context.ManagerSdrAssignments
                .Where(a => a.ManagerUserId == managerId && a.CompanyId == companyId)
                .Select(a => a.SdrUserId)
                .ToListAsync();

            return await _context.Users
                .Where(u => assignedIds.Contains(u.Id) && u.IsActive && !u.IsDeleted)
                .Select(u => new { u.Id, Name = u.FullName ?? u.ContactEmail ?? "" })
                .Where(u => u.Name != "")
                .ToListAsync()
                .ContinueWith(t => t.Result.Select(u => (u.Id, u.Name)).ToList());
        }


        // API: GET /Dashboard/GetManagerTeamMembers
        [HttpGet]
        public async Task<IActionResult> GetManagerTeamMembers()
        {
            try
            {
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userIdClaim, out var managerId))
                    return Json(new { success = false, message = "User not found" });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                var assignments = await _context.ManagerSdrAssignments
                    .Include(a => a.Sdr)
                    .Where(a => a.ManagerUserId == managerId && a.CompanyId == companyId)
                    .ToListAsync();

                var members = assignments.Select(a => new
                {
                    id = a.SdrUserId,
                    fullName = a.Sdr?.FullName ?? "Unknown",
                    email = a.Sdr?.ContactEmail,
                    assignedAt = a.AssignedAt
                }).ToList();

                return Json(new { success = true, data = members });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving team members", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetManagerLeads (paginated, scoped to team SDRs)
        [HttpGet]
        public async Task<IActionResult> GetManagerLeads(
            [FromQuery] List<string>? zone = null,
            [FromQuery] List<string>? area = null,
            [FromQuery] List<string>? leadStatus = null,
            DateTime? startDate = null,
            DateTime? endDate = null,
            bool revenueOnly = false,
            string? customRanges = null,
            [FromQuery] List<string>? employee = null,
            string dateType = "start",
            int page = 1,
            int size = 10)
        {
            try
            {
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userIdClaim, out var managerId))
                    return Json(new { data = new List<object>(), last_page = 0, total = 0, current_page = page, per_page = size });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { data = new List<object>(), last_page = 0, total = 0, current_page = page, per_page = size });

                // Get all SDR (Id, Name) pairs for this manager's team
                var teamSdrs = await GetTeamSdrAsync(managerId, companyId);
                if (!teamSdrs.Any())
                    return Json(new { data = new List<object>(), last_page = 1, total = 0, current_page = page, per_page = size });

                // If employee sub-filter provided, intersect with team members
                var effectiveSdrs = employee != null && employee.Count > 0
                    ? teamSdrs.Where(s => employee.Contains(s.Name)).ToList()
                    : teamSdrs;

                var effectiveIds   = effectiveSdrs.Select(s => s.Id).ToList();
                var effectiveNames = effectiveSdrs.Select(s => s.Name).ToList();

                var query = _context.Leads
                    .Include(l => l.Pipeline)
                    .Include(l => l.LeadProducts)
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && ((l.LeadAssignedUserId != null && effectiveIds.Contains(l.LeadAssignedUserId.Value))
                                 || (l.LeadAssignedUserId == null && effectiveNames.Contains(l.LeadAssigned))));

                if (zone != null && zone.Count > 0)
                    query = query.Where(l => zone.Contains(l.Zone));
                if (area != null && area.Count > 0)
                    query = query.Where(l => area.Contains(l.Area));

                var leads = await query.OrderByDescending(l => l.DateAdded).ToListAsync();

                // Date filtering
                if (!string.IsNullOrEmpty(customRanges))
                {
                    try
                    {
                        var ranges = DeserializeCustomRanges(customRanges);
                        if (ranges != null && ranges.Any())
                        {
                            leads = leads.Where(lead =>
                            {
                                var fd = dateType == "created" ? lead.DateAdded : lead.StartDate;
                                return fd.HasValue && ranges.Any(r =>
                                    DateTime.TryParse(r.Start, out var rs) && DateTime.TryParse(r.End, out var re) &&
                                    fd.Value.Date >= rs.Date && fd.Value.Date <= re.Date);
                            }).ToList();
                        }
                    }
                    catch { }
                }
                else if (startDate.HasValue && endDate.HasValue)
                {
                    leads = leads.Where(lead =>
                    {
                        var fd = dateType == "created" ? lead.DateAdded : lead.StartDate;
                        return fd.HasValue && fd.Value.Date >= startDate.Value.Date && fd.Value.Date <= endDate.Value.Date;
                    }).ToList();
                }

                // Build result objects
                var leadData = leads.Select(l =>
                {
                    string currentStageName = "";
                    if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                    {
                        var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                        {
                            currentStageName = stages[l.CurrentStage].Trim();
                            if (l.CurrentStage == stages.Length - 1 && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus))
                                currentStageName = $"{currentStageName} ({l.ClosedStatus})";
                        }
                    }

                    string productName = l.ProductName;
                    if (string.IsNullOrEmpty(productName) && l.LeadProducts != null && l.LeadProducts.Any())
                        productName = l.LeadProducts.First().ProductName;

                    if (revenueOnly)
                    {
                        bool isClosedWin = currentStageName.Contains("Closed", StringComparison.OrdinalIgnoreCase) &&
                                           currentStageName.Contains("Win", StringComparison.OrdinalIgnoreCase);
                        if (!isClosedWin) return null;
                    }

                    if (leadStatus != null && leadStatus.Count > 0)
                    {
                        if (!leadStatus.Any(s => s.Equals(currentStageName, StringComparison.OrdinalIgnoreCase)))
                            return null;
                    }

                    return (object)new
                    {
                        id = l.Id,
                        no = l.LeadNumber ?? "N/A",
                        company = l.CompanyName,
                        productName = productName,
                        leadStatus = !string.IsNullOrEmpty(currentStageName) ? currentStageName : "No Stage",
                        leadAssigned = l.LeadAssigned,
                        amount = (l.Amount ?? 0m) - (l.Discount ?? 0m),
                        startDate = l.StartDate,
                        endDate = l.EndDate,
                        dateAdded = l.DateAdded,
                        stageName = currentStageName
                    };
                }).Where(x => x != null).ToList();

                int total = leadData.Count;
                int lastPage = (int)Math.Ceiling(total / (double)size);
                var paged = leadData.Skip((page - 1) * size).Take(size).ToList();

                return Json(new { data = paged, last_page = lastPage == 0 ? 1 : lastPage, total, current_page = page, per_page = size });
            }
            catch (Exception ex)
            {
                return Json(new { data = new List<object>(), last_page = 1, total = 0, current_page = page, per_page = size, error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetManagerActivities (scoped to team SDRs)
        [HttpGet]
        public async Task<IActionResult> GetManagerActivities(string type = "all", string dateFilter = "all", Guid? leadId = null, string? employeeId = null)
        {
            try
            {
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userIdClaim, out var managerId))
                    return Json(new { success = false, message = "User not found" });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                var teamSdrs = await GetTeamSdrAsync(managerId, companyId);
                var teamSdrIds   = teamSdrs.Select(s => s.Id).ToList();
                var teamSdrNames = teamSdrs.Select(s => s.Name).ToList();

                CRM.Core.Models.User? employeeFilterUser = null;
                if (!string.IsNullOrEmpty(employeeId) && Guid.TryParse(employeeId, out var parsedEmpId))
                {
                    employeeFilterUser = await _context.Users.FindAsync(parsedEmpId);
                    // Ensure this employee is actually in the manager's team
                    if (employeeFilterUser != null && !teamSdrIds.Contains(employeeFilterUser.Id))
                        employeeFilterUser = null;
                }

                var leadQuery = _context.Leads
                    .Include(l => l.LeadProducts)
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && ((l.LeadAssignedUserId != null && teamSdrIds.Contains(l.LeadAssignedUserId.Value))
                                 || (l.LeadAssignedUserId == null && teamSdrNames.Contains(l.LeadAssigned))));

                if (leadId.HasValue)
                    leadQuery = leadQuery.Where(l => l.Id == leadId);

                var allLeads = await leadQuery.ToListAsync();
                var allLeadIds = allLeads.Select(l => l.Id).ToList();

                var participantActivityIds = await _context.ActivityParticipants
                    .Where(p => p.UserId == managerId && !p.IsDeleted && p.CompanyId == companyId)
                    .Select(p => new { p.ActivityId, p.ActivityType })
                    .ToListAsync();

                var dhakaToday = ToDhakaTime(DateTime.UtcNow).Date;
                var startDate = DateTime.MinValue;
                var endDate = DateTime.MaxValue;

                if (!string.IsNullOrEmpty(dateFilter))
                {
                    dateFilter = dateFilter.ToLower();
                    if (dateFilter == "tomorrow") { startDate = dhakaToday.AddDays(1); endDate = dhakaToday.AddDays(2).AddSeconds(-1); }
                    else if (dateFilter == "weekly") { startDate = dhakaToday.AddDays(-(int)dhakaToday.DayOfWeek); endDate = startDate.AddDays(7).AddSeconds(-1); }
                    else if (dateFilter == "monthly") { startDate = new DateTime(dhakaToday.Year, dhakaToday.Month, 1); endDate = startDate.AddMonths(1).AddSeconds(-1); }
                    else if (dateFilter == "today") { startDate = dhakaToday; endDate = dhakaToday.AddDays(1).AddSeconds(-1); }
                    else if (DateTime.TryParse(dateFilter, out var specificDate)) { startDate = specificDate.Date; endDate = specificDate.Date.AddDays(1).AddSeconds(-1); }
                }

                type = type?.ToLower() ?? "all";
                var hasDateFilter = startDate != DateTime.MinValue || endDate != DateTime.MaxValue;

                var meetings = (type == "all" || type == "meeting")
                    ? await _context.Meetings.Include(m => m.Tags).Where(m => allLeadIds.Contains(m.LeadId) && !m.IsDeleted && (!hasDateFilter || (m.MeetingDate >= startDate && m.MeetingDate <= endDate))).ToListAsync()
                    : new List<CRM.Core.Models.Meeting>();

                var calls = (type == "all" || type == "call")
                    ? await _context.Calls.Include(c => c.Tags).Where(c => allLeadIds.Contains(c.LeadId) && !c.IsDeleted && (!hasDateFilter || (c.CallDate >= startDate && c.CallDate <= endDate))).ToListAsync()
                    : new List<CRM.Core.Models.Call>();

                var tasks = (type == "all" || type == "task" || type == "new task")
                    ? await _context.Tasks.Include(t => t.Tags).Where(t => allLeadIds.Contains(t.LeadId) && !t.IsDeleted && (!hasDateFilter || ((t.EndDate ?? t.StartDate ?? t.DateAdded) >= startDate && (t.EndDate ?? t.StartDate ?? t.DateAdded) <= endDate))).ToListAsync()
                    : new List<CRM.Core.Models.NewTask>();

                var locations = (type == "all" || type == "location")
                    ? await _context.Locations.Include(l => l.Tags).Where(l => allLeadIds.Contains(l.LeadId) && !l.IsDeleted && (!hasDateFilter || ((l.EndDate ?? l.StartDate ?? l.DateAdded) >= startDate && (l.EndDate ?? l.StartDate ?? l.DateAdded) <= endDate))).ToListAsync()
                    : new List<CRM.Core.Models.Location>();

                var emails = (type == "all" || type == "email")
                    ? await _context.EmailActivities.Where(e => allLeadIds.Contains(e.LeadId) && !e.IsDeleted && (!hasDateFilter || (e.DateAdded >= startDate && e.DateAdded <= endDate))).ToListAsync()
                    : new List<CRM.Core.Models.EmailActivity>();

                var leadLookup = allLeads.ToDictionary(l => l.Id);
                var participantSet = new HashSet<(Guid, string)>(participantActivityIds.Select(p => (p.ActivityId, p.ActivityType)));

                var allActivityIds = meetings.Select(m => m.Id).Concat(calls.Select(c => c.Id)).Concat(tasks.Select(t => t.Id)).Concat(locations.Select(l => l.Id)).Concat(emails.Select(e => e.Id)).ToList();

                var commentCounts = await _context.ActivityComments
                    .Where(c => allActivityIds.Contains(c.ActivityId) && !c.IsDeleted)
                    .GroupBy(c => new { c.ActivityId, c.ActivityType })
                    .Select(g => new { g.Key.ActivityId, g.Key.ActivityType, Count = g.Count() })
                    .ToDictionaryAsync(x => (x.ActivityId, x.ActivityType), x => x.Count);

                var participantsLookup = await _context.ActivityParticipants
                    .Where(p => allActivityIds.Contains(p.ActivityId) && !p.IsDeleted)
                    .GroupBy(p => new { p.ActivityId, p.ActivityType })
                    .Select(g => new { g.Key.ActivityId, g.Key.ActivityType, Participants = g.Select(p => p.UserFullName).ToList() })
                    .ToDictionaryAsync(x => (x.ActivityId, x.ActivityType), x => x.Participants);

                var allUserIdsList = meetings.Where(m => !string.IsNullOrEmpty(m.UpdatedByUserId)).Select(m => m.UpdatedByUserId)
                    .Concat(calls.Where(c => !string.IsNullOrEmpty(c.UpdatedByUserId)).Select(c => c.UpdatedByUserId))
                    .Concat(tasks.Where(t => !string.IsNullOrEmpty(t.UpdatedByUserId)).Select(t => t.UpdatedByUserId))
                    .Concat(locations.Where(l => !string.IsNullOrEmpty(l.UpdatedByUserId)).Select(l => l.UpdatedByUserId))
                    .Concat(emails.Where(e => !string.IsNullOrEmpty(e.UpdatedByUserId)).Select(e => e.UpdatedByUserId))
                    .Where(id => Guid.TryParse(id, out _)).Select(Guid.Parse).Distinct().ToList();

                var userNamesMap = await _context.Users.Where(u => allUserIdsList.Contains(u.Id)).ToDictionaryAsync(u => u.Id.ToString(), u => u.FullName);

                var activities = new List<object>();

                foreach (var m in meetings)
                {
                    var lead = leadLookup.GetValueOrDefault(m.LeadId);
                    if (employeeFilterUser != null)
                    {
                        var empName = employeeFilterUser.FullName ?? employeeFilterUser.ContactEmail;
                        var mParticipants = participantsLookup.TryGetValue((m.Id, "Meeting"), out var mpList) ? mpList : new List<string>();
                        if (lead?.LeadAssigned != empName && !mParticipants.Contains(empName)) continue;
                    }
                    var commentCount = commentCounts.TryGetValue((m.Id, "Meeting"), out var mcc) ? mcc : 0;
                    var meetingParticipants = participantsLookup.TryGetValue((m.Id, "Meeting"), out var mp) ? mp : new List<string>();
                    string? updaterName = !string.IsNullOrEmpty(m.UpdatedByUserId) && userNamesMap.ContainsKey(m.UpdatedByUserId) ? userNamesMap[m.UpdatedByUserId] : null;
                    var act = (dynamic)MapToActivity(m, m.MeetingDate, "Meeting", "green", m.Subject, m.Comments, "bx-phone-call", lead, m.Tags, dhakaToday);
                    activities.Add(new { activityId = m.Id, activityType = "Meeting", type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName, subject = act.subject, description = act.description, startDate = act.startDate, status = act.status, color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice, stageName = act.stageName, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate, activityEndDate = m.MeetingDate, nextActions = m.Tags?.Select(t => t.Name).ToList() ?? new List<string>(), reminderTime = m.ReminderTime.HasValue ? m.ReminderTime.Value.ToString("o") : null, isReminderSet = m.IsReminderSet, commentCount = commentCount, updatedByName = updaterName, dateUpdated = m.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(m.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null, participants = meetingParticipants, isParticipant = participantSet.Contains((m.Id, "Meeting")), contactPersonId = m.ContactPersonId, contactPersonName = m.ContactPersonName });
                }

                foreach (var c in calls)
                {
                    var lead = leadLookup.GetValueOrDefault(c.LeadId);
                    if (employeeFilterUser != null)
                    {
                        var empName = employeeFilterUser.FullName ?? employeeFilterUser.ContactEmail;
                        var cParticipants = participantsLookup.TryGetValue((c.Id, "Call"), out var cpList) ? cpList : new List<string>();
                        if (lead?.LeadAssigned != empName && !cParticipants.Contains(empName)) continue;
                    }
                    var commentCount = commentCounts.TryGetValue((c.Id, "Call"), out var ccc) ? ccc : 0;
                    var callParticipants = participantsLookup.TryGetValue((c.Id, "Call"), out var cp) ? cp : new List<string>();
                    string? updaterName = !string.IsNullOrEmpty(c.UpdatedByUserId) && userNamesMap.ContainsKey(c.UpdatedByUserId) ? userNamesMap[c.UpdatedByUserId] : null;
                    var act = (dynamic)MapToActivity(c, c.CallDate, "Call", "amber", c.Subject, c.Comments, "bx-phone", lead, c.Tags, dhakaToday);
                    activities.Add(new { activityId = c.Id, activityType = "Call", type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName, subject = act.subject, description = act.description, startDate = act.startDate, status = act.status, color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice, stageName = act.stageName, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate, activityEndDate = c.CallDate, nextActions = c.Tags?.Select(t => t.Name).ToList() ?? new List<string>(), reminderTime = c.ReminderTime.HasValue ? c.ReminderTime.Value.ToString("o") : null, isReminderSet = c.IsReminderSet, commentCount = commentCount, updatedByName = updaterName, dateUpdated = c.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(c.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null, participants = callParticipants, isParticipant = participantSet.Contains((c.Id, "Call")), contactPersonId = c.ContactPersonId, contactPersonName = c.ContactPersonName });
                }

                foreach (var t in tasks)
                {
                    var bucketDateDhaka = t.EndDate ?? t.StartDate ?? t.DateAdded ?? DateTime.UtcNow;
                    var lead = leadLookup.GetValueOrDefault(t.LeadId);
                    if (employeeFilterUser != null)
                    {
                        var empName = employeeFilterUser.FullName ?? employeeFilterUser.ContactEmail;
                        var tParticipants = participantsLookup.TryGetValue((t.Id, "Task"), out var tpList) ? tpList : new List<string>();
                        if (lead?.LeadAssigned != empName && !tParticipants.Contains(empName)) continue;
                    }
                    var commentCount = commentCounts.TryGetValue((t.Id, "Task"), out var tcc) ? tcc : 0;
                    var taskParticipants = participantsLookup.TryGetValue((t.Id, "Task"), out var tp) ? tp : new List<string>();
                    string? updaterName = !string.IsNullOrEmpty(t.UpdatedByUserId) && userNamesMap.ContainsKey(t.UpdatedByUserId) ? userNamesMap[t.UpdatedByUserId] : null;
                    var act = (dynamic)MapToActivity(t, t.StartDate ?? t.DateAdded, "Task", "purple", t.Subject, t.Description, "bx-check-square", lead, t.Tags, dhakaToday);
                    activities.Add(new { activityId = t.Id, activityType = "Task", type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName, subject = act.subject, description = act.description, startDate = act.startDate, status = act.status, color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice, stageName = act.stageName, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate, activityEndDate = bucketDateDhaka, nextActions = t.Tags?.Select(tag => tag.Name).ToList() ?? new List<string>(), reminderTime = t.ReminderTime.HasValue ? t.ReminderTime.Value.ToString("o") : null, isReminderSet = t.IsReminderSet, commentCount = commentCount, updatedByName = updaterName, dateUpdated = t.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(t.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null, participants = taskParticipants, isParticipant = participantSet.Contains((t.Id, "Task")), contactPersonId = t.ContactPersonId, contactPersonName = t.ContactPersonName });
                }

                foreach (var l in locations)
                {
                    var bucketDateDhaka = l.EndDate ?? l.StartDate ?? l.DateAdded ?? DateTime.UtcNow;
                    var lead = leadLookup.GetValueOrDefault(l.LeadId);
                    if (employeeFilterUser != null)
                    {
                        var empName = employeeFilterUser.FullName ?? employeeFilterUser.ContactEmail;
                        var lParticipants = participantsLookup.TryGetValue((l.Id, "Location"), out var lpList) ? lpList : new List<string>();
                        if (lead?.LeadAssigned != empName && !lParticipants.Contains(empName)) continue;
                    }
                    var commentCount = commentCounts.TryGetValue((l.Id, "Location"), out var lcc) ? lcc : 0;
                    var locParticipants = participantsLookup.TryGetValue((l.Id, "Location"), out var lp) ? lp : new List<string>();
                    string? updaterName = !string.IsNullOrEmpty(l.UpdatedByUserId) && userNamesMap.ContainsKey(l.UpdatedByUserId) ? userNamesMap[l.UpdatedByUserId] : null;
                    var act = (dynamic)MapToActivity(l, l.StartDate, "Site Visit", "orange", l.LocationName, l.Description, "bx-map", lead, l.Tags, dhakaToday);
                    activities.Add(new { activityId = l.Id, activityType = "Location", type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName, subject = act.subject, description = act.description, startDate = act.startDate, status = act.status, color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice, stageName = act.stageName, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate, activityEndDate = bucketDateDhaka, nextActions = l.Tags?.Select(t => t.Name).ToList() ?? new List<string>(), reminderTime = l.ReminderTime.HasValue ? l.ReminderTime.Value.ToString("o") : null, isReminderSet = l.IsReminderSet, commentCount = commentCount, updatedByName = updaterName, dateUpdated = l.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(l.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null, participants = locParticipants, isParticipant = participantSet.Contains((l.Id, "Location")), contactPersonId = l.ContactPersonId, contactPersonName = l.ContactPersonName });
                }

                foreach (var e in emails)
                {
                    var lead = leadLookup.GetValueOrDefault(e.LeadId);
                    if (employeeFilterUser != null)
                    {
                        var empName = employeeFilterUser.FullName ?? employeeFilterUser.ContactEmail;
                        var eParticipants = participantsLookup.TryGetValue((e.Id, "Email"), out var epList) ? epList : new List<string>();
                        if (lead?.LeadAssigned != empName && !eParticipants.Contains(empName)) continue;
                    }
                    var commentCount = commentCounts.TryGetValue((e.Id, "Email"), out var ecc) ? ecc : 0;
                    var emailParticipants = participantsLookup.TryGetValue((e.Id, "Email"), out var ep) ? ep : new List<string>();
                    string? updaterName = !string.IsNullOrEmpty(e.UpdatedByUserId) && userNamesMap.ContainsKey(e.UpdatedByUserId) ? userNamesMap[e.UpdatedByUserId] : null;
                    var act = (dynamic)MapToActivity(e, e.DateAdded, "Email", "red", e.Subject, e.BodyHtml, "bx-envelope", lead, null, dhakaToday);
                    activities.Add(new { activityId = e.Id, activityType = "Email", type = act.type, leadId = act.leadId, leadNumber = act.leadNumber, companyName = act.companyName, subject = act.subject, description = act.description, startDate = act.startDate, status = act.status, color = act.color, icon = act.icon, tags = act.tags, leadStage = act.leadStage, finalPrice = act.finalPrice, stageName = act.stageName, isClosed = act.isClosed, assignee = act.assignee, endDate = act.endDate, activityEndDate = e.DateAdded ?? (DateTime)act.startDate, nextActions = new List<string>(), reminderTime = (DateTime?)null, isReminderSet = false, commentCount = commentCount, updatedByName = updaterName, dateUpdated = e.DateUpdated.HasValue ? ToDhakaTime(DateTime.SpecifyKind(e.DateUpdated.Value, DateTimeKind.Utc)).ToString("o") : null, participants = emailParticipants, isParticipant = participantSet.Contains((e.Id, "Email")) });
                }

                var allActs = activities.Select(a => (dynamic)a).ToList();
                var allActsWithDue = allActs.Select(a => { var due = (DateTime)a.activityEndDate; return new { act = a, due }; }).ToList();

                var overdueList = allActsWithDue.Where(x => x.due.Date < dhakaToday && (string)x.act.status != "Done" && !(bool)x.act.isClosed).OrderByDescending(x => (int)x.act.leadStage).ThenByDescending(x => (decimal)x.act.finalPrice).ThenBy(x => x.due).Select(x => x.act).ToList();
                var todayList = allActsWithDue.Where(x => x.due.Date == dhakaToday && (string)x.act.status != "Done" && !(bool)x.act.isClosed).OrderByDescending(x => (int)x.act.leadStage).ThenByDescending(x => (decimal)x.act.finalPrice).ThenBy(x => x.due).Select(x => x.act).ToList();
                var tomorrowList = allActsWithDue.Where(x => x.due.Date == dhakaToday.AddDays(1) && (string)x.act.status != "Done" && !(bool)x.act.isClosed).OrderByDescending(x => (int)x.act.leadStage).ThenByDescending(x => (decimal)x.act.finalPrice).ThenBy(x => x.due).Select(x => x.act).ToList();
                var upcomingList = allActsWithDue.Where(x => x.due.Date > dhakaToday.AddDays(1) && (string)x.act.status != "Done" && !(bool)x.act.isClosed).OrderByDescending(x => (int)x.act.leadStage).ThenByDescending(x => (decimal)x.act.finalPrice).ThenBy(x => x.due).Select(x => x.act).ToList();
                var olderList = allActsWithDue.Where(x => (string)x.act.status == "Done" || (bool)x.act.isClosed).OrderByDescending(x => x.due).Select(x => x.act).ToList();

                var bucketedData = new List<object>
                {
                    new { groupName = "Due Activities", count = overdueList.Count, items = overdueList },
                    new { groupName = "Today", count = todayList.Count, items = todayList },
                    new { groupName = "Tomorrow", count = tomorrowList.Count, items = tomorrowList },
                    new { groupName = "Upcoming", count = upcomingList.Count, items = upcomingList },
                    new { groupName = "Older", count = olderList.Count, items = olderList }
                };

                return Json(new { success = true, summary = new { overdueCount = overdueList.Count, todayCount = todayList.Count }, groups = bucketedData });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetManagerStats
        [HttpGet]
        public async Task<IActionResult> GetManagerStats()
        {
            try
            {
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userIdClaim, out var managerId))
                    return Json(new { success = false, message = "User not found" });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                var teamSdrs = await GetTeamSdrAsync(managerId, companyId);
                var teamSdrIds   = teamSdrs.Select(s => s.Id).ToList();
                var teamSdrNames = teamSdrs.Select(s => s.Name).ToList();
                var dhakaToday = ToDhakaTime(DateTime.UtcNow).Date;

                var allLeads = await _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && ((l.LeadAssignedUserId != null && teamSdrIds.Contains(l.LeadAssignedUserId.Value))
                                 || (l.LeadAssignedUserId == null && teamSdrNames.Contains(l.LeadAssigned))))
                    .ToListAsync();

                var totalLeads = allLeads.Count;
                var closedLeads = allLeads.Count(l =>
                {
                    if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                    {
                        var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        return l.CurrentStage == stages.Length - 1 && l.IsClosed == true;
                    }
                    return false;
                });
                var activeLeads = totalLeads - closedLeads;
                var totalRevenue = allLeads.Where(l =>
                {
                    if (l.Pipeline != null && !string.IsNullOrEmpty(l.Pipeline.Stage))
                    {
                        var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        var stageName = l.CurrentStage >= 0 && l.CurrentStage < stages.Length ? stages[l.CurrentStage].Trim() : "";
                        var fullStageName = (l.CurrentStage == stages.Length - 1 && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus))
                            ? $"{stageName} ({l.ClosedStatus})" : stageName;
                        return fullStageName.Contains("Closed", StringComparison.OrdinalIgnoreCase) && fullStageName.Contains("Win", StringComparison.OrdinalIgnoreCase);
                    }
                    return false;
                }).Sum(l => (l.Amount ?? 0m) - (l.Discount ?? 0m));

                var leadIds = allLeads.Select(l => l.Id).ToList();
                var todayActivities = 0;
                if (leadIds.Any())
                {
                    var todayEnd = dhakaToday.AddDays(1).AddSeconds(-1);
                    todayActivities += await _context.Meetings.CountAsync(m => leadIds.Contains(m.LeadId) && !m.IsDeleted && m.MeetingDate.Date == dhakaToday);
                    todayActivities += (await _context.Tasks.Where(t => leadIds.Contains(t.LeadId) && !t.IsDeleted).ToListAsync()).Count(t => { var d = t.EndDate ?? t.StartDate ?? t.DateAdded ?? DateTime.UtcNow; return d.Date == dhakaToday; });
                    todayActivities += await _context.Calls.CountAsync(c => leadIds.Contains(c.LeadId) && !c.IsDeleted && c.CallDate.Date == dhakaToday);
                }

                var teamSize = teamSdrNames.Count;

                return Json(new { success = true, totalLeads, activeLeads, closedLeads, totalRevenue, todayActivities, teamSize });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving manager stats", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetManagerLeadFunnel
        [HttpGet]
        public async Task<IActionResult> GetManagerLeadFunnel()
        {
            try
            {
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userIdClaim, out var managerId))
                    return Json(new { success = false, message = "User not found" });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, message = "Company not found" });

                var teamSdrs = await GetTeamSdrAsync(managerId, companyId);
                var teamSdrIds   = teamSdrs.Select(s => s.Id).ToList();
                var teamSdrNames = teamSdrs.Select(s => s.Name).ToList();

                var leads = await _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && ((l.LeadAssignedUserId != null && teamSdrIds.Contains(l.LeadAssignedUserId.Value))
                                 || (l.LeadAssignedUserId == null && teamSdrNames.Contains(l.LeadAssigned))))
                    .ToListAsync();

                var result = new List<object>();
                var grouped = leads.GroupBy(l => l.CurrentStage).OrderBy(g => g.Key);

                foreach (var g in grouped)
                {
                    var sample = g.FirstOrDefault();
                    var baseStageName = GetStageName(sample?.Pipeline, g.Key);
                    var stages = sample?.Pipeline?.Stage?.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    var isLastStage = stages != null && g.Key == stages.Length - 1;

                    if (isLastStage)
                    {
                        var closedGroups = g.GroupBy(l => l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus) ? l.ClosedStatus : "Open");
                        foreach (var cg in closedGroups.OrderBy(x => x.Key))
                        {
                            var label = cg.Key == "Open" ? baseStageName : $"{baseStageName} ({cg.Key})";
                            var total = cg.Sum(l => (l.Amount ?? 0m) - (l.Discount ?? 0m));
                            result.Add(new { stage = g.Key, stageName = label, count = cg.Count(), totalAmount = total });
                        }
                    }
                    else
                    {
                        var total = g.Sum(l => (l.Amount ?? 0m) - (l.Discount ?? 0m));
                        result.Add(new { stage = g.Key, stageName = baseStageName, count = g.Count(), totalAmount = total });
                    }
                }

                return Json(new { success = true, data = result });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error retrieving funnel data", error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetManagerSmartAlerts
        [HttpGet]
        public async Task<IActionResult> GetManagerSmartAlerts(string period = "daily")
        {
            try
            {
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userIdClaim, out var managerId))
                    return Json(new { success = false, alerts = new List<object>() });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, alerts = new List<object>() });

                // Round to 5-minute window for cache coherence
                var roundedMin = (DateTime.UtcNow.Minute / 5) * 5;
                var cacheKey = $"SmartAlerts_{managerId}_{companyId}_{period}_{DateTime.UtcNow:yyyyMMddHH}{roundedMin:D2}";
                if (_cache.TryGetValue(cacheKey, out var cached))
                    return Json(cached);

                // Get assigned SDR IDs (GUIDs) + their display names — single source of truth
                var sdrAssignments = await _context.ManagerSdrAssignments
                    .AsNoTracking()
                    .Where(a => a.ManagerUserId == managerId && a.CompanyId == companyId)
                    .Select(a => a.SdrUserId)
                    .ToListAsync();

                if (!sdrAssignments.Any())
                {
                    var empty = new { success = true, alerts = new List<object>(), totalCount = 0 };
                    _cache.Set(cacheKey, empty, TimeSpan.FromMinutes(5));
                    return Json(empty);
                }

                var teamSdrUsers = await _context.Users
                    .AsNoTracking()
                    .Where(u => sdrAssignments.Contains(u.Id) && u.IsActive && !u.IsDeleted)
                    .Select(u => new { u.Id, Name = u.FullName ?? u.ContactEmail ?? "" })
                    .Where(u => !string.IsNullOrEmpty(u.Name))
                    .ToListAsync();

                var teamSdrNames    = teamSdrUsers.Select(u => u.Name).ToList();
                var teamSdrGuids    = teamSdrUsers.Select(u => u.Id).ToList();
                // String GUIDs used to filter by UpdatedByUserId / CreatedByUserId (stored as string in DB)
                var teamSdrIdStrs   = teamSdrUsers.Select(u => u.Id.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);

                if (!teamSdrNames.Any())
                {
                    var empty = new { success = true, alerts = new List<object>(), totalCount = 0 };
                    _cache.Set(cacheKey, empty, TimeSpan.FromMinutes(5));
                    return Json(empty);
                }

                var nowUtc = DateTime.UtcNow;
                var fromUtc = period == "monthly" ? nowUtc.AddDays(-30)
                            : period == "weekly"  ? nowUtc.AddDays(-7)
                            : nowUtc.AddDays(-1);

                // Single lead projection query — reused across all alert types
                var teamLeadData = await _context.Leads
                    .AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && ((l.LeadAssignedUserId != null && teamSdrGuids.Contains(l.LeadAssignedUserId.Value))
                                 || (l.LeadAssignedUserId == null && teamSdrNames.Contains(l.LeadAssigned))))
                    .Select(l => new { l.Id, l.LeadNumber, l.CompanyName, l.LeadAssigned, l.Amount,
                                       l.IsClosed, l.ClosedStatus, l.ClosedDate, l.DateAdded, l.DateUpdated })
                    .ToListAsync();

                var teamLeadIds  = teamLeadData.Select(l => l.Id).ToList();
                var leadLookup   = teamLeadData.ToDictionary(l => l.Id);

                // Accumulate alerts as (sortTimestamp, priorityTier, data)
                var raw = new List<(DateTime Ts, int Pri, object Data)>();

                // ── 1. Stale SDR (5+ days without any stage change) ──────────────
                var lastStageChanges = await _context.LeadStageHistories
                    .AsNoTracking()
                    .Where(h => h.CompanyId == companyId && (teamSdrIdStrs.Contains(h.ChangedByUserId) || (string.IsNullOrEmpty(h.ChangedByUserId) && teamSdrNames.Contains(h.ChangedByUserName))))
                    .GroupBy(h => h.ChangedByUserName)
                    .Select(g => new { SdrName = g.Key, LastChange = g.Max(h => h.ChangedAt) })
                    .ToListAsync();

                var sdrNamesWithHistory = lastStageChanges
                    .Select(x => x.SdrName)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var name in teamSdrNames.Where(n => !sdrNamesWithHistory.Contains(n)))
                    raw.Add((DateTime.MinValue, 0, new {
                        alertType = "stale", severity = "warning", icon = "bi-clock-history",
                        title = "No Stage Activity Ever",
                        description = $"{name} has never moved any lead to a new stage",
                        sdrName = name, leadId = (Guid?)null, leadNumber = (string?)null, companyName = (string?)null,
                        timestamp = (string?)null, timeLabel = "No history"
                    }));

                foreach (var lc in lastStageChanges)
                {
                    var days = (nowUtc - lc.LastChange).TotalDays;
                    if (days >= 5)
                        raw.Add((lc.LastChange, 0, new {
                            alertType = "stale", severity = "warning", icon = "bi-clock-history",
                            title = $"Stale — {(int)days}d Inactive",
                            description = $"{lc.SdrName} hasn't changed any lead stage for {(int)days} days",
                            sdrName = lc.SdrName, leadId = (Guid?)null, leadNumber = (string?)null, companyName = (string?)null,
                            timestamp = (string?)lc.LastChange.ToString("o"),
                            timeLabel = $"Last change {(int)days}d ago"
                        }));
                }

                // ── 2. Stage changes in period ────────────────────────────────────
                var stageChanges = await _context.LeadStageHistories
                    .AsNoTracking()
                    .Where(h => h.CompanyId == companyId && (teamSdrIdStrs.Contains(h.ChangedByUserId) || (string.IsNullOrEmpty(h.ChangedByUserId) && teamSdrNames.Contains(h.ChangedByUserName))) && h.ChangedAt >= fromUtc)
                    .OrderByDescending(h => h.ChangedAt)
                    .Take(40)
                    .Select(h => new { h.LeadId, h.FromStageName, h.ToStageName, h.ChangedByUserName, h.ChangedAt })
                    .ToListAsync();

                foreach (var sc in stageChanges)
                {
                    var lead = leadLookup.GetValueOrDefault(sc.LeadId);
                    raw.Add((sc.ChangedAt, 2, new {
                        alertType = "status_change", severity = "info", icon = "bi-arrow-right-circle-fill",
                        title = "Stage Changed",
                        description = $"{sc.ChangedByUserName} moved lead from {sc.FromStageName} → {sc.ToStageName}",
                        sdrName = sc.ChangedByUserName, leadId = (Guid?)sc.LeadId,
                        leadNumber = lead?.LeadNumber, companyName = lead?.CompanyName,
                        timestamp = (string?)sc.ChangedAt.ToString("o"),
                        timeLabel = RelativeTime(sc.ChangedAt, nowUtc)
                    }));
                }

                // ── 3. Completed activities (only by assigned SDRs) ───────────────
                var teamSdrIdStrList = teamSdrIdStrs.ToList(); // EF Core needs List for Contains
                if (teamLeadIds.Any())
                {
                    var doneTasks = await _context.Tasks
                        .AsNoTracking()
                        .Where(t => teamLeadIds.Contains(t.LeadId) && !t.IsActive && !t.IsDeleted
                                    && t.DateUpdated >= fromUtc
                                    && (teamSdrIdStrList.Contains(t.UpdatedByUserId) ||
                                        (t.UpdatedByUserId == null && teamSdrIdStrList.Contains(t.CreatedByUserId))))
                        .OrderByDescending(t => t.DateUpdated).Take(15)
                        .Select(t => new { t.LeadId, t.Subject, t.TaskName, t.DateUpdated, t.UpdatedByUserId, t.CreatedByUserId })
                        .ToListAsync();

                    var doneMeetings = await _context.Meetings
                        .AsNoTracking()
                        .Where(m => teamLeadIds.Contains(m.LeadId) && !m.IsActive && !m.IsDeleted
                                    && m.DateUpdated >= fromUtc
                                    && (teamSdrIdStrList.Contains(m.UpdatedByUserId) ||
                                        (m.UpdatedByUserId == null && teamSdrIdStrList.Contains(m.CreatedByUserId))))
                        .OrderByDescending(m => m.DateUpdated).Take(15)
                        .Select(m => new { m.LeadId, m.Subject, m.DateUpdated, m.UpdatedByUserId, m.CreatedByUserId })
                        .ToListAsync();

                    var doneCalls = await _context.Calls
                        .AsNoTracking()
                        .Where(c => teamLeadIds.Contains(c.LeadId) && !c.IsActive && !c.IsDeleted
                                    && c.DateUpdated >= fromUtc
                                    && (teamSdrIdStrList.Contains(c.UpdatedByUserId) ||
                                        (c.UpdatedByUserId == null && teamSdrIdStrList.Contains(c.CreatedByUserId))))
                        .OrderByDescending(c => c.DateUpdated).Take(15)
                        .Select(c => new { c.LeadId, c.Subject, c.DateUpdated, c.UpdatedByUserId, c.CreatedByUserId })
                        .ToListAsync();

                    // Batch-resolve updater display names (UpdatedByUserId first, fall back to CreatedByUserId)
                    var updaterIds = doneTasks.SelectMany(t => new[] { t.UpdatedByUserId, t.CreatedByUserId })
                        .Concat(doneMeetings.SelectMany(m => new[] { m.UpdatedByUserId, m.CreatedByUserId }))
                        .Concat(doneCalls.SelectMany(c => new[] { c.UpdatedByUserId, c.CreatedByUserId }))
                        .Where(id => !string.IsNullOrEmpty(id) && Guid.TryParse(id, out _))
                        .Distinct().ToList();

                    var updaterGuids = updaterIds.Select(Guid.Parse).ToList();
                    var updaterNames = updaterGuids.Any()
                        ? await _context.Users.AsNoTracking()
                            .Where(u => updaterGuids.Contains(u.Id))
                            .Select(u => new { Id = u.Id.ToString(), u.FullName })
                            .ToDictionaryAsync(u => u.Id, u => u.FullName ?? "")
                        : new Dictionary<string, string>();

                    string Updater(string? id, string? fallback) =>
                        !string.IsNullOrEmpty(id) && updaterNames.TryGetValue(id, out var n) && !string.IsNullOrEmpty(n)
                        ? n : (fallback ?? "");

                    foreach (var t in doneTasks)
                    {
                        var lead = leadLookup.GetValueOrDefault(t.LeadId);
                        var who  = Updater(t.UpdatedByUserId, Updater(t.CreatedByUserId, lead?.LeadAssigned));
                        var ts   = t.DateUpdated ?? nowUtc;
                        raw.Add((ts, 3, new {
                            alertType = "activity_done", severity = "success", icon = "bi-check-circle-fill",
                            title = "Task Completed",
                            description = $"{who} completed task: {t.Subject ?? t.TaskName ?? "Untitled"}",
                            sdrName = who, leadId = (Guid?)t.LeadId,
                            leadNumber = lead?.LeadNumber, companyName = lead?.CompanyName,
                            timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                        }));
                    }

                    foreach (var m in doneMeetings)
                    {
                        var lead = leadLookup.GetValueOrDefault(m.LeadId);
                        var who  = Updater(m.UpdatedByUserId, Updater(m.CreatedByUserId, lead?.LeadAssigned));
                        var ts   = m.DateUpdated ?? nowUtc;
                        raw.Add((ts, 3, new {
                            alertType = "activity_done", severity = "success", icon = "bi-check-circle-fill",
                            title = "Meeting Completed",
                            description = $"{who} completed meeting: {m.Subject ?? "Untitled"}",
                            sdrName = who, leadId = (Guid?)m.LeadId,
                            leadNumber = lead?.LeadNumber, companyName = lead?.CompanyName,
                            timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                        }));
                    }

                    foreach (var c in doneCalls)
                    {
                        var lead = leadLookup.GetValueOrDefault(c.LeadId);
                        var who  = Updater(c.UpdatedByUserId, Updater(c.CreatedByUserId, lead?.LeadAssigned));
                        var ts   = c.DateUpdated ?? nowUtc;
                        raw.Add((ts, 3, new {
                            alertType = "activity_done", severity = "success", icon = "bi-check-circle-fill",
                            title = "Call Completed",
                            description = $"{who} completed call: {c.Subject ?? "Untitled"}",
                            sdrName = who, leadId = (Guid?)c.LeadId,
                            leadNumber = lead?.LeadNumber, companyName = lead?.CompanyName,
                            timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                        }));
                    }

                    // ── 6. Overdue activities ─────────────────────────────────────
                    var overdueTasks = await _context.Tasks
                        .AsNoTracking()
                        .Where(t => teamLeadIds.Contains(t.LeadId) && t.IsActive && !t.IsDeleted
                                    && t.EndDate.HasValue && t.EndDate < nowUtc && t.EndDate >= fromUtc)
                        .OrderBy(t => t.EndDate).Take(15)
                        .Select(t => new { t.LeadId, t.Subject, t.TaskName, t.EndDate })
                        .ToListAsync();

                    var overdueMeetings = await _context.Meetings
                        .AsNoTracking()
                        .Where(m => teamLeadIds.Contains(m.LeadId) && m.IsActive && !m.IsDeleted
                                    && m.MeetingDate < nowUtc && m.MeetingDate >= fromUtc)
                        .OrderBy(m => m.MeetingDate).Take(15)
                        .Select(m => new { m.LeadId, m.Subject, m.MeetingDate })
                        .ToListAsync();

                    foreach (var t in overdueTasks)
                    {
                        var lead = leadLookup.GetValueOrDefault(t.LeadId);
                        var ts = t.EndDate ?? nowUtc;
                        raw.Add((ts, 1, new {
                            alertType = "overdue", severity = "danger", icon = "bi-alarm-fill",
                            title = "Overdue Task",
                            description = $"Task overdue for {lead?.LeadAssigned ?? "Unknown"}: {t.Subject ?? t.TaskName ?? "Untitled"}",
                            sdrName = lead?.LeadAssigned ?? "",
                            leadId = (Guid?)t.LeadId, leadNumber = lead?.LeadNumber, companyName = lead?.CompanyName,
                            timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                        }));
                    }

                    foreach (var m in overdueMeetings)
                    {
                        var lead = leadLookup.GetValueOrDefault(m.LeadId);
                        raw.Add((m.MeetingDate, 1, new {
                            alertType = "overdue", severity = "danger", icon = "bi-alarm-fill",
                            title = "Missed Meeting",
                            description = $"Meeting missed for {lead?.LeadAssigned ?? "Unknown"}: {m.Subject ?? "Untitled"}",
                            sdrName = lead?.LeadAssigned ?? "",
                            leadId = (Guid?)m.LeadId, leadNumber = lead?.LeadNumber, companyName = lead?.CompanyName,
                            timestamp = (string?)m.MeetingDate.ToString("o"), timeLabel = RelativeTime(m.MeetingDate, nowUtc)
                        }));
                    }
                }

                // ── 4 & 5. Leads created / updated in period (by assigned SDRs only) ─
                var recentLeads = await _context.Leads
                    .AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && ((l.LeadAssignedUserId != null && teamSdrGuids.Contains(l.LeadAssignedUserId.Value))
                                 || (l.LeadAssignedUserId == null && teamSdrNames.Contains(l.LeadAssigned)))
                             && (l.DateAdded.HasValue && l.DateAdded >= fromUtc
                                 || l.DateUpdated.HasValue && l.DateUpdated >= fromUtc)
                             && (teamSdrIdStrList.Contains(l.CreatedByUserId) ||
                                 teamSdrIdStrList.Contains(l.UpdatedByUserId)))
                    .OrderByDescending(l => l.DateAdded)
                    .Take(40)
                    .Select(l => new { l.Id, l.LeadNumber, l.CompanyName, l.LeadAssigned, l.Amount,
                                       l.DateAdded, l.DateUpdated, l.CreatedByUserId, l.UpdatedByUserId })
                    .ToListAsync();

                foreach (var l in recentLeads)
                {
                    var isCreatedBySDR = !string.IsNullOrEmpty(l.CreatedByUserId) && teamSdrIdStrs.Contains(l.CreatedByUserId);
                    var isUpdatedBySDR = !string.IsNullOrEmpty(l.UpdatedByUserId) && teamSdrIdStrs.Contains(l.UpdatedByUserId);

                    if (l.DateAdded.HasValue && l.DateAdded.Value >= fromUtc && isCreatedBySDR)
                    {
                        var ts = l.DateAdded.Value;
                        var isHighValue = (l.Amount ?? 0m) >= 100_000m;
                        raw.Add((ts, 3, new {
                            alertType = "lead_created", severity = "info",
                            icon = isHighValue ? "bi-star-fill" : "bi-plus-circle-fill",
                            title = isHighValue ? "High-Value Lead Created" : "Lead Created",
                            description = $"{l.LeadAssigned} created{(isHighValue ? $" a {l.Amount:N0} lead for" : " lead:")} {l.CompanyName ?? l.LeadNumber ?? "N/A"}",
                            sdrName = l.LeadAssigned, leadId = (Guid?)l.Id,
                            leadNumber = l.LeadNumber, companyName = l.CompanyName,
                            timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                        }));
                    }
                    else if (l.DateUpdated.HasValue && l.DateUpdated.Value >= fromUtc
                             && (!l.DateAdded.HasValue || l.DateAdded.Value < fromUtc)
                             && isUpdatedBySDR)
                    {
                        var ts = l.DateUpdated.Value;
                        raw.Add((ts, 4, new {
                            alertType = "lead_updated", severity = "info", icon = "bi-pencil-fill",
                            title = "Lead Updated",
                            description = $"{l.LeadAssigned} updated lead: {l.CompanyName ?? l.LeadNumber ?? "N/A"}",
                            sdrName = l.LeadAssigned, leadId = (Guid?)l.Id,
                            leadNumber = l.LeadNumber, companyName = l.CompanyName,
                            timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                        }));
                    }
                }

                // ── 7. Win / Loss events ──────────────────────────────────────────
                var winLossLeads = await _context.Leads
                    .AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && ((l.LeadAssignedUserId != null && teamSdrGuids.Contains(l.LeadAssignedUserId.Value))
                                 || (l.LeadAssignedUserId == null && teamSdrNames.Contains(l.LeadAssigned)))
                             && l.IsClosed == true && l.ClosedDate.HasValue && l.ClosedDate >= fromUtc)
                    .OrderByDescending(l => l.ClosedDate)
                    .Take(20)
                    .Select(l => new { l.Id, l.LeadNumber, l.CompanyName, l.LeadAssigned, l.Amount, l.ClosedStatus, l.ClosedDate })
                    .ToListAsync();

                foreach (var l in winLossLeads)
                {
                    var status = l.ClosedStatus?.ToLower() ?? "";
                    var isWin  = !(status.Contains("lost") || status.Contains("lose"));
                    var ts     = l.ClosedDate!.Value;
                    var amtStr = (l.Amount ?? 0m) > 0 ? $" — {l.Amount:N0}" : "";
                    raw.Add((ts, 0, new {
                        alertType = isWin ? "deal_won" : "deal_lost",
                        severity  = isWin ? "success" : "danger",
                        icon      = isWin ? "bi-trophy-fill" : "bi-x-octagon-fill",
                        title     = isWin ? "Deal Won!" : "Deal Lost",
                        description = $"{l.LeadAssigned} {(isWin ? "closed" : "lost")} {l.CompanyName ?? l.LeadNumber ?? "lead"}{amtStr}",
                        sdrName = l.LeadAssigned, leadId = (Guid?)l.Id,
                        leadNumber = l.LeadNumber, companyName = l.CompanyName,
                        timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                    }));
                }

                // Sort: priority tier first (0=critical), then newest first within tier
                var sortedAlerts = raw
                    .OrderBy(a => a.Pri)
                    .ThenByDescending(a => a.Ts)
                    .Select(a => a.Data)
                    .ToList();

                var result = new { success = true, alerts = sortedAlerts, totalCount = sortedAlerts.Count };
                var cacheDur = period == "monthly" ? TimeSpan.FromMinutes(15)
                             : period == "weekly"  ? TimeSpan.FromMinutes(10)
                             : TimeSpan.FromMinutes(5);
                _cache.Set(cacheKey, result, cacheDur);
                return Json(result);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, alerts = new List<object>(), error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetAdminSmartAlerts
        // API: GET /Dashboard/GetAdminKpiStats
        [HttpGet]
        public async Task<IActionResult> GetAdminKpiStats()
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false });

                var nowUtc = DateTime.UtcNow;
                var dhakaToday = ToDhakaTime(nowUtc).Date;

                // Get all non-deleted lead IDs for this company
                var allLeadIds = await _context.Leads
                    .AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId)
                    .Select(l => l.Id)
                    .ToListAsync();

                // Count ALL overdue activities (matching MapToActivity logic: IsActive && date < today)
                // Note: MapToActivity marks activities as "Overdue" only if IsActive == true AND date < today
                // Activities with IsActive == false are marked as "Done" or "PendingApproval", not "Overdue"
                var overdueMeetings = await _context.Meetings
                    .AsNoTracking()
                    .Where(m => allLeadIds.Contains(m.LeadId) && !m.IsDeleted && m.IsActive && m.MeetingDate.Date < dhakaToday)
                    .CountAsync();

                // For tasks, match MapToActivity logic: use EndDate ?? StartDate ?? DateAdded
                var allTasks = await _context.Tasks
                    .AsNoTracking()
                    .Where(t => allLeadIds.Contains(t.LeadId) && !t.IsDeleted && t.IsActive)
                    .Select(t => new { t.EndDate, t.StartDate, t.DateAdded })
                    .ToListAsync();
                var overdueTasks = allTasks.Count(t => {
                    var taskDate = t.EndDate ?? t.StartDate ?? t.DateAdded ?? DateTime.UtcNow;
                    return taskDate.Date < dhakaToday;
                });

                var overdueCalls = await _context.Calls
                    .AsNoTracking()
                    .Where(c => allLeadIds.Contains(c.LeadId) && !c.IsDeleted && c.IsActive && c.CallDate.Date < dhakaToday)
                    .CountAsync();

                // For locations, match MapToActivity logic: use EndDate ?? StartDate ?? DateAdded
                var allLocations = await _context.Locations
                    .AsNoTracking()
                    .Where(l => allLeadIds.Contains(l.LeadId) && !l.IsDeleted && l.IsActive)
                    .Select(l => new { l.EndDate, l.StartDate, l.DateAdded })
                    .ToListAsync();
                var overdueLocations = allLocations.Count(l => {
                    var locationDate = l.EndDate ?? l.StartDate ?? l.DateAdded ?? DateTime.UtcNow;
                    return locationDate.Date < dhakaToday;
                });

                var totalOverdue = overdueMeetings + overdueTasks + overdueCalls + overdueLocations;

                // Get non-closed lead IDs for today's activities count
                var openLeadIds = await _context.Leads
                    .AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId && l.IsClosed != true)
                    .Select(l => l.Id)
                    .ToListAsync();

                // Count today's activities (matching GetAdminActivities logic: IsActive && date == today && lead not closed)
                var todayMeetings = await _context.Meetings
                    .AsNoTracking()
                    .Where(m => openLeadIds.Contains(m.LeadId) && !m.IsDeleted && m.IsActive && m.MeetingDate.Date == dhakaToday)
                    .CountAsync();

                var todayTasksRaw = await _context.Tasks
                    .AsNoTracking()
                    .Where(t => openLeadIds.Contains(t.LeadId) && !t.IsDeleted && t.IsActive)
                    .Select(t => t.EndDate ?? t.StartDate ?? t.DateAdded)
                    .ToListAsync();
                var todayTasks = todayTasksRaw.Count(d => d.HasValue && d.Value.Date == dhakaToday);

                var todayCallsRaw = await _context.Calls
                    .AsNoTracking()
                    .Where(c => openLeadIds.Contains(c.LeadId) && !c.IsDeleted && c.IsActive)
                    .Select(c => c.CallDate)
                    .ToListAsync();
                var todayCalls = todayCallsRaw.Count(d => d.Date == dhakaToday);

                var todayLocationsRaw = await _context.Locations
                    .AsNoTracking()
                    .Where(l => openLeadIds.Contains(l.LeadId) && !l.IsDeleted && l.IsActive)
                    .Select(l => l.EndDate ?? l.StartDate ?? l.DateAdded)
                    .ToListAsync();
                var todayLocations = todayLocationsRaw.Count(d => d.HasValue && d.Value.Date == dhakaToday);

                var todayEmails = await _context.EmailActivities
                    .AsNoTracking()
                    .Where(e => openLeadIds.Contains(e.LeadId) && !e.IsDeleted && e.IsActive && e.DateAdded.HasValue && e.DateAdded.Value.Date == dhakaToday)
                    .CountAsync();

                var totalToday = todayMeetings + todayTasks + todayCalls + todayLocations + todayEmails;

                // Count stale leads (open, no activity in 7 days, older than 7 days)
                var sevenDaysAgo = nowUtc.AddDays(-7);
                var leadsWithRecentActivity = await _context.Meetings
                    .Where(m => allLeadIds.Contains(m.LeadId) && !m.IsDeleted && m.DateAdded >= sevenDaysAgo)
                    .Select(m => m.LeadId).Distinct()
                    .Union(_context.Tasks.Where(t => allLeadIds.Contains(t.LeadId) && !t.IsDeleted && t.DateAdded >= sevenDaysAgo).Select(t => t.LeadId))
                    .Union(_context.Calls.Where(c => allLeadIds.Contains(c.LeadId) && !c.IsDeleted && c.DateAdded >= sevenDaysAgo).Select(c => c.LeadId))
                    .Union(_context.EmailActivities.Where(e => allLeadIds.Contains(e.LeadId) && !e.IsDeleted && e.DateAdded >= sevenDaysAgo).Select(e => e.LeadId))
                    .Distinct()
                    .ToListAsync();

                var recentSet = leadsWithRecentActivity.ToHashSet();
                var staleLeads = await _context.Leads
                    .AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId && l.IsClosed != true
                        && (l.DateAdded == null || l.DateAdded < sevenDaysAgo))
                    .CountAsync();
                staleLeads = staleLeads - recentSet.Count(id => allLeadIds.Contains(id));
                if (staleLeads < 0) staleLeads = 0;

                return Json(new { success = true, totalOverdue, totalToday, staleLeads });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetAdminSmartAlerts(string period = "daily")
        {
            try
            {
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userIdClaim, out var adminId))
                    return Json(new { success = false, alerts = new List<object>() });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, alerts = new List<object>() });

                // Round to 5-minute window for cache coherence
                var roundedMin = (DateTime.UtcNow.Minute / 5) * 5;
                var cacheKey = $"AdminSmartAlerts_{adminId}_{companyId}_{period}_{DateTime.UtcNow:yyyyMMddHH}{roundedMin:D2}";
                if (_cache.TryGetValue(cacheKey, out var cached))
                    return Json(cached);

                // Get ALL active employees in the company (not just team members like manager version)
                var allEmployees = await _context.Users
                    .AsNoTracking()
                    .Where(u => u.CompanyId == companyId && u.IsActive && !u.IsDeleted)
                    .Select(u => new { u.Id, Name = u.FullName ?? u.ContactEmail ?? "" })
                    .Where(u => !string.IsNullOrEmpty(u.Name))
                    .ToListAsync();

                var allEmployeeNames = allEmployees.Select(u => u.Name).ToList();
                var allEmployeeGuids = allEmployees.Select(u => u.Id).ToList();
                // String GUIDs used to filter by UpdatedByUserId / CreatedByUserId (stored as string in DB)
                var allEmployeeIdStrs = allEmployees.Select(u => u.Id.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);

                if (!allEmployeeNames.Any())
                {
                    var empty = new { success = true, alerts = new List<object>(), totalCount = 0 };
                    _cache.Set(cacheKey, empty, TimeSpan.FromMinutes(5));
                    return Json(empty);
                }

                var nowUtc = DateTime.UtcNow;
                var fromUtc = period == "monthly" ? nowUtc.AddDays(-30)
                            : period == "weekly"  ? nowUtc.AddDays(-7)
                            : nowUtc.AddDays(-1);

                // Single lead projection query — reused across all alert types
                var companyLeadData = await _context.Leads
                    .AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && ((l.LeadAssignedUserId != null && allEmployeeGuids.Contains(l.LeadAssignedUserId.Value))
                                 || (l.LeadAssignedUserId == null && allEmployeeNames.Contains(l.LeadAssigned))))
                    .Select(l => new { l.Id, l.LeadNumber, l.CompanyName, l.LeadAssigned, l.Amount,
                                       l.IsClosed, l.ClosedStatus, l.ClosedDate, l.DateAdded, l.DateUpdated })
                    .ToListAsync();

                var companyLeadIds = companyLeadData.Select(l => l.Id).ToList();
                var leadLookup = companyLeadData.ToDictionary(l => l.Id);

                // Accumulate alerts as (sortTimestamp, priorityTier, data)
                var alertCounts = new Dictionary<string, int> { { "stale", 0 }, { "overdue", 0 } };
                var raw = new List<(DateTime Ts, int Pri, object Data)>();

                // Initialize totals
                var totalOverdueActivities = 0;
                var totalStaleLeads = 0;

                // ── 1. Stale Employees (5+ days without any stage change) ──────────────
                var lastStageChanges = await _context.LeadStageHistories
                    .AsNoTracking()
                    .Where(h => h.CompanyId == companyId && (allEmployeeIdStrs.Contains(h.ChangedByUserId) || (string.IsNullOrEmpty(h.ChangedByUserId) && allEmployeeNames.Contains(h.ChangedByUserName))))
                    .GroupBy(h => h.ChangedByUserName)
                    .Select(g => new { EmployeeName = g.Key, LastChange = g.Max(h => h.ChangedAt) })
                    .ToListAsync();

                var employeeNamesWithHistory = lastStageChanges
                    .Select(x => x.EmployeeName)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var name in allEmployeeNames.Where(n => !employeeNamesWithHistory.Contains(n)))
                {
                    alertCounts["stale"]++;
                    raw.Add((DateTime.MinValue, 0, new {
                        alertType = "stale", severity = "warning", icon = "bi-clock-history",
                        title = "No Stage Activity Ever",
                        description = $"{name} has never moved any lead to a new stage",
                        sdrName = name, leadId = (Guid?)null, leadNumber = (string?)null, companyName = (string?)null,
                        timestamp = (string?)null, timeLabel = "No history"
                    }));
                }

                foreach (var lc in lastStageChanges)
                {
                    var days = (nowUtc - lc.LastChange).TotalDays;
                    if (days >= 5)
                    {
                        alertCounts["stale"]++;
                        raw.Add((lc.LastChange, 0, new {
                            alertType = "stale", severity = "warning", icon = "bi-clock-history",
                            title = $"Stale — {(int)days}d Inactive",
                            description = $"{lc.EmployeeName} hasn't changed any lead stage for {(int)days} days",
                            sdrName = lc.EmployeeName, leadId = (Guid?)null, leadNumber = (string?)null, companyName = (string?)null,
                            timestamp = (string?)lc.LastChange.ToString("o"),
                            timeLabel = $"Last change {(int)days}d ago"
                        }));
                    }
                }

                // ── 2. Stage changes in period ────────────────────────────────────
                var stageChanges = await _context.LeadStageHistories
                    .AsNoTracking()
                    .Where(h => h.CompanyId == companyId && (allEmployeeIdStrs.Contains(h.ChangedByUserId) || (string.IsNullOrEmpty(h.ChangedByUserId) && allEmployeeNames.Contains(h.ChangedByUserName))) && h.ChangedAt >= fromUtc)
                    .OrderByDescending(h => h.ChangedAt)
                    .Take(40)
                    .Select(h => new { h.LeadId, h.FromStageName, h.ToStageName, h.ChangedByUserName, h.ChangedAt })
                    .ToListAsync();

                foreach (var sc in stageChanges)
                {
                    var lead = leadLookup.GetValueOrDefault(sc.LeadId);
                    raw.Add((sc.ChangedAt, 2, new {
                        alertType = "status_change", severity = "info", icon = "bi-arrow-right-circle-fill",
                        title = "Stage Changed",
                        description = $"{sc.ChangedByUserName} moved lead from {sc.FromStageName} → {sc.ToStageName}",
                        sdrName = sc.ChangedByUserName, leadId = (Guid?)sc.LeadId,
                        leadNumber = lead?.LeadNumber, companyName = lead?.CompanyName,
                        timestamp = (string?)sc.ChangedAt.ToString("o"),
                        timeLabel = RelativeTime(sc.ChangedAt, nowUtc)
                    }));
                }

                // ── 3. Completed activities (by all employees) ───────────────
                var allEmployeeIdStrList = allEmployeeIdStrs.ToList(); // EF Core needs List for Contains
                if (companyLeadIds.Any())
                {
                    var doneTasks = await _context.Tasks
                        .AsNoTracking()
                        .Where(t => companyLeadIds.Contains(t.LeadId) && !t.IsActive && !t.IsDeleted
                                    && t.DateUpdated >= fromUtc
                                    && (allEmployeeIdStrList.Contains(t.UpdatedByUserId) ||
                                        (t.UpdatedByUserId == null && allEmployeeIdStrList.Contains(t.CreatedByUserId))))
                        .OrderByDescending(t => t.DateUpdated).Take(15)
                        .Select(t => new { t.LeadId, t.Subject, t.TaskName, t.DateUpdated, t.UpdatedByUserId, t.CreatedByUserId })
                        .ToListAsync();

                    var doneMeetings = await _context.Meetings
                        .AsNoTracking()
                        .Where(m => companyLeadIds.Contains(m.LeadId) && !m.IsActive && !m.IsDeleted
                                    && m.DateUpdated >= fromUtc
                                    && (allEmployeeIdStrList.Contains(m.UpdatedByUserId) ||
                                        (m.UpdatedByUserId == null && allEmployeeIdStrList.Contains(m.CreatedByUserId))))
                        .OrderByDescending(m => m.DateUpdated).Take(15)
                        .Select(m => new { m.LeadId, m.Subject, m.DateUpdated, m.UpdatedByUserId, m.CreatedByUserId })
                        .ToListAsync();

                    var doneCalls = await _context.Calls
                        .AsNoTracking()
                        .Where(c => companyLeadIds.Contains(c.LeadId) && !c.IsActive && !c.IsDeleted
                                    && c.DateUpdated >= fromUtc
                                    && (allEmployeeIdStrList.Contains(c.UpdatedByUserId) ||
                                        (c.UpdatedByUserId == null && allEmployeeIdStrList.Contains(c.CreatedByUserId))))
                        .OrderByDescending(c => c.DateUpdated).Take(15)
                        .Select(c => new { c.LeadId, c.Subject, c.DateUpdated, c.UpdatedByUserId, c.CreatedByUserId })
                        .ToListAsync();

                    // Batch-resolve updater display names (UpdatedByUserId first, fall back to CreatedByUserId)
                    var updaterIds = doneTasks.SelectMany(t => new[] { t.UpdatedByUserId, t.CreatedByUserId })
                        .Concat(doneMeetings.SelectMany(m => new[] { m.UpdatedByUserId, m.CreatedByUserId }))
                        .Concat(doneCalls.SelectMany(c => new[] { c.UpdatedByUserId, c.CreatedByUserId }))
                        .Where(id => !string.IsNullOrEmpty(id) && Guid.TryParse(id, out _))
                        .Distinct().ToList();

                    var updaterGuids = updaterIds.Select(Guid.Parse).ToList();
                    var updaterNames = updaterGuids.Any()
                        ? await _context.Users.AsNoTracking()
                            .Where(u => updaterGuids.Contains(u.Id))
                            .Select(u => new { Id = u.Id.ToString(), u.FullName })
                            .ToDictionaryAsync(u => u.Id, u => u.FullName ?? "")
                        : new Dictionary<string, string>();

                    string Updater(string? id, string? fallback) =>
                        !string.IsNullOrEmpty(id) && updaterNames.TryGetValue(id, out var n) && !string.IsNullOrEmpty(n)
                        ? n : (fallback ?? "");

                    foreach (var t in doneTasks)
                    {
                        var lead = leadLookup.GetValueOrDefault(t.LeadId);
                        var who = Updater(t.UpdatedByUserId, Updater(t.CreatedByUserId, lead?.LeadAssigned));
                        var ts = t.DateUpdated ?? nowUtc;
                        raw.Add((ts, 3, new {
                            alertType = "activity_done", severity = "success", icon = "bi-check-circle-fill",
                            title = "Task Completed",
                            description = $"{who} completed task: {t.Subject ?? t.TaskName ?? "Untitled"}",
                            sdrName = who, leadId = (Guid?)t.LeadId,
                            leadNumber = lead?.LeadNumber, companyName = lead?.CompanyName,
                            timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                        }));
                    }

                    foreach (var m in doneMeetings)
                    {
                        var lead = leadLookup.GetValueOrDefault(m.LeadId);
                        var who = Updater(m.UpdatedByUserId, Updater(m.CreatedByUserId, lead?.LeadAssigned));
                        var ts = m.DateUpdated ?? nowUtc;
                        raw.Add((ts, 3, new {
                            alertType = "activity_done", severity = "success", icon = "bi-check-circle-fill",
                            title = "Meeting Completed",
                            description = $"{who} completed meeting: {m.Subject ?? "Untitled"}",
                            sdrName = who, leadId = (Guid?)m.LeadId,
                            leadNumber = lead?.LeadNumber, companyName = lead?.CompanyName,
                            timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                        }));
                    }

                    foreach (var c in doneCalls)
                    {
                        var lead = leadLookup.GetValueOrDefault(c.LeadId);
                        var who = Updater(c.UpdatedByUserId, Updater(c.CreatedByUserId, lead?.LeadAssigned));
                        var ts = c.DateUpdated ?? nowUtc;
                        raw.Add((ts, 3, new {
                            alertType = "activity_done", severity = "success", icon = "bi-check-circle-fill",
                            title = "Call Completed",
                            description = $"{who} completed call: {c.Subject ?? "Untitled"}",
                            sdrName = who, leadId = (Guid?)c.LeadId,
                            leadNumber = lead?.LeadNumber, companyName = lead?.CompanyName,
                            timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                        }));
                    }

                    // ── 6. Overdue activities (Count ALL for KPI, Take top 15 for alerts) ─────────────────────────────────────
                    // For KPI: Count ALL overdue activities (no period filter)
                    var totalOverdueTasksQuery = _context.Tasks.AsNoTracking()
                        .Where(t => companyLeadIds.Contains(t.LeadId) && t.IsActive && !t.IsDeleted
                                    && t.EndDate.HasValue && t.EndDate < nowUtc);
                    
                    var totalOverdueTasks = await totalOverdueTasksQuery.CountAsync();
                    
                    var totalOverdueMeetingsQuery = _context.Meetings.AsNoTracking()
                        .Where(m => companyLeadIds.Contains(m.LeadId) && m.IsActive && !m.IsDeleted
                                    && m.MeetingDate < nowUtc);

                    var totalOverdueMeetings = await totalOverdueMeetingsQuery.CountAsync();
                    
                    var totalOverdueActivitiesInPeriod = totalOverdueTasks + totalOverdueMeetings;

                    // Calculate total stale leads (leads with no activity in last 7 days) - optimized approach
                    var sevenDaysAgo = nowUtc.AddDays(-7);
                    
                    // Get leads with recent activity
                    var leadsWithRecentMeetings = await _context.Meetings
                        .Where(m => companyLeadIds.Contains(m.LeadId) && !m.IsDeleted && m.DateAdded >= sevenDaysAgo)
                        .Select(m => m.LeadId)
                        .Distinct()
                        .ToListAsync();
                        
                    var leadsWithRecentTasks = await _context.Tasks
                        .Where(t => companyLeadIds.Contains(t.LeadId) && !t.IsDeleted && t.DateAdded >= sevenDaysAgo)
                        .Select(t => t.LeadId)
                        .Distinct()
                        .ToListAsync();
                        
                    var leadsWithRecentCalls = await _context.Calls
                        .Where(c => companyLeadIds.Contains(c.LeadId) && !c.IsDeleted && c.DateAdded >= sevenDaysAgo)
                        .Select(c => c.LeadId)
                        .Distinct()
                        .ToListAsync();
                        
                    var leadsWithRecentEmails = await _context.EmailActivities
                        .Where(e => companyLeadIds.Contains(e.LeadId) && !e.IsDeleted && e.DateAdded >= sevenDaysAgo)
                        .Select(e => e.LeadId)
                        .Distinct()
                        .ToListAsync();
                        
                    var leadsWithRecentStageChanges = await _context.LeadStageHistories
                        .Where(h => companyLeadIds.Contains(h.LeadId) && h.ChangedAt >= sevenDaysAgo)
                        .Select(h => h.LeadId)
                        .Distinct()
                        .ToListAsync();
                    
                    // Combine all leads with recent activity
                    var leadsWithRecentActivity = leadsWithRecentMeetings
                        .Concat(leadsWithRecentTasks)
                        .Concat(leadsWithRecentCalls)
                        .Concat(leadsWithRecentEmails)
                        .Concat(leadsWithRecentStageChanges)
                        .Distinct()
                        .ToHashSet();
                    
                    // Count stale leads (open leads without recent activity and not created recently)
                    var totalStaleLeadsCount = companyLeadData
                        .Where(l => l.IsClosed != true && 
                                   !leadsWithRecentActivity.Contains(l.Id) &&
                                   (l.DateAdded == null || l.DateAdded < sevenDaysAgo))
                        .Count();
                        
                    // Update the totals
                    totalOverdueActivities = totalOverdueActivitiesInPeriod;
                    totalStaleLeads = totalStaleLeadsCount;

                    // For alerts: Only show recent overdue activities (with period filter)
                    var overdueTasksQuery = _context.Tasks.AsNoTracking()
                        .Where(t => companyLeadIds.Contains(t.LeadId) && t.IsActive && !t.IsDeleted
                                    && t.EndDate.HasValue && t.EndDate < nowUtc && t.EndDate >= fromUtc);
                    
                    var overdueTasks = await overdueTasksQuery
                        .OrderBy(t => t.EndDate).Take(15)
                        .Select(t => new { t.LeadId, t.Subject, t.TaskName, t.EndDate })
                        .ToListAsync();

                    var overdueMeetingsQuery = _context.Meetings.AsNoTracking()
                        .Where(m => companyLeadIds.Contains(m.LeadId) && m.IsActive && !m.IsDeleted
                                    && m.MeetingDate < nowUtc && m.MeetingDate >= fromUtc);

                    var overdueMeetings = await overdueMeetingsQuery
                        .OrderBy(m => m.MeetingDate).Take(15)
                        .Select(m => new { m.LeadId, m.Subject, m.MeetingDate })
                        .ToListAsync();

                    foreach (var t in overdueTasks)
                    {
                        var lead = leadLookup.GetValueOrDefault(t.LeadId);
                        var ts = t.EndDate ?? nowUtc;
                        alertCounts["overdue"]++;
                        raw.Add((ts, 1, new {
                            alertType = "overdue", severity = "danger", icon = "bi-alarm-fill",
                            title = "Overdue Task",
                            description = $"Task overdue for {lead?.LeadAssigned ?? "Unknown"}: {t.Subject ?? t.TaskName ?? "Untitled"}",
                            sdrName = lead?.LeadAssigned ?? "",
                            leadId = (Guid?)t.LeadId, leadNumber = lead?.LeadNumber, companyName = lead?.CompanyName,
                            timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                        }));
                    }

                    foreach (var m in overdueMeetings)
                    {
                        var lead = leadLookup.GetValueOrDefault(m.LeadId);
                        alertCounts["overdue"]++;
                        raw.Add((m.MeetingDate, 1, new {
                            alertType = "overdue", severity = "danger", icon = "bi-alarm-fill",
                            title = "Missed Meeting",
                            description = $"Meeting missed for {lead?.LeadAssigned ?? "Unknown"}: {m.Subject ?? "Untitled"}",
                            sdrName = lead?.LeadAssigned ?? "",
                            leadId = (Guid?)m.LeadId, leadNumber = lead?.LeadNumber, companyName = lead?.CompanyName,
                            timestamp = (string?)m.MeetingDate.ToString("o"), timeLabel = RelativeTime(m.MeetingDate, nowUtc)
                        }));
                    }
                }

                // ── 4 & 5. Leads created / updated in period (by all employees) ─
                var recentLeads = await _context.Leads
                    .AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && ((l.LeadAssignedUserId != null && allEmployeeGuids.Contains(l.LeadAssignedUserId.Value))
                                 || (l.LeadAssignedUserId == null && allEmployeeNames.Contains(l.LeadAssigned)))
                             && (l.DateAdded.HasValue && l.DateAdded >= fromUtc
                                 || l.DateUpdated.HasValue && l.DateUpdated >= fromUtc)
                             && (allEmployeeIdStrList.Contains(l.CreatedByUserId) ||
                                 allEmployeeIdStrList.Contains(l.UpdatedByUserId)))
                    .OrderByDescending(l => l.DateAdded)
                    .Take(40)
                    .Select(l => new { l.Id, l.LeadNumber, l.CompanyName, l.LeadAssigned, l.Amount,
                                       l.DateAdded, l.DateUpdated, l.CreatedByUserId, l.UpdatedByUserId })
                    .ToListAsync();

                foreach (var l in recentLeads)
                {
                    var isCreatedByEmployee = !string.IsNullOrEmpty(l.CreatedByUserId) && allEmployeeIdStrs.Contains(l.CreatedByUserId);
                    var isUpdatedByEmployee = !string.IsNullOrEmpty(l.UpdatedByUserId) && allEmployeeIdStrs.Contains(l.UpdatedByUserId);

                    if (l.DateAdded.HasValue && l.DateAdded.Value >= fromUtc && isCreatedByEmployee)
                    {
                        var ts = l.DateAdded.Value;
                        var isHighValue = (l.Amount ?? 0m) >= 100_000m;
                        raw.Add((ts, 3, new {
                            alertType = "lead_created", severity = "info",
                            icon = isHighValue ? "bi-star-fill" : "bi-plus-circle-fill",
                            title = isHighValue ? "High-Value Lead Created" : "Lead Created",
                            description = $"{l.LeadAssigned} created{(isHighValue ? $" a {l.Amount:N0} lead for" : " lead:")} {l.CompanyName ?? l.LeadNumber ?? "N/A"}",
                            sdrName = l.LeadAssigned, leadId = (Guid?)l.Id,
                            leadNumber = l.LeadNumber, companyName = l.CompanyName,
                            timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                        }));
                    }
                    else if (l.DateUpdated.HasValue && l.DateUpdated.Value >= fromUtc
                             && (!l.DateAdded.HasValue || l.DateAdded.Value < fromUtc)
                             && isUpdatedByEmployee)
                    {
                        var ts = l.DateUpdated.Value;
                        raw.Add((ts, 4, new {
                            alertType = "lead_updated", severity = "info", icon = "bi-pencil-fill",
                            title = "Lead Updated",
                            description = $"{l.LeadAssigned} updated lead: {l.CompanyName ?? l.LeadNumber ?? "N/A"}",
                            sdrName = l.LeadAssigned, leadId = (Guid?)l.Id,
                            leadNumber = l.LeadNumber, companyName = l.CompanyName,
                            timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                        }));
                    }
                }

                // ── 7. Win / Loss events ──────────────────────────────────────────
                var winLossLeads = await _context.Leads
                    .AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && ((l.LeadAssignedUserId != null && allEmployeeGuids.Contains(l.LeadAssignedUserId.Value))
                                 || (l.LeadAssignedUserId == null && allEmployeeNames.Contains(l.LeadAssigned)))
                             && l.IsClosed == true && l.ClosedDate.HasValue && l.ClosedDate >= fromUtc)
                    .OrderByDescending(l => l.ClosedDate)
                    .Take(20)
                    .Select(l => new { l.Id, l.LeadNumber, l.CompanyName, l.LeadAssigned, l.Amount, l.ClosedStatus, l.ClosedDate })
                    .ToListAsync();

                foreach (var l in winLossLeads)
                {
                    var status = l.ClosedStatus?.ToLower() ?? "";
                    var isWin = !(status.Contains("lost") || status.Contains("lose"));
                    var ts = l.ClosedDate!.Value;
                    var amtStr = (l.Amount ?? 0m) > 0 ? $" — {l.Amount:N0}" : "";
                    raw.Add((ts, 0, new {
                        alertType = isWin ? "deal_won" : "deal_lost",
                        severity = isWin ? "success" : "danger",
                        icon = isWin ? "bi-trophy-fill" : "bi-x-octagon-fill",
                        title = isWin ? "Deal Won!" : "Deal Lost",
                        description = $"{l.LeadAssigned} {(isWin ? "closed" : "lost")} {l.CompanyName ?? l.LeadNumber ?? "lead"}{amtStr}",
                        sdrName = l.LeadAssigned, leadId = (Guid?)l.Id,
                        leadNumber = l.LeadNumber, companyName = l.CompanyName,
                        timestamp = (string?)ts.ToString("o"), timeLabel = RelativeTime(ts, nowUtc)
                    }));
                }

                // Sort: priority tier first (0=critical), then newest first within tier
                var sortedAlerts = raw
                    .OrderBy(a => a.Pri)
                    .ThenByDescending(a => a.Ts)
                    .Select(a => a.Data)
                    .ToList();

                var result = new { 
                    success = true, 
                    alerts = sortedAlerts, 
                    totalCount = sortedAlerts.Count,
                    summary = new {
                        staleCount = alertCounts["stale"],
                        overdueCount = alertCounts["overdue"],
                        totalOverdueActivities = totalOverdueActivities,
                        totalStaleLeads = totalStaleLeads
                    }
                };
                var cacheDur = period == "monthly" ? TimeSpan.FromMinutes(15)
                             : period == "weekly" ? TimeSpan.FromMinutes(10)
                             : TimeSpan.FromMinutes(5);
                _cache.Set(cacheKey, result, cacheDur);
                return Json(result);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, alerts = new List<object>(), error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetManagerTeamActivityLog
        [HttpGet]
        public async Task<IActionResult> GetManagerTeamActivityLog(string period = "daily")
        {
            try
            {
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userIdClaim, out var managerId))
                    return Json(new { success = false, logs = new List<object>() });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, logs = new List<object>() });

                var roundedMin = (DateTime.UtcNow.Minute / 5) * 5;
                var cacheKey = $"TeamActLog_{managerId}_{companyId}_{period}_{DateTime.UtcNow:yyyyMMddHH}{roundedMin:D2}";
                if (_cache.TryGetValue(cacheKey, out var cached))
                    return Json(cached);

                var sdrIds = await _context.ManagerSdrAssignments
                    .AsNoTracking()
                    .Where(a => a.ManagerUserId == managerId && a.CompanyId == companyId)
                    .Select(a => a.SdrUserId)
                    .ToListAsync();

                // Debug: Log the number of SDRs found
                Console.WriteLine($"[TeamActivityLog] Manager {managerId} has {sdrIds.Count} SDRs assigned");

                if (!sdrIds.Any())
                {
                    var empty = new { success = true, logs = new List<object>(), totalCount = 0, debug = "No SDRs assigned to this manager" };
                    _cache.Set(cacheKey, empty, TimeSpan.FromMinutes(3));
                    return Json(empty);
                }

                var sdrUsers = await _context.Users
                    .AsNoTracking()
                    .Where(u => sdrIds.Contains(u.Id) && u.IsActive && !u.IsDeleted)
                    .Select(u => new { u.Id, Name = u.FullName ?? u.ContactEmail ?? "", u.LastLoginDate })
                    .ToListAsync();

                // Debug: Log SDR names
                Console.WriteLine($"[TeamActivityLog] Found {sdrUsers.Count} active SDRs: {string.Join(", ", sdrUsers.Select(s => s.Name))}");

                var sdrIdToName  = sdrUsers.ToDictionary(u => u.Id, u => u.Name);
                var sdrIdStrs    = sdrUsers.Select(u => u.Id.ToString()).ToList();
                var teamSdrNames = sdrUsers.Select(u => u.Name).Where(n => !string.IsNullOrEmpty(n)).ToList();

                var nowUtc  = DateTime.UtcNow;
                var fromUtc = period == "monthly" ? nowUtc.AddDays(-30)
                            : period == "weekly"  ? nowUtc.AddDays(-7)
                            : nowUtc.AddDays(-1);

                var logs = new List<(DateTime Ts, object Data)>();

                // 1. Stage changes from LeadStageHistory
                var stageChanges = await _context.LeadStageHistories
                    .AsNoTracking()
                    .Include(h => h.Lead)
                    .Where(h => h.CompanyId == companyId
                             && h.ChangedAt >= fromUtc
                             && (sdrIdStrs.Contains(h.ChangedByUserId) || (string.IsNullOrEmpty(h.ChangedByUserId) && teamSdrNames.Contains(h.ChangedByUserName))))
                    .OrderByDescending(h => h.ChangedAt)
                    .Take(60)
                    .ToListAsync();

                foreach (var h in stageChanges)
                {
                    var who = h.ChangedByUserName
                        ?? (h.ChangedByUserId != null && Guid.TryParse(h.ChangedByUserId, out var uid2)
                            && sdrIdToName.TryGetValue(uid2, out var n2) ? n2 : "Unknown");
                    var stageTo = h.ToStageName ?? $"stage {h.ToStage}";
                    logs.Add((h.ChangedAt, new {
                        actor      = who,
                        action     = $"moved lead to \"{stageTo}\"",
                        detail     = !string.IsNullOrEmpty(h.FromStageName) ? $"from \"{h.FromStageName}\"" : (string?)null,
                        icon       = "bi-arrow-right-circle-fill",
                        iconClass  = "update",
                        entityType = "Lead",
                        entityId   = h.LeadId,
                        leadNumber = h.Lead?.LeadNumber,
                        timeLabel  = RelativeTime(h.ChangedAt, nowUtc),
                        timestamp  = h.ChangedAt.ToString("o")
                    }));
                }

                // 2. Leads created by team SDRs
                var createdLeads = await _context.Leads
                    .AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && l.DateAdded.HasValue && l.DateAdded >= fromUtc
                             && sdrIdStrs.Contains(l.CreatedByUserId))
                    .OrderByDescending(l => l.DateAdded)
                    .Take(40)
                    .Select(l => new { l.Id, l.LeadNumber, l.CompanyName, l.LeadAssigned, l.DateAdded, l.CreatedByUserId })
                    .ToListAsync();

                var createdLeadIds = createdLeads.Select(l => l.Id).ToHashSet();
                foreach (var l in createdLeads)
                {
                    var who = l.LeadAssigned
                        ?? (l.CreatedByUserId != null && Guid.TryParse(l.CreatedByUserId, out var uid3)
                            && sdrIdToName.TryGetValue(uid3, out var n3) ? n3 : "Unknown");
                    logs.Add((l.DateAdded!.Value, new {
                        actor      = who,
                        action     = $"created lead {l.LeadNumber ?? ""}".Trim(),
                        detail     = l.CompanyName,
                        icon       = "bi-plus-circle-fill",
                        iconClass  = "create",
                        entityType = "Lead",
                        entityId   = l.Id,
                        leadNumber = l.LeadNumber,
                        timeLabel  = RelativeTime(l.DateAdded.Value, nowUtc),
                        timestamp  = l.DateAdded.Value.ToString("o")
                    }));
                }

                // 3. Leads updated by team SDRs (skip ones just created in same window)
                var updatedLeads = await _context.Leads
                    .AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && l.DateUpdated.HasValue && l.DateUpdated >= fromUtc
                             && sdrIdStrs.Contains(l.UpdatedByUserId))
                    .OrderByDescending(l => l.DateUpdated)
                    .Take(50)
                    .Select(l => new { l.Id, l.LeadNumber, l.CompanyName, l.LeadAssigned, l.DateUpdated, l.UpdatedByUserId })
                    .ToListAsync();

                foreach (var l in updatedLeads)
                {
                    if (createdLeadIds.Contains(l.Id)) continue;
                    var who = l.LeadAssigned
                        ?? (l.UpdatedByUserId != null && Guid.TryParse(l.UpdatedByUserId, out var uid4)
                            && sdrIdToName.TryGetValue(uid4, out var n4) ? n4 : "Unknown");
                    logs.Add((l.DateUpdated!.Value, new {
                        actor      = who,
                        action     = $"updated lead {l.LeadNumber ?? ""}".Trim(),
                        detail     = l.CompanyName,
                        icon       = "bi-pencil-fill",
                        iconClass  = "update",
                        entityType = "Lead",
                        entityId   = l.Id,
                        leadNumber = l.LeadNumber,
                        timeLabel  = RelativeTime(l.DateUpdated.Value, nowUtc),
                        timestamp  = l.DateUpdated.Value.ToString("o")
                    }));
                }

                // 4. Login events from User.LastLoginDate (most recent login per SDR within period)
                foreach (var sdr in sdrUsers)
                {
                    if (sdr.LastLoginDate.HasValue && sdr.LastLoginDate.Value >= fromUtc)
                    {
                        logs.Add((sdr.LastLoginDate.Value, new {
                            actor      = sdr.Name,
                            action     = "logged in",
                            detail     = (string?)null,
                            icon       = "bi-box-arrow-in-right",
                            iconClass  = "login",
                            entityType = "Auth",
                            entityId   = (Guid?)null,
                            leadNumber = (string?)null,
                            timeLabel  = RelativeTime(sdr.LastLoginDate.Value, nowUtc),
                            timestamp  = sdr.LastLoginDate.Value.ToString("o")
                        }));
                    }
                }

                var sorted = logs.OrderByDescending(l => l.Ts).Take(100).Select(l => l.Data).ToList<object>();
                
                // Debug: Log activity counts
                Console.WriteLine($"[TeamActivityLog] Total activities found: {sorted.Count} (stage changes: {stageChanges.Count}, created: {createdLeads.Count}, updated: {updatedLeads.Count})");
                
                var result = new { success = true, logs = sorted, totalCount = sorted.Count };
                var dur = period == "monthly" ? TimeSpan.FromMinutes(10)
                        : period == "weekly"  ? TimeSpan.FromMinutes(5)
                        : TimeSpan.FromMinutes(3);
                _cache.Set(cacheKey, result, dur);
                return Json(result);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, logs = new List<object>(), error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetManagerStaleLeads
        [HttpGet]
        public async Task<IActionResult> GetManagerStaleLeads(int staleDays = 3)
        {
            try
            {
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userIdClaim, out var managerId))
                    return Json(new { success = false, leads = new List<object>() });

                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false, leads = new List<object>() });

                var roundedMin = (DateTime.UtcNow.Minute / 5) * 5;
                var cacheKey = $"StaleLeads_{managerId}_{companyId}_{staleDays}_{DateTime.UtcNow:yyyyMMddHH}{roundedMin:D2}";
                if (_cache.TryGetValue(cacheKey, out var cached))
                    return Json(cached);

                var teamSdrs = await GetTeamSdrAsync(managerId, companyId);
                if (!teamSdrs.Any())
                {
                    var empty = new { success = true, leads = new List<object>(), totalCount = 0 };
                    _cache.Set(cacheKey, empty, TimeSpan.FromMinutes(5));
                    return Json(empty);
                }

                var teamSdrIds   = teamSdrs.Select(s => s.Id).ToList();
                var teamSdrNames = teamSdrs.Select(s => s.Name).ToList();

                var nowUtc         = DateTime.UtcNow;
                var staleThreshold = nowUtc.AddDays(-staleDays);

                var staleLeads = await _context.Leads
                    .AsNoTracking()
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted
                                && l.CompanyId == companyId
                                && ((l.LeadAssignedUserId != null && teamSdrIds.Contains(l.LeadAssignedUserId.Value))
                                    || (l.LeadAssignedUserId == null && teamSdrNames.Contains(l.LeadAssigned)))
                                && l.IsClosed != true
                                && (l.CurrentStageEnteredAt.HasValue
                                    ? l.CurrentStageEnteredAt <= staleThreshold
                                    : l.DateAdded.HasValue && l.DateAdded <= staleThreshold))
                    .OrderBy(l => l.CurrentStageEnteredAt ?? l.DateAdded)
                    .Take(60)
                    .ToListAsync();

                var leadItems = staleLeads.Select(l =>
                {
                    var stuckSince = l.CurrentStageEnteredAt ?? l.DateAdded ?? nowUtc;
                    var daysStuck  = Math.Max(0, (int)(nowUtc - stuckSince).TotalDays);
                    var stageName  = GetStageName(l.Pipeline, l.CurrentStage);
                    return new
                    {
                        id         = l.Id,
                        leadNumber = l.LeadNumber,
                        companyName = l.CompanyName,
                        sdrName    = l.LeadAssigned ?? "",
                        stageName,
                        amount     = l.Amount ?? 0m,
                        daysStuck,
                        severity   = daysStuck >= 10 ? "critical" : daysStuck >= 5 ? "warn" : "mild"
                    };
                }).ToList<object>();

                var result = new { success = true, leads = leadItems, totalCount = leadItems.Count };
                _cache.Set(cacheKey, result, TimeSpan.FromMinutes(5));
                return Json(result);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, leads = new List<object>(), error = ex.Message });
            }
        }

        // API: GET /Dashboard/GetConversionFunnel
        [HttpGet]
        public async Task<IActionResult> GetConversionFunnel(
            string? employeeName = null,
            DateTime? startDate = null,
            DateTime? endDate = null)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false });

                var query = _context.Leads
                    .AsNoTracking()
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId);

                if (!string.IsNullOrEmpty(employeeName))
                    query = query.Where(l => l.LeadAssigned == employeeName);

                if (startDate.HasValue)
                    query = query.Where(l => l.DateAdded >= startDate);

                if (endDate.HasValue)
                    query = query.Where(l => l.DateAdded <= endDate.Value.AddDays(1));

                var leads = await query
                    .Select(l => new {
                        l.CurrentStage,
                        PipelineStage = l.Pipeline != null ? l.Pipeline.Stage : null
                    })
                    .ToListAsync();

                var stageCounts = leads
                    .GroupBy(l => {
                        if (string.IsNullOrEmpty(l.PipelineStage)) return "No Stage";
                        var stages = l.PipelineStage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                            return stages[l.CurrentStage].Trim();
                        return "No Stage";
                    })
                    .Select(g => new { stage = g.Key, count = g.Count() })
                    .OrderByDescending(x => x.count)
                    .ToList();

                return Json(new { success = true, data = stageCounts, total = leads.Count });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // API: GET /Dashboard/GetSDRLeaderboard
        [HttpGet]
        public async Task<IActionResult> GetSDRLeaderboard()
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out var companyId))
                    return Json(new { success = false });

                var dhakaToday = ToDhakaTime(DateTime.UtcNow).Date;
                var weekStart = dhakaToday.AddDays(-(int)dhakaToday.DayOfWeek);
                var weekEnd = weekStart.AddDays(7);

                var sdrs = await _context.Users
                    .AsNoTracking()
                    .Where(u => !u.IsDeleted && u.IsActive && u.CompanyId == companyId
                             && u.Role == UserRole.SDR)
                    .Select(u => new { u.Id, Name = u.FullName ?? u.ContactEmail ?? "" })
                    .Where(u => !string.IsNullOrEmpty(u.Name))
                    .ToListAsync();

                if (!sdrs.Any())
                    return Json(new { success = true, data = new List<object>() });

                var sdrNames = sdrs.Select(s => s.Name).ToList();
                var sdrIdStrs = sdrs.Select(s => s.Id.ToString()).ToList();

                var leadInfo = await _context.Leads
                    .AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId
                             && sdrNames.Contains(l.LeadAssigned))
                    .Include(l => l.Pipeline)
                    .Select(l => new {
                        l.Id,
                        l.LeadAssigned,
                        l.Amount,
                        l.Discount,
                        l.IsClosed,
                        l.ClosedStatus,
                        l.ClosedDate,
                        l.CurrentStage,
                        PipelineStage = l.Pipeline != null ? l.Pipeline.Stage : null,
                        l.DateAdded
                    })
                    .ToListAsync();

                var leadIds = leadInfo.Select(l => l.Id).ToList();

                var weekMeetings = await _context.Meetings
                    .AsNoTracking()
                    .Where(m => leadIds.Contains(m.LeadId) && !m.IsDeleted
                             && m.DateAdded >= weekStart && m.DateAdded < weekEnd)
                    .GroupBy(m => m.LeadId)
                    .Select(g => new { LeadId = g.Key, Count = g.Count() })
                    .ToListAsync();

                var weekTasks = await _context.Tasks
                    .AsNoTracking()
                    .Where(t => leadIds.Contains(t.LeadId) && !t.IsDeleted
                             && t.DateAdded >= weekStart && t.DateAdded < weekEnd)
                    .GroupBy(t => t.LeadId)
                    .Select(g => new { LeadId = g.Key, Count = g.Count() })
                    .ToListAsync();

                var weekCalls = await _context.Calls
                    .AsNoTracking()
                    .Where(c => leadIds.Contains(c.LeadId) && !c.IsDeleted
                             && c.DateAdded >= weekStart && c.DateAdded < weekEnd)
                    .GroupBy(c => c.LeadId)
                    .Select(g => new { LeadId = g.Key, Count = g.Count() })
                    .ToListAsync();

                var weekLocations = await _context.Locations
                    .AsNoTracking()
                    .Where(l => leadIds.Contains(l.LeadId) && !l.IsDeleted
                             && l.DateAdded >= weekStart && l.DateAdded < weekEnd)
                    .GroupBy(l => l.LeadId)
                    .Select(g => new { LeadId = g.Key, Count = g.Count() })
                    .ToListAsync();

                var weekStageChanges = await _context.LeadStageHistories
                    .AsNoTracking()
                    .Where(h => h.CompanyId == companyId
                             && sdrIdStrs.Contains(h.ChangedByUserId)
                             && h.ChangedAt >= weekStart && h.ChangedAt < weekEnd)
                    .GroupBy(h => h.ChangedByUserId)
                    .Select(g => new { UserId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.UserId, x => x.Count);

                var meetingMap = weekMeetings.ToDictionary(x => x.LeadId, x => x.Count);
                var taskMap    = weekTasks.ToDictionary(x => x.LeadId, x => x.Count);
                var callMap    = weekCalls.ToDictionary(x => x.LeadId, x => x.Count);
                var locMap     = weekLocations.ToDictionary(x => x.LeadId, x => x.Count);

                var leaderboard = sdrs.Select(sdr => {
                    var myLeads = leadInfo.Where(l => l.LeadAssigned == sdr.Name).ToList();
                    var myLeadIds = myLeads.Select(l => l.Id).ToHashSet();

                    int activities = myLeadIds.Sum(id =>
                        (meetingMap.TryGetValue(id, out var m) ? m : 0) +
                        (taskMap.TryGetValue(id, out var t) ? t : 0) +
                        (callMap.TryGetValue(id, out var c) ? c : 0) +
                        (locMap.TryGetValue(id, out var l) ? l : 0));

                    int stageChanges = weekStageChanges.TryGetValue(sdr.Id.ToString(), out var sc) ? sc : 0;

                    var closedWins = myLeads.Where(l => {
                        if (string.IsNullOrEmpty(l.PipelineStage)) return false;
                        var stages = l.PipelineStage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        var isLast = l.CurrentStage == stages.Length - 1;
                        var fullName = isLast && l.IsClosed == true && !string.IsNullOrEmpty(l.ClosedStatus)
                            ? $"{stages[l.CurrentStage].Trim()} ({l.ClosedStatus})"
                            : stages.ElementAtOrDefault(l.CurrentStage)?.Trim() ?? "";
                        return fullName.Contains("Win", StringComparison.OrdinalIgnoreCase);
                    }).ToList();

                    var totalRevenue = closedWins
                        .Where(l => l.ClosedDate >= weekStart && l.ClosedDate < weekEnd)
                        .Sum(l => (l.Amount ?? 0) - (l.Discount ?? 0));

                    int weekWins = closedWins.Count(l => l.ClosedDate >= weekStart && l.ClosedDate < weekEnd);
                    int score = activities + (stageChanges * 3) + (weekWins * 10);

                    return new {
                        name = sdr.Name,
                        score,
                        activities,
                        stageChanges,
                        weekWins,
                        totalRevenue,
                        totalLeads = myLeads.Count
                    };
                })
                .Where(x => x.score > 0 || x.totalLeads > 0)
                .OrderByDescending(x => x.score)
                .Take(10)
                .ToList();

                return Json(new { success = true, data = leaderboard });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        private static string RelativeTime(DateTime tsUtc, DateTime nowUtc)
        {
            var diff = nowUtc - tsUtc;
            if (diff.TotalSeconds < 60)  return "just now";
            if (diff.TotalMinutes < 60)  return $"{(int)diff.TotalMinutes}m ago";
            if (diff.TotalHours   < 24)  return $"{(int)diff.TotalHours}h ago";
            if (diff.TotalDays    < 7)   return $"{(int)diff.TotalDays}d ago";
            return $"{(int)(diff.TotalDays / 7)}w ago";
        }

        // API: GET /Dashboard/GetUserLeadAmountSummary
        // Returns per-user breakdown: myLeads amount (assigned to them) + delegated amount (created by them, assigned to others)
        [HttpGet]
        public async Task<IActionResult> GetUserLeadAmountSummary()
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (!Guid.TryParse(companyIdClaim, out Guid companyId))
                    return Json(new { success = false, message = "Company not found" });

                var leads = await _context.Leads
                    .AsNoTracking()
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.CompanyId == companyId)
                    .Select(l => new {
                        l.Id, l.LeadNumber, l.CompanyName, l.ProductName,
                        l.LeadAssigned, l.CreatedByUserId, l.Amount,
                        PipelineStage = l.Pipeline != null ? l.Pipeline.Stage : null,
                        l.CurrentStage, l.IsClosed, l.ClosedStatus
                    })
                    .ToListAsync();

                var users = await _context.Users
                    .AsNoTracking()
                    .Where(u => u.CompanyId == companyId && u.IsActive && !u.IsDeleted)
                    .Select(u => new { u.Id, u.FullName })
                    .ToListAsync();

                var userIdToName = users.ToDictionary(u => u.Id.ToString(), u => u.FullName ?? "Unknown");

                string GetStage(string? pipelineStage, int currentStage, bool? isClosed, string? closedStatus)
                {
                    if (string.IsNullOrEmpty(pipelineStage)) return "";
                    var stages = pipelineStage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    if (currentStage < 0 || currentStage >= stages.Length) return "";
                    var name = stages[currentStage].Trim();
                    if (currentStage == stages.Length - 1 && isClosed == true && !string.IsNullOrEmpty(closedStatus))
                        return $"{name} ({closedStatus})";
                    return name;
                }

                var result = users.Select(u => {
                    var userName = u.FullName ?? "Unknown";

                    var ownLeads = leads
                        .Where(l => l.LeadAssigned == userName)
                        .Select(l => new {
                            leadNumber = l.LeadNumber ?? "",
                            companyName = l.CompanyName ?? "",
                            productName = l.ProductName ?? "",
                            stage = GetStage(l.PipelineStage, l.CurrentStage, l.IsClosed, l.ClosedStatus),
                            amount = (double)(l.Amount ?? 0)
                        }).ToList();

                    var delegatedLeads = leads
                        .Where(l => l.CreatedByUserId == u.Id.ToString() && l.LeadAssigned != userName)
                        .Select(l => new {
                            leadNumber = l.LeadNumber ?? "",
                            companyName = l.CompanyName ?? "",
                            productName = l.ProductName ?? "",
                            stage = GetStage(l.PipelineStage, l.CurrentStage, l.IsClosed, l.ClosedStatus),
                            amount = (double)(l.Amount ?? 0)
                        }).ToList();

                    return new {
                        userId = u.Id,
                        userName,
                        myLeads = ownLeads.Sum(l => l.amount),
                        myLeadsCount = ownLeads.Count,
                        delegated = delegatedLeads.Sum(l => l.amount),
                        delegatedCount = delegatedLeads.Count,
                        ownLeadsList = ownLeads,
                        delegatedLeadsList = delegatedLeads
                    };
                })
                .Where(u => u.myLeadsCount > 0 || u.delegatedCount > 0)
                .OrderByDescending(u => u.myLeads + u.delegated)
                .ToList();

                return Json(new { success = true, data = result });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

    }
}
