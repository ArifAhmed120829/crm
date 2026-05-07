using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CRM.Core.Models;
using CRM.DataAccess.Data;

namespace CRM.Application.Controllers
{
    [Authorize]
    public class SystemIssueController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;

        public SystemIssueController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        // GET: SystemIssue
        public async Task<IActionResult> Index()
        {
            var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            var isAdmin = userRole == "SuperAdmin" || userRole == "Admin";

            var companyIdStr = User.FindFirst("CompanyId")?.Value;
            Guid companyId = Guid.Empty;
            if (Guid.TryParse(companyIdStr, out Guid parsedCompanyId))
            {
                companyId = parsedCompanyId;
            }

            IQueryable<SystemIssue> issuesQuery = _context.SystemIssues
                .Include(i => i.Submitter)
                .Include(i => i.FixedByUser)
                .OrderByDescending(i => i.DateAdded);

            // Filter issues by company so users can't see other companies' issues and submitters
            if (userRole != "SuperAdmin")
            {
                issuesQuery = issuesQuery.Where(i => i.CompanyId == companyId);
            }

            var issues = await issuesQuery.ToListAsync();
            
            ViewBag.IsAdmin = isAdmin;
            ViewBag.CurrentUserId = currentUserId;

            return View(issues);
        }

        // POST: SystemIssue/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string description, IFormFile screenshot)
        {
            if (string.IsNullOrWhiteSpace(description))
            {
                TempData["ErrorMessage"] = "Description is required.";
                return RedirectToAction(nameof(Index));
            }

            var currentUserIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(currentUserIdStr, out Guid currentUserId))
            {
                TempData["ErrorMessage"] = "User not found.";
                return RedirectToAction(nameof(Index));
            }

            string screenshotPath = null;
            if (screenshot != null && screenshot.Length > 0)
            {
                string uploadDir = Path.Combine(_env.WebRootPath, "uploads", "issues");
                if (!Directory.Exists(uploadDir))
                {
                    Directory.CreateDirectory(uploadDir);
                }

                string fileName = Guid.NewGuid().ToString() + Path.GetExtension(screenshot.FileName);
                string filePath = Path.Combine(uploadDir, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await screenshot.CopyToAsync(stream);
                }

                screenshotPath = "/uploads/issues/" + fileName;
            }

            // Get user's company id to satisfy BaseMix, or just take from User claims
            var companyIdStr = User.FindFirst("CompanyId")?.Value;
            Guid companyId = Guid.Empty;
            if (Guid.TryParse(companyIdStr, out Guid parsedCompanyId))
            {
                companyId = parsedCompanyId;
            }

            var issue = new SystemIssue
            {
                Description = description,
                ScreenshotPath = screenshotPath,
                SubmitterId = currentUserId,
                IsFixed = false,
                DateAdded = DateTime.UtcNow,
                CompanyId = companyId,
                CreatedByUserId = currentUserIdStr
            };

            _context.SystemIssues.Add(issue);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Issue reported successfully.";
            return RedirectToAction(nameof(Index));
        }

        // POST: SystemIssue/MarkAsFixed/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAsFixed(Guid id)
        {
            var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            var isAdmin = userRole == "SuperAdmin" || userRole == "Admin";

            if (!isAdmin)
            {
                return Unauthorized();
            }

            var issue = await _context.SystemIssues.FindAsync(id);
            if (issue == null)
            {
                return NotFound();
            }

            var currentUserIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            Guid currentUserId = Guid.Parse(currentUserIdStr);

            issue.IsFixed = true;
            issue.FixedByUserId = currentUserId;
            issue.FixedAt = DateTime.UtcNow;

            _context.SystemIssues.Update(issue);

            // Create Notification
            var notification = new Notification
            {
                UserId = issue.SubmitterId,
                Title = "Issue Fixed",
                Message = "Your reported issue has been marked as fixed by an Admin.",
                Type = "IssueFixed",
                RelatedEntityId = issue.Id,
                ActionUrl = "/SystemIssue/Index",
                IsRead = false,
                CompanyId = issue.CompanyId,
                CreatedByUserId = currentUserIdStr,
                DateAdded = DateTime.UtcNow
            };

            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Issue marked as fixed.";
            return RedirectToAction(nameof(Index));
        }
    }
}
