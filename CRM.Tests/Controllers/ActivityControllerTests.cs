using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRM.Application.Controllers;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using CRM.DataAccess.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace CRM.Tests.Controllers
{
    public class ActivityControllerTests : IDisposable
    {
        private readonly AppDbContext _context;
        private readonly LeadController _controller;
        private readonly Mock<ILeadRepository> _mockLeadRepository;
        private readonly Mock<IWebHostEnvironment> _mockEnvironment;
        private readonly Guid _testCompanyId;
        private readonly Guid _testLeadId;

        public ActivityControllerTests()
        {
            // Setup in-memory database
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            _context = new AppDbContext(options);
            _mockLeadRepository = new Mock<ILeadRepository>();
            _mockEnvironment = new Mock<IWebHostEnvironment>();
            var mockContactCopyService = new Mock<CRM.Application.Services.ContactCopyService>(_context);

            _controller = new LeadController(
                _mockLeadRepository.Object,
                _mockEnvironment.Object,
                _context,
                mockContactCopyService.Object
            );

            // Setup test data
            _testCompanyId = Guid.NewGuid();
            _testLeadId = Guid.NewGuid();

            SeedTestData();
        }

        private void SeedTestData()
        {
            var company = new Company
            {
                Id = _testCompanyId,
                CompanyName = "Test Company",
                CompanyShortName = "TEST",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow
            };

            var lead = new Lead
            {
                Id = _testLeadId,
                CompanyId = _testCompanyId,
                CompanyName = "Test Lead Company",
                ProductName = "Test Product",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow
            };

            _context.Companies.Add(company);
            _context.Leads.Add(lead);
            _context.SaveChanges();

            _mockLeadRepository.Setup(r => r.GetByIdAsync(_testLeadId))
                .ReturnsAsync(lead);
        }

        [Fact]
        public async Task SaveMeeting_ValidData_ReturnsSuccessAndRedirects()
        {
            // Arrange
            var meeting = new Meeting
            {
                LeadId = _testLeadId,
                Subject = "Test Meeting",
                Comments = "Test Comments",
                MeetingDate = DateTime.UtcNow
            };

            // Act
            var result = await _controller.SaveMeeting(meeting);

            // Assert
            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Pipeline", redirectResult.ActionName);
            Assert.Equal("Lead", redirectResult.ControllerName);
            Assert.Equal(_testLeadId, redirectResult.RouteValues["id"]);

            // Verify meeting was saved
            var savedMeeting = await _context.Meetings.FirstOrDefaultAsync(m => m.LeadId == _testLeadId);
            Assert.NotNull(savedMeeting);
            Assert.Equal("Test Meeting", savedMeeting.Subject);
            Assert.Equal(_testCompanyId, savedMeeting.CompanyId);
        }

        [Fact]
        public async Task SaveNewTask_ValidData_ReturnsSuccessAndRedirects()
        {
            // Arrange
            var task = new NewTask
            {
                LeadId = _testLeadId,
                Description = "Test Task",
                Location = "Test Location",
                StartDate = DateTime.UtcNow,
                EndDate = DateTime.UtcNow.AddHours(2)
            };

            // Act
            var result = await _controller.SaveNewTask(task);

            // Assert
            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Pipeline", redirectResult.ActionName);

            // Verify task was saved
            var savedTask = await _context.Tasks.FirstOrDefaultAsync(t => t.LeadId == _testLeadId);
            Assert.NotNull(savedTask);
            Assert.Equal("Test Task", savedTask.Description);
            Assert.Equal(_testCompanyId, savedTask.CompanyId);
        }

        [Fact]
        public async Task SaveLocation_ValidData_ReturnsSuccessAndRedirects()
        {
            // Arrange
            var location = new Location
            {
                LeadId = _testLeadId,
                LocationName = "Test Location",
                Description = "Test Description",
                Type = "Site Visit",
                StartDate = DateTime.UtcNow,
                EndDate = DateTime.UtcNow.AddHours(3)
            };

            // Act
            var result = await _controller.SaveLocation(location);

            // Assert
            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Pipeline", redirectResult.ActionName);

            // Verify location was saved
            var savedLocation = await _context.Locations.FirstOrDefaultAsync(l => l.LeadId == _testLeadId);
            Assert.NotNull(savedLocation);
            Assert.Equal("Test Location", savedLocation.LocationName);
            Assert.Equal(_testCompanyId, savedLocation.CompanyId);
        }

        [Fact]
        public async Task SaveEmail_ValidData_ReturnsSuccessAndRedirects()
        {
            // Arrange
            var email = new EmailActivity
            {
                LeadId = _testLeadId,
                Subject = "Test Email",
                Recipients = "test@example.com",
                BodyHtml = "<p>Test Body</p>"
            };

            // Act
            var result = await _controller.SaveEmail(email);

            // Assert
            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Pipeline", redirectResult.ActionName);

            // Verify email was saved
            var savedEmail = await _context.EmailActivities.FirstOrDefaultAsync(e => e.LeadId == _testLeadId);
            Assert.NotNull(savedEmail);
            Assert.Equal("Test Email", savedEmail.Subject);
            Assert.Equal(_testCompanyId, savedEmail.CompanyId);
        }

        [Fact]
        public async Task SaveMeeting_InvalidLeadId_ReturnsError()
        {
            // Arrange
            var invalidLeadId = Guid.NewGuid();
            var meeting = new Meeting
            {
                LeadId = invalidLeadId,
                Subject = "Test Meeting",
                MeetingDate = DateTime.UtcNow
            };

            // Act
            var result = await _controller.SaveMeeting(meeting);

            // Assert
            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Contains("Error", _controller.TempData["Error"]?.ToString() ?? "");
        }

        [Fact]
        public async Task Pipeline_LoadsActiveCommunications_OnlyActiveTypesShown()
        {
            // Arrange
            var communications = new List<Communication>
            {
                new Communication { Id = Guid.NewGuid(), CompanyId = _testCompanyId, Name = "Meeting", IsActive = true, IsDeleted = false },
                new Communication { Id = Guid.NewGuid(), CompanyId = _testCompanyId, Name = "Email", IsActive = true, IsDeleted = false },
                new Communication { Id = Guid.NewGuid(), CompanyId = _testCompanyId, Name = "Task", IsActive = false, IsDeleted = false },
                new Communication { Id = Guid.NewGuid(), CompanyId = _testCompanyId, Name = "Location", IsActive = true, IsDeleted = true }
            };

            _context.Communications.AddRange(communications);
            await _context.SaveChangesAsync();

            // Act
            var result = await _controller.Pipeline(_testLeadId);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var activeCommunications = viewResult.ViewData["ActiveCommunications"] as List<string>;
            
            Assert.NotNull(activeCommunications);
            Assert.Equal(2, activeCommunications.Count);
            Assert.Contains("Meeting", activeCommunications);
            Assert.Contains("Email", activeCommunications);
            Assert.DoesNotContain("Task", activeCommunications); // Inactive
            Assert.DoesNotContain("Location", activeCommunications); // Deleted
        }

        [Fact]
        public async Task Pipeline_LoadsAllActivities_ForLead()
        {
            // Arrange
            var meeting = new Meeting
            {
                LeadId = _testLeadId,
                CompanyId = _testCompanyId,
                Subject = "Test Meeting",
                MeetingDate = DateTime.UtcNow,
                IsDeleted = false
            };

            var task = new NewTask
            {
                LeadId = _testLeadId,
                CompanyId = _testCompanyId,
                Description = "Test Task",
                StartDate = DateTime.UtcNow,
                IsDeleted = false
            };

            var location = new Location
            {
                LeadId = _testLeadId,
                CompanyId = _testCompanyId,
                LocationName = "Test Location",
                StartDate = DateTime.UtcNow,
                IsDeleted = false
            };

            var email = new EmailActivity
            {
                LeadId = _testLeadId,
                CompanyId = _testCompanyId,
                Subject = "Test Email",
                Recipients = "test@example.com",
                IsDeleted = false
            };

            _context.Meetings.Add(meeting);
            _context.Tasks.Add(task);
            _context.Locations.Add(location);
            _context.EmailActivities.Add(email);
            await _context.SaveChangesAsync();

            // Act
            var result = await _controller.Pipeline(_testLeadId);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            
            var meetings = viewResult.ViewData["Meetings"] as List<Meeting>;
            var tasks = viewResult.ViewData["Tasks"] as List<NewTask>;
            var locations = viewResult.ViewData["Locations"] as List<Location>;
            var emails = viewResult.ViewData["Emails"] as List<EmailActivity>;

            Assert.NotNull(meetings);
            Assert.Single(meetings);
            Assert.NotNull(tasks);
            Assert.Single(tasks);
            Assert.NotNull(locations);
            Assert.Single(locations);
            Assert.NotNull(emails);
            Assert.Single(emails);
        }

        [Fact]
        public async Task SaveMeeting_SetsCorrectCompanyId()
        {
            // Arrange
            var meeting = new Meeting
            {
                LeadId = _testLeadId,
                Subject = "Test Meeting",
                MeetingDate = DateTime.UtcNow
            };

            // Act
            await _controller.SaveMeeting(meeting);

            // Assert
            var savedMeeting = await _context.Meetings.FirstOrDefaultAsync(m => m.LeadId == _testLeadId);
            Assert.NotNull(savedMeeting);
            Assert.Equal(_testCompanyId, savedMeeting.CompanyId);
            Assert.True(savedMeeting.IsActive);
            Assert.False(savedMeeting.IsDeleted);
        }

        [Fact]
        public async Task Meeting_PartialView_LoadsWithCorrectLeadId()
        {
            // Act
            var result = _controller.Meeting(_testLeadId);

            // Assert
            var partialViewResult = Assert.IsType<PartialViewResult>(result);
            Assert.Equal("Meeting", partialViewResult.ViewName);
            Assert.Equal(_testLeadId, partialViewResult.ViewData["LeadId"]);
        }

        [Fact]
        public async Task NewTask_PartialView_LoadsWithCorrectLeadId()
        {
            // Act
            var result = _controller.NewTask(_testLeadId);

            // Assert
            var partialViewResult = Assert.IsType<PartialViewResult>(result);
            Assert.Equal("NewTask", partialViewResult.ViewName);
            Assert.Equal(_testLeadId, partialViewResult.ViewData["LeadId"]);
        }

        [Fact]
        public async Task Location_PartialView_LoadsWithCorrectLeadId()
        {
            // Act
            var result = _controller.Location(_testLeadId);

            // Assert
            var partialViewResult = Assert.IsType<PartialViewResult>(result);
            Assert.Equal("Location", partialViewResult.ViewName);
            Assert.Equal(_testLeadId, partialViewResult.ViewData["LeadId"]);
        }

        [Fact]
        public async Task Email_PartialView_LoadsWithCorrectLeadId()
        {
            // Act
            var result = _controller.Email(_testLeadId);

            // Assert
            var partialViewResult = Assert.IsType<PartialViewResult>(result);
            Assert.Equal("Email", partialViewResult.ViewName);
            Assert.Equal(_testLeadId, partialViewResult.ViewData["LeadId"]);
        }

        public void Dispose()
        {
            _context?.Dispose();
        }
    }
}
