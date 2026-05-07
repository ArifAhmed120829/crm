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

namespace CRM.Tests.Integration
{
    public class CommunicationActivityIntegrationTests : IDisposable
    {
        private readonly AppDbContext _context;
        private readonly LeadController _leadController;
        private readonly CommunicationController _communicationController;
        private readonly Mock<ILeadRepository> _mockLeadRepository;
        private readonly Mock<ICommunicationRepository> _mockCommunicationRepository;
        private readonly Guid _testCompanyId;
        private readonly Guid _testLeadId;

        public CommunicationActivityIntegrationTests()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            _context = new AppDbContext(options);
            _mockLeadRepository = new Mock<ILeadRepository>();
            _mockCommunicationRepository = new Mock<ICommunicationRepository>();
            var mockEnvironment = new Mock<IWebHostEnvironment>();
            var mockContactCopyService = new Mock<CRM.Application.Services.ContactCopyService>(_context);
            var mockLogger = new Mock<Microsoft.Extensions.Logging.ILogger<CommunicationController>>();

            _leadController = new LeadController(
                _mockLeadRepository.Object,
                mockEnvironment.Object,
                _context,
                mockContactCopyService.Object
            );

            _communicationController = new CommunicationController(
                _mockCommunicationRepository.Object,
                mockLogger.Object
            );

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
        public async Task WhenMeetingCommunicationIsActive_MeetingButtonIsShown()
        {
            // Arrange
            var communication = new Communication
            {
                Id = Guid.NewGuid(),
                CompanyId = _testCompanyId,
                Name = "Meeting",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow
            };

            _context.Communications.Add(communication);
            await _context.SaveChangesAsync();

            // Act
            var result = await _leadController.Pipeline(_testLeadId);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var activeCommunications = viewResult.ViewData["ActiveCommunications"] as List<string>;
            
            Assert.NotNull(activeCommunications);
            Assert.Contains("Meeting", activeCommunications);
        }

        [Fact]
        public async Task WhenMeetingCommunicationIsInactive_MeetingButtonIsNotShown()
        {
            // Arrange
            var communication = new Communication
            {
                Id = Guid.NewGuid(),
                CompanyId = _testCompanyId,
                Name = "Meeting",
                IsActive = false,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow
            };

            _context.Communications.Add(communication);
            await _context.SaveChangesAsync();

            // Act
            var result = await _leadController.Pipeline(_testLeadId);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var activeCommunications = viewResult.ViewData["ActiveCommunications"] as List<string>;
            
            Assert.NotNull(activeCommunications);
            Assert.DoesNotContain("Meeting", activeCommunications);
        }

        [Fact]
        public async Task WhenMultipleCommunicationsAreActive_AllButtonsAreShown()
        {
            // Arrange
            var communications = new List<Communication>
            {
                new Communication { Id = Guid.NewGuid(), CompanyId = _testCompanyId, Name = "Meeting", IsActive = true, IsDeleted = false, DateAdded = DateTime.UtcNow },
                new Communication { Id = Guid.NewGuid(), CompanyId = _testCompanyId, Name = "Task", IsActive = true, IsDeleted = false, DateAdded = DateTime.UtcNow },
                new Communication { Id = Guid.NewGuid(), CompanyId = _testCompanyId, Name = "Email", IsActive = true, IsDeleted = false, DateAdded = DateTime.UtcNow },
                new Communication { Id = Guid.NewGuid(), CompanyId = _testCompanyId, Name = "Location", IsActive = true, IsDeleted = false, DateAdded = DateTime.UtcNow }
            };

            _context.Communications.AddRange(communications);
            await _context.SaveChangesAsync();

            // Act
            var result = await _leadController.Pipeline(_testLeadId);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var activeCommunications = viewResult.ViewData["ActiveCommunications"] as List<string>;
            
            Assert.NotNull(activeCommunications);
            Assert.Equal(4, activeCommunications.Count);
            Assert.Contains("Meeting", activeCommunications);
            Assert.Contains("Task", activeCommunications);
            Assert.Contains("Email", activeCommunications);
            Assert.Contains("Location", activeCommunications);
        }

        [Fact]
        public async Task WhenNoCommunicationsAreActive_NoButtonsAreShown()
        {
            // Arrange - No communications added

            // Act
            var result = await _leadController.Pipeline(_testLeadId);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var activeCommunications = viewResult.ViewData["ActiveCommunications"] as List<string>;
            
            Assert.NotNull(activeCommunications);
            Assert.Empty(activeCommunications);
        }

        [Fact]
        public async Task WhenCommunicationIsToggled_ActivityButtonVisibilityChanges()
        {
            // Arrange
            var communication = new Communication
            {
                Id = Guid.NewGuid(),
                CompanyId = _testCompanyId,
                Name = "Meeting",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow
            };

            _context.Communications.Add(communication);
            await _context.SaveChangesAsync();

            // Act - Initial state (active)
            var result1 = await _leadController.Pipeline(_testLeadId);
            var viewResult1 = Assert.IsType<ViewResult>(result1);
            var activeCommunications1 = viewResult1.ViewData["ActiveCommunications"] as List<string>;
            
            Assert.Contains("Meeting", activeCommunications1);

            // Toggle to inactive
            communication.IsActive = false;
            _context.Communications.Update(communication);
            await _context.SaveChangesAsync();

            // Act - After toggle (inactive)
            var result2 = await _leadController.Pipeline(_testLeadId);
            var viewResult2 = Assert.IsType<ViewResult>(result2);
            var activeCommunications2 = viewResult2.ViewData["ActiveCommunications"] as List<string>;
            
            Assert.DoesNotContain("Meeting", activeCommunications2);
        }

        [Fact]
        public async Task WhenCommunicationIsDeleted_ActivityButtonIsNotShown()
        {
            // Arrange
            var communication = new Communication
            {
                Id = Guid.NewGuid(),
                CompanyId = _testCompanyId,
                Name = "Meeting",
                IsActive = true,
                IsDeleted = true, // Soft deleted
                DateAdded = DateTime.UtcNow,
                DateDeleted = DateTime.UtcNow
            };

            _context.Communications.Add(communication);
            await _context.SaveChangesAsync();

            // Act
            var result = await _leadController.Pipeline(_testLeadId);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var activeCommunications = viewResult.ViewData["ActiveCommunications"] as List<string>;
            
            Assert.NotNull(activeCommunications);
            Assert.DoesNotContain("Meeting", activeCommunications);
        }

        [Fact]
        public async Task WhenDifferentCompaniesHaveDifferentCommunications_OnlyCompanySpecificAreShown()
        {
            // Arrange
            var otherCompanyId = Guid.NewGuid();
            
            var communication1 = new Communication
            {
                Id = Guid.NewGuid(),
                CompanyId = _testCompanyId,
                Name = "Meeting",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow
            };

            var communication2 = new Communication
            {
                Id = Guid.NewGuid(),
                CompanyId = otherCompanyId,
                Name = "Task",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow
            };

            _context.Communications.AddRange(communication1, communication2);
            await _context.SaveChangesAsync();

            // Act
            var result = await _leadController.Pipeline(_testLeadId);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var activeCommunications = viewResult.ViewData["ActiveCommunications"] as List<string>;
            
            Assert.NotNull(activeCommunications);
            Assert.Single(activeCommunications);
            Assert.Contains("Meeting", activeCommunications);
            Assert.DoesNotContain("Task", activeCommunications); // Different company
        }

        [Fact]
        public async Task ActivitySave_WorksRegardlessOfCommunicationSettings()
        {
            // Arrange - No communication settings configured
            var meeting = new Meeting
            {
                LeadId = _testLeadId,
                Subject = "Test Meeting",
                MeetingDate = DateTime.UtcNow
            };

            // Act - Should still be able to save
            var result = await _leadController.SaveMeeting(meeting);

            // Assert
            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Pipeline", redirectResult.ActionName);

            var savedMeeting = await _context.Meetings.FirstOrDefaultAsync(m => m.LeadId == _testLeadId);
            Assert.NotNull(savedMeeting);
        }

        public void Dispose()
        {
            _context?.Dispose();
        }
    }
}
