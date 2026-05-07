using System.Diagnostics;
using CRM.Application.Models;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers
{
    public class HomeController : Controller
    {
        private readonly AppDbContext _context;
        private readonly ILogger<HomeController> _logger;

        public HomeController(AppDbContext context, ILogger<HomeController> logger)
        {
            _context = context;
            _logger = logger;
        }

        public IActionResult Index()
        {
            return View();
        }

        public async Task<IActionResult> Dashboard(Guid? userId = null)
        {
            _logger.LogInformation("=== Dashboard Request Started ===");
            
            // Get all users for the dropdown
            var allUsers = await _context.Users
                .Where(u => u.IsActive)
                .Select(u => new { u.Id, u.FullName })
                .ToListAsync();

            _logger.LogInformation("Found {Count} active users in database", allUsers.Count);
            ViewBag.AllUsers = allUsers;

            // If no userId provided, use the currently logged-in user
            if (userId == null)
            {
                var loggedInUserIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                _logger.LogInformation("User ID from claims: {UserIdClaim}", loggedInUserIdStr ?? "NULL");
                
                if (!string.IsNullOrEmpty(loggedInUserIdStr) && Guid.TryParse(loggedInUserIdStr, out var loggedInUserId))
                {
                    _logger.LogInformation("Parsed user ID: {UserId}", loggedInUserId);
                    
                    // Check if the cookie corresponds to a user that actually exists in the current database
                    if (allUsers.Any(u => u.Id == loggedInUserId))
                    {
                        userId = loggedInUserId;
                        _logger.LogInformation("✓ User found in database, using ID: {UserId}", userId);
                    }
                    else
                    {
                        _logger.LogWarning("✗ User ID {UserId} from claims NOT found in database", loggedInUserId);
                        _logger.LogWarning("Available user IDs: {UserIds}", string.Join(", ", allUsers.Select(u => u.Id)));
                        ViewBag.ErrorMessage = "Session is stale! The user ID in your login cookie does not exist in the database. Please Log Out and Log Back In.";
                    }
                }
                else
                {
                    _logger.LogWarning("No valid user ID in claims or failed to parse");
                }
                
                // Fall back to first user if no valid logged-in user was identified
                if (userId == null && allUsers.Any())
                {
                    userId = allUsers.First().Id;
                    _logger.LogInformation("No valid logged-in user, using first user: {UserId}", userId);
                }
            }
            else
            {
                _logger.LogInformation("Using provided userId parameter: {UserId}", userId);
            }

            if (userId == null)
            {
                _logger.LogError("No userId available - cannot query shared data");
                ViewBag.SharedCampaigns = new List<dynamic>();
                ViewBag.SharedPreScanLeads = new List<dynamic>();
                ViewBag.ErrorMessage = "No users found in the system. Please create a user first.";
                return View();
            }

            // Get current user info
            var currentUser = allUsers.FirstOrDefault(u => u.Id == userId);
            ViewBag.CurrentUserName = currentUser?.FullName ?? "Unknown User";
            ViewBag.UserId = userId;

            _logger.LogInformation("=== Querying shared data for user: {UserId} ({UserName}) ===", userId, currentUser?.FullName);

            // Debug: Check all campaign assignments first (without IsActive filter)
            var allCampaignAssignmentsForUser = await _context.CampaignAssignments
                .Where(ca => ca.AssignedToUserId == userId)
                .ToListAsync();
            
            _logger.LogInformation("Total CampaignAssignments for user {UserId}: {Count}", userId, allCampaignAssignmentsForUser.Count);
            
            foreach (var ca in allCampaignAssignmentsForUser)
            {
                _logger.LogInformation("  - Assignment ID: {Id}, CampaignId: {CampaignId}, IsActive: {IsActive}, SharedAt: {SharedAt}", 
                    ca.Id, ca.CampaignId, ca.IsActive, ca.SharedAt);
            }

            // Get shared campaigns (try without IsActive filter first)
            var sharedCampaignsQuery = _context.CampaignAssignments
                .Include(ca => ca.Campaign)
                .Include(ca => ca.AssignedByUser)
                .Where(ca => ca.AssignedToUserId == userId);

            var sharedCampaignsDebug = await sharedCampaignsQuery.ToListAsync();
            _logger.LogInformation("CampaignAssignments found (without IsActive filter): {Count}", sharedCampaignsDebug.Count);

            // Now apply IsActive filter
            var sharedCampaigns = await sharedCampaignsQuery
                .Where(ca => ca.IsActive)
                .Select(ca => new
                {
                    ca.Id,
                    ca.CampaignId,
                    CampaignName = ca.Campaign != null ? ca.Campaign.CampaignName : "Unknown Campaign",
                    PlatformName = ca.Campaign != null ? ca.Campaign.PlatformName : "Unknown Platform",
                    TotalLeads = ca.Campaign != null ? ca.Campaign.TotalLeads : "0",
                    SharedBy = ca.AssignedByUser != null ? ca.AssignedByUser.FullName : "Unknown",
                    ca.SharedAt,
                    ca.StartDate,
                    ca.EndDate
                })
                .ToListAsync();

            _logger.LogInformation("✓ Found {Count} ACTIVE shared campaigns", sharedCampaigns.Count);

            // Debug: Check all PreScanLead assignments first (without IsActive filter)
            var allPreScanLeadAssignmentsForUser = await _context.PreScanLeadAssignments
                .Where(pla => pla.AssignedToUserId == userId)
                .ToListAsync();
            
            _logger.LogInformation("Total PreScanLeadAssignments for user {UserId}: {Count}", userId, allPreScanLeadAssignmentsForUser.Count);
            
            foreach (var pla in allPreScanLeadAssignmentsForUser)
            {
                _logger.LogInformation("  - Assignment ID: {Id}, PreScanLeadId: {PreScanLeadId}, IsActive: {IsActive}, SharedAt: {SharedAt}", 
                    pla.Id, pla.PreScanLeadId, pla.IsActive, pla.SharedAt);
            }

            // Get shared PreScanLeads (try without IsActive filter first)
            var sharedPreScanLeadsQuery = _context.PreScanLeadAssignments
                .Include(pla => pla.PreScanLead)
                .Include(pla => pla.AssignedByUser)
                .Where(pla => pla.AssignedToUserId == userId);

            var sharedPreScanLeadsDebug = await sharedPreScanLeadsQuery.ToListAsync();
            _logger.LogInformation("PreScanLeadAssignments found (without IsActive filter): {Count}", sharedPreScanLeadsDebug.Count);

            // Now apply IsActive filter
            var sharedPreScanLeads = await sharedPreScanLeadsQuery
                .Where(pla => pla.IsActive)
                .Select(pla => new
                {
                    pla.Id,
                    pla.PreScanLeadId,
                    CompanyName = pla.PreScanLead != null ? pla.PreScanLead.CompanyName : "Unknown Company",
                    ContactPerson = pla.PreScanLead != null ? pla.PreScanLead.ContactPerson : "Unknown",
                    Email = pla.PreScanLead != null ? pla.PreScanLead.Email : "",
                    Phone = pla.PreScanLead != null ? pla.PreScanLead.Phone : "",
                    Zone = pla.PreScanLead != null ? pla.PreScanLead.Zone : "",
                    SharedBy = pla.AssignedByUser != null ? pla.AssignedByUser.FullName : "Unknown",
                    pla.SharedAt,
                    pla.StartDate,
                    pla.EndDate
                })
                .ToListAsync();

            _logger.LogInformation("✓ Found {Count} ACTIVE shared PreScanLeads", sharedPreScanLeads.Count);
            _logger.LogInformation("=== Dashboard Request Completed ===");

            ViewBag.SharedCampaigns = sharedCampaigns;
            ViewBag.SharedPreScanLeads = sharedPreScanLeads;

            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        // Diagnostic endpoint to check user authentication
        [HttpGet]
        public async Task<IActionResult> DiagnoseAuth()
        {
            var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var emailClaim = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;
            var nameClaim = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
            var companyIdClaim = User.FindFirst("CompanyId")?.Value;
            var roleClaim = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            
            var allClaims = User.Claims.Select(c => new { c.Type, c.Value }).ToList();
            
            var allUsers = await _context.Users
                .Where(u => u.IsActive)
                .Select(u => new { u.Id, u.FullName, u.ContactEmail })
                .ToListAsync();

            var allCampaignAssignments = await _context.CampaignAssignments
                .Include(ca => ca.Campaign)
                .Include(ca => ca.AssignedByUser)
                .Include(ca => ca.AssignedToUser)
                .Select(ca => new { 
                    ca.Id, 
                    ca.AssignedToUserId, 
                    AssignedToUserName = ca.AssignedToUser != null ? ca.AssignedToUser.FullName : "NULL",
                    ca.AssignedByUserId, 
                    AssignedByUserName = ca.AssignedByUser != null ? ca.AssignedByUser.FullName : "NULL",
                    ca.CampaignId,
                    CampaignName = ca.Campaign != null ? ca.Campaign.CampaignName : "NULL",
                    ca.IsActive,
                    ca.SharedAt
                })
                .ToListAsync();

            var allPreScanLeadAssignments = await _context.PreScanLeadAssignments
                .Include(pla => pla.PreScanLead)
                .Include(pla => pla.AssignedByUser)
                .Include(pla => pla.AssignedToUser)
                .Select(pla => new { 
                    pla.Id, 
                    pla.AssignedToUserId, 
                    AssignedToUserName = pla.AssignedToUser != null ? pla.AssignedToUser.FullName : "NULL",
                    pla.AssignedByUserId,
                    AssignedByUserName = pla.AssignedByUser != null ? pla.AssignedByUser.FullName : "NULL",
                    pla.PreScanLeadId,
                    CompanyName = pla.PreScanLead != null ? pla.PreScanLead.CompanyName : "NULL",
                    pla.IsActive,
                    pla.SharedAt
                })
                .ToListAsync();

            Guid? currentUserId = null;
            if (!string.IsNullOrEmpty(userIdClaim) && Guid.TryParse(userIdClaim, out var uid))
            {
                currentUserId = uid;
            }

            return Json(new
            {
                authentication = new
                {
                    isAuthenticated = User.Identity?.IsAuthenticated ?? false,
                    authenticationType = User.Identity?.AuthenticationType
                },
                claims = new
                {
                    userId = userIdClaim,
                    email = emailClaim,
                    name = nameClaim,
                    companyId = companyIdClaim,
                    role = roleClaim,
                    allClaims = allClaims
                },
                database = new
                {
                    users = allUsers,
                    campaignAssignments = allCampaignAssignments,
                    preScanLeadAssignments = allPreScanLeadAssignments
                },
                analysis = new
                {
                    currentUserId = currentUserId,
                    userExistsInDb = currentUserId.HasValue && allUsers.Any(u => u.Id == currentUserId),
                    campaignAssignmentsForCurrentUser = (object)(currentUserId.HasValue ? allCampaignAssignments.Where(ca => ca.AssignedToUserId == currentUserId).ToList() : new List<object>()),
                    preScanLeadAssignmentsForCurrentUser = (object)(currentUserId.HasValue ? allPreScanLeadAssignments.Where(pla => pla.AssignedToUserId == currentUserId).ToList() : new List<object>()),
                    message = !currentUserId.HasValue ? "Not authenticated" :
                              !allUsers.Any(u => u.Id == currentUserId) ? "User ID from claims does not exist in database" :
                              "Authentication OK"
                }
            });
        }

        // API endpoint for comparison chart data
        [HttpGet]
        public async Task<IActionResult> GetComparisonData(Guid userId, string period1, string period2, string comparisonType = "yearly")
        {
            try
            {
                var data1 = await GetPeriodData(userId, period1, comparisonType);
                var data2 = await GetPeriodData(userId, period2, comparisonType);

                return Json(new
                {
                    success = true,
                    period1 = new { label = period1, data = data1 },
                    period2 = new { label = period2, data = data2 }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting comparison data");
                return Json(new { success = false, message = ex.Message });
            }
        }

        private async Task<object> GetPeriodData(Guid userId, string period, string comparisonType)
        {
            DateTime startDate, endDate;

            // Parse period based on comparison type
            switch (comparisonType.ToLower())
            {
                case "yearly":
                    if (int.TryParse(period, out int year))
                    {
                        startDate = new DateTime(year, 1, 1);
                        endDate = new DateTime(year, 12, 31, 23, 59, 59);
                    }
                    else
                    {
                        throw new ArgumentException("Invalid year format");
                    }
                    break;

                case "monthly":
                    // Format: "2024-03" (Year-Month)
                    var parts = period.Split('-');
                    if (parts.Length == 2 && int.TryParse(parts[0], out int monthYear) && int.TryParse(parts[1], out int month))
                    {
                        startDate = new DateTime(monthYear, month, 1);
                        endDate = startDate.AddMonths(1).AddDays(-1).AddHours(23).AddMinutes(59).AddSeconds(59);
                    }
                    else
                    {
                        throw new ArgumentException("Invalid month format");
                    }
                    break;

                case "quarterly":
                    // Format: "2024-Q1" (Year-Quarter)
                    var qParts = period.Split('-');
                    if (qParts.Length == 2 && int.TryParse(qParts[0], out int qYear) && qParts[1].StartsWith("Q") && int.TryParse(qParts[1].Substring(1), out int quarter))
                    {
                        int startMonth = (quarter - 1) * 3 + 1;
                        startDate = new DateTime(qYear, startMonth, 1);
                        endDate = startDate.AddMonths(3).AddDays(-1).AddHours(23).AddMinutes(59).AddSeconds(59);
                    }
                    else
                    {
                        throw new ArgumentException("Invalid quarter format");
                    }
                    break;

                case "daily":
                    // Format: "2024-03-28" (Year-Month-Day)
                    if (DateTime.TryParse(period, out DateTime date))
                    {
                        startDate = date.Date;
                        endDate = date.Date.AddHours(23).AddMinutes(59).AddSeconds(59);
                    }
                    else
                    {
                        throw new ArgumentException("Invalid date format");
                    }
                    break;

                case "custom":
                    // Format: "2024-01-01_2024-03-31" (StartDate_EndDate)
                    var customParts = period.Split('_');
                    if (customParts.Length == 2 && DateTime.TryParse(customParts[0], out DateTime customStart) && DateTime.TryParse(customParts[1], out DateTime customEnd))
                    {
                        startDate = customStart.Date;
                        endDate = customEnd.Date.AddHours(23).AddMinutes(59).AddSeconds(59);
                    }
                    else
                    {
                        throw new ArgumentException("Invalid custom range format");
                    }
                    break;

                default:
                    throw new ArgumentException("Invalid comparison type");
            }

            // Get leads data for the period
            var leadsCreated = await _context.Leads
                .Where(l => !l.IsDeleted && l.DateAdded >= startDate && l.DateAdded <= endDate)
                .CountAsync();

            var leadsAssigned = await _context.Leads
                .Where(l => !l.IsDeleted && l.LeadAssigned != null && l.DateAdded >= startDate && l.DateAdded <= endDate)
                .CountAsync();

            var leadsClosed = await _context.Leads
                .Where(l => !l.IsDeleted && l.IsClosed == true && l.ClosedDate >= startDate && l.ClosedDate <= endDate)
                .CountAsync();

            var leadsWon = await _context.Leads
                .Where(l => !l.IsDeleted && l.IsClosed == true && l.ClosedStatus == "Win" && l.ClosedDate >= startDate && l.ClosedDate <= endDate)
                .CountAsync();

            // Get deals data for the period
            var dealsCreated = await _context.Deals
                .Where(d => !d.IsDeleted && d.DateAdded >= startDate && d.DateAdded <= endDate)
                .CountAsync();

            var dealsClosed = await _context.Deals
                .Where(d => !d.IsDeleted && d.ProceedToAccount == true && d.DateUpdated >= startDate && d.DateUpdated <= endDate)
                .CountAsync();

            // Get campaigns data for the period
            var campaignsCreated = await _context.Campaigns
                .Where(c => !c.IsDeleted && c.DateAdded >= startDate && c.DateAdded <= endDate)
                .CountAsync();

            return new
            {
                leadsCreated,
                leadsAssigned,
                leadsClosed,
                leadsWon,
                dealsCreated,
                dealsClosed,
                campaignsCreated
            };
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
