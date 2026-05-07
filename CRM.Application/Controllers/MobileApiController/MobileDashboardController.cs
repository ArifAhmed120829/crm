using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Security.Claims;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CRM.Application.Controllers.MobileApi
{
    [ApiController]
    [Route("api/mobile/dashboard")]
    [Produces("application/json")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class MobileDashboardController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;

        public MobileDashboardController(AppDbContext context, IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
        }

        private string? GetUserName() => User.FindFirst("name")?.Value;
        private string GetUserRole() => User.FindFirst("role")?.Value ?? "";
        private Guid? GetCompanyId() =>
            Guid.TryParse(User.FindFirst("cid")?.Value, out var id) ? id : null;

        private static DateTime ToDhakaTime(DateTime utc) =>
            TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.FindSystemTimeZoneById("Bangladesh Standard Time"));

        /// <summary>Get summary stats for dashboard (total leads, active, closed, won revenue)</summary>
        [HttpGet("stats")]
        public async Task<IActionResult> GetStats([FromQuery] DateTime? startDate = null, [FromQuery] DateTime? endDate = null)
        {
            try
            {
                var companyId = GetCompanyId();
                var role = GetUserRole();
                var userName = GetUserName();

                var query = _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId))
                    .AsQueryable();

                if (role == "SDR")
                    query = query.Where(l => l.LeadAssigned == userName);

                var leads = await query.ToListAsync();

                var totalLeads = leads.Count;
                var activeLeads = leads.Count(l =>
                {
                    if (l.Pipeline?.Stage == null) return true;
                    var stages = l.Pipeline.Stage.Split(',');
                    return !(l.CurrentStage == stages.Length - 1 && l.IsClosed == true);
                });
                var closedWon = leads.Count(l => l.LeadStatus == CRM.Core.Enums.LeadStatus.ClosedWon);
                var closedLost = leads.Count(l => l.LeadStatus == CRM.Core.Enums.LeadStatus.ClosedLost);
                var totalRevenue = leads.Where(l => l.LeadStatus == CRM.Core.Enums.LeadStatus.ClosedWon).Sum(l => l.Amount ?? 0);

                // Today's activities
                var today = ToDhakaTime(DateTime.UtcNow).Date;
                var leadIds = leads.Select(l => l.Id).ToList();

                var todayMeetings = await _context.Meetings
                    .Where(m => leadIds.Contains(m.LeadId) && !m.IsDeleted)
                    .CountAsync(m => m.MeetingDate.Date == today);

                var todayTasks = await _context.Tasks
                    .Where(t => leadIds.Contains(t.LeadId) && !t.IsDeleted && t.EndDate.HasValue)
                    .CountAsync(t => t.EndDate!.Value.Date == today);

                return Ok(new
                {
                    success = true,
                    data = new
                    {
                        totalLeads,
                        activeLeads,
                        closedWon,
                        closedLost,
                        totalRevenue,
                        todayMeetings,
                        todayTasks
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get SDR-specific dashboard stats</summary>
        [HttpGet("sdr-stats")]
        public async Task<IActionResult> GetSdrStats()
        {
            try
            {
                var userName = GetUserName();
                var companyId = GetCompanyId();

                if (string.IsNullOrEmpty(userName))
                    return Unauthorized(new { success = false, message = "User not found" });

                var leads = await _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && l.LeadAssigned == userName && (companyId == null || l.CompanyId == companyId))
                    .ToListAsync();

                var totalLeads = leads.Count;
                var activeLeads = leads.Count(l =>
                {
                    if (l.Pipeline?.Stage == null) return true;
                    var stages = l.Pipeline.Stage.Split(',');
                    return !(l.CurrentStage == stages.Length - 1 && l.IsClosed == true);
                });
                var closedLeads = totalLeads - activeLeads;

                var leadIds = leads.Select(l => l.Id).ToList();
                var today = ToDhakaTime(DateTime.UtcNow).Date;

                var todayActivities = await _context.Meetings
                    .Where(m => leadIds.Contains(m.LeadId) && !m.IsDeleted && m.MeetingDate.Date == today)
                    .CountAsync();

                return Ok(new
                {
                    success = true,
                    data = new { totalLeads, activeLeads, closedLeads, todayActivities }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get lead funnel data by pipeline stages</summary>
        [HttpGet("lead-funnel")]
        public async Task<IActionResult> GetLeadFunnel([FromQuery] DateTime? startDate = null, [FromQuery] DateTime? endDate = null)
        {
            try
            {
                var companyId = GetCompanyId();
                var role = GetUserRole();
                var userName = GetUserName();

                var query = _context.Leads
                    .Include(l => l.Pipeline)
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId))
                    .AsQueryable();

                if (role == "SDR") query = query.Where(l => l.LeadAssigned == userName);
                if (startDate.HasValue) query = query.Where(l => l.StartDate >= startDate);
                if (endDate.HasValue) query = query.Where(l => l.StartDate <= endDate);

                var leads = await query.ToListAsync();

                var funnelData = leads
                    .GroupBy(l =>
                    {
                        if (l.Pipeline?.Stage == null) return "No Stage";
                        var stages = l.Pipeline.Stage.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        if (l.CurrentStage >= 0 && l.CurrentStage < stages.Length)
                            return stages[l.CurrentStage].Trim();
                        return "Unknown";
                    })
                    .Select(g => new { stage = g.Key, count = g.Count(), revenue = g.Sum(l => l.Amount ?? 0) })
                    .OrderByDescending(x => x.count)
                    .ToList();

                return Ok(new { success = true, data = funnelData });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get lead trend data over time</summary>
        [HttpGet("lead-trend")]
        public async Task<IActionResult> GetLeadTrend(
            [FromQuery] string period = "month",
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
        {
            try
            {
                var companyId = GetCompanyId();
                var role = GetUserRole();
                var userName = GetUserName();

                var query = _context.Leads
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId))
                    .AsQueryable();

                if (role == "SDR") query = query.Where(l => l.LeadAssigned == userName);
                if (startDate.HasValue) query = query.Where(l => l.DateAdded >= startDate);
                if (endDate.HasValue) query = query.Where(l => l.DateAdded <= endDate);

                var leads = await query.Select(l => new { l.DateAdded, l.Amount, l.LeadStatus }).ToListAsync();

                var trendData = period switch
                {
                    "week" => leads.GroupBy(l => l.DateAdded.HasValue
                            ? $"{l.DateAdded.Value.Year}-W{System.Globalization.ISOWeek.GetWeekOfYear(l.DateAdded.Value)}"
                            : "Unknown")
                        .Select(g => new { label = g.Key, count = g.Count(), revenue = g.Sum(x => x.Amount ?? 0) })
                        .OrderBy(x => x.label).ToList<object>(),

                    "year" => leads.GroupBy(l => l.DateAdded?.Year.ToString() ?? "Unknown")
                        .Select(g => new { label = g.Key, count = g.Count(), revenue = g.Sum(x => x.Amount ?? 0) })
                        .OrderBy(x => x.label).ToList<object>(),

                    _ => leads.GroupBy(l => l.DateAdded.HasValue
                            ? $"{l.DateAdded.Value.Year}-{l.DateAdded.Value.Month:D2}"
                            : "Unknown")
                        .Select(g => new { label = g.Key, count = g.Count(), revenue = g.Sum(x => x.Amount ?? 0) })
                        .OrderBy(x => x.label).ToList<object>()
                };

                return Ok(new { success = true, data = trendData });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get lead source breakdown</summary>
        [HttpGet("lead-sources")]
        public async Task<IActionResult> GetLeadSources([FromQuery] DateTime? startDate = null, [FromQuery] DateTime? endDate = null)
        {
            try
            {
                var companyId = GetCompanyId();
                var role = GetUserRole();
                var userName = GetUserName();

                var query = _context.Leads
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId))
                    .AsQueryable();

                if (role == "SDR") query = query.Where(l => l.LeadAssigned == userName);
                if (startDate.HasValue) query = query.Where(l => l.StartDate >= startDate);
                if (endDate.HasValue) query = query.Where(l => l.StartDate <= endDate);

                var data = await query
                    .GroupBy(l => l.LeadSource ?? "Unknown")
                    .Select(g => new { source = g.Key, count = g.Count() })
                    .OrderByDescending(x => x.count)
                    .ToListAsync();

                return Ok(new { success = true, data });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get revenue analysis</summary>
        [HttpGet("revenue")]
        public async Task<IActionResult> GetRevenue([FromQuery] DateTime? startDate = null, [FromQuery] DateTime? endDate = null)
        {
            try
            {
                var companyId = GetCompanyId();
                var role = GetUserRole();
                var userName = GetUserName();

                var query = _context.Leads
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId))
                    .AsQueryable();

                if (role == "SDR") query = query.Where(l => l.LeadAssigned == userName);
                if (startDate.HasValue) query = query.Where(l => l.ClosedDate >= startDate);
                if (endDate.HasValue) query = query.Where(l => l.ClosedDate <= endDate);

                var wonLeads = await query
                    .Where(l => l.LeadStatus == CRM.Core.Enums.LeadStatus.ClosedWon)
                    .Select(l => new { l.Amount, l.ClosedDate, l.CompanyName })
                    .ToListAsync();

                var totalRevenue = wonLeads.Sum(l => l.Amount ?? 0);
                var monthlyRevenue = wonLeads
                    .Where(l => l.ClosedDate.HasValue)
                    .GroupBy(l => $"{l.ClosedDate!.Value.Year}-{l.ClosedDate.Value.Month:D2}")
                    .Select(g => new { month = g.Key, revenue = g.Sum(x => x.Amount ?? 0), count = g.Count() })
                    .OrderBy(x => x.month)
                    .ToList();

                return Ok(new { success = true, data = new { totalRevenue, monthlyRevenue } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get lead assignment breakdown by user</summary>
        [HttpGet("lead-assignment")]
        public async Task<IActionResult> GetLeadAssignment([FromQuery] DateTime? startDate = null, [FromQuery] DateTime? endDate = null)
        {
            try
            {
                var companyId = GetCompanyId();

                var query = _context.Leads
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId))
                    .AsQueryable();

                if (startDate.HasValue) query = query.Where(l => l.StartDate >= startDate);
                if (endDate.HasValue) query = query.Where(l => l.StartDate <= endDate);

                var data = await query
                    .GroupBy(l => l.LeadAssigned ?? "Unassigned")
                    .Select(g => new
                    {
                        assignedTo = g.Key,
                        totalLeads = g.Count(),
                        wonLeads = g.Count(l => l.LeadStatus == CRM.Core.Enums.LeadStatus.ClosedWon),
                        totalRevenue = g.Where(l => l.LeadStatus == CRM.Core.Enums.LeadStatus.ClosedWon).Sum(l => l.Amount ?? 0)
                    })
                    .OrderByDescending(x => x.totalLeads)
                    .ToListAsync();

                return Ok(new { success = true, data });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get today's activities summary</summary>
        [HttpGet("today-activities")]
        public async Task<IActionResult> GetTodayActivities()
        {
            try
            {
                var companyId = GetCompanyId();
                var role = GetUserRole();
                var userName = GetUserName();
                var today = ToDhakaTime(DateTime.UtcNow).Date;

                var leadQuery = _context.Leads
                    .Where(l => !l.IsDeleted && (companyId == null || l.CompanyId == companyId));

                if (role == "SDR") leadQuery = leadQuery.Where(l => l.LeadAssigned == userName);

                var leadIds = await leadQuery.Select(l => l.Id).ToListAsync();

                var meetings = await _context.Meetings
                    .Where(m => leadIds.Contains(m.LeadId) && !m.IsDeleted && m.MeetingDate.Date == today)
                    .Select(m => new { m.Id, type = "Meeting", subject = m.Subject, time = (DateTime?)m.MeetingDate, m.LeadId })
                    .ToListAsync();

                var tasks = await _context.Tasks
                    .Where(t => leadIds.Contains(t.LeadId) && !t.IsDeleted && t.EndDate.HasValue && t.EndDate.Value.Date == today)
                    .Select(t => new { t.Id, type = "Task", subject = t.Subject ?? t.TaskName, time = t.EndDate, t.LeadId })
                    .ToListAsync();

                var calls = await _context.Calls
                    .Where(c => leadIds.Contains(c.LeadId) && !c.IsDeleted && c.CallDate.Date == today)
                    .Select(c => new { c.Id, type = "Call", subject = c.Subject, time = (DateTime?)c.CallDate, c.LeadId })
                    .ToListAsync();

                var all = meetings.Cast<object>().Concat(tasks).Concat(calls).ToList();

                return Ok(new { success = true, total = all.Count, data = all });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get deal funnel data</summary>
        [HttpGet("deal-funnel")]
        public async Task<IActionResult> GetDealFunnel([FromQuery] DateTime? startDate = null, [FromQuery] DateTime? endDate = null)
        {
            try
            {
                var companyId = GetCompanyId();

                var query = _context.Deals
                    .Where(d => !d.IsDeleted && (companyId == null || d.CompanyId == companyId))
                    .AsQueryable();

                if (startDate.HasValue) query = query.Where(d => d.StartDate >= startDate);
                if (endDate.HasValue) query = query.Where(d => d.StartDate <= endDate);

                var data = await query
                    .GroupBy(d => d.Stage ?? "Unknown")
                    .Select(g => new { stage = g.Key, count = g.Count() })
                    .OrderByDescending(x => x.count)
                    .ToListAsync();

                return Ok(new { success = true, data });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get campaign performance summary</summary>
        [HttpGet("campaign-performance")]
        public async Task<IActionResult> GetCampaignPerformance([FromQuery] DateTime? startDate = null, [FromQuery] DateTime? endDate = null)
        {
            try
            {
                var companyId = GetCompanyId();

                var query = _context.Leads
                    .Where(l => !l.IsDeleted && !string.IsNullOrEmpty(l.CampaignName) && (companyId == null || l.CompanyId == companyId))
                    .AsQueryable();

                if (startDate.HasValue) query = query.Where(l => l.StartDate >= startDate);
                if (endDate.HasValue) query = query.Where(l => l.StartDate <= endDate);

                var data = await query
                    .GroupBy(l => l.CampaignName!)
                    .Select(g => new
                    {
                        campaign = g.Key,
                        totalLeads = g.Count(),
                        wonLeads = g.Count(l => l.LeadStatus == CRM.Core.Enums.LeadStatus.ClosedWon),
                        revenue = g.Where(l => l.LeadStatus == CRM.Core.Enums.LeadStatus.ClosedWon).Sum(l => l.Amount ?? 0)
                    })
                    .OrderByDescending(x => x.totalLeads)
                    .ToListAsync();

                return Ok(new { success = true, data });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }
}