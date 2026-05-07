using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CRM.Application.Controllers;
using CRM.Application.DTOs;
using CRM.Core.Enums;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using CRM.DataAccess.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace CRM.Tests.Controllers
{
    public class LeadControllerTests : IDisposable
    {
        private readonly AppDbContext _context;
        private readonly LeadController _controller;
        private readonly Mock<IWebHostEnvironment> _mockEnvironment;
        private readonly Mock<ILeadRepository> _mockLeadRepository;
        private readonly Company _testCompany;

        public LeadControllerTests()
        {
            // Setup InMemory Database
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            _context = new AppDbContext(options);

            // Create test company
            _testCompany = new Company
            {
                Id = Guid.NewGuid(),
                CompanyName = "Test Company",
                CompanyShortName = "TEST",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };
            _context.Companies.Add(_testCompany);
            _context.SaveChanges();

            // Setup mocks
            _mockEnvironment = new Mock<IWebHostEnvironment>();
            _mockEnvironment.Setup(m => m.WebRootPath).Returns(Path.GetTempPath());

            _mockLeadRepository = new Mock<ILeadRepository>();

            // Create controller
            _controller = new LeadController(_mockLeadRepository.Object, _mockEnvironment.Object, _context);
        }

        #region Create Tests

        [Fact]
        public async Task Create_ValidLead_ReturnsSuccess()
        {
            // Arrange
            var product = new Product
            {
                Id = Guid.NewGuid(),
                ProductName = "Test Product",
                ProductCode = "TP001",
                CompanyId = _testCompany.Id,
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };
            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            var dto = new CreateLeadDto
            {
                CompanyName = "Test Lead Company",
                Employee = 50,
                ProductId = product.Id,
                ProductName = product.ProductName,
                ProductCode = product.ProductCode,
                LeadSource = "Website",
                Demonstration = "Online",
                ContactPersons = new List<string> { "John Doe" },
                ContactDesignations = new List<string> { "Manager" },
                ContactEmails = new List<string> { "john@test.com" },
                ContactPhones = new List<string> { "1234567890" }
            };

            var lead = new Lead
            {
                Id = Guid.NewGuid(),
                CompanyId = _testCompany.Id,
                CompanyName = dto.CompanyName,
                Employee = dto.Employee,
                ProductName = dto.ProductName,
                ProductCode = dto.ProductCode,
                LeadSource = dto.LeadSource,
                Demonstration = dto.Demonstration,
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };

            _mockLeadRepository.Setup(r => r.CreateAsync(It.IsAny<Lead>()))
                .ReturnsAsync(lead);

            // Act
            var result = await _controller.Create(dto);

            // Assert
            var jsonResult = Assert.IsType<JsonResult>(result);
            dynamic value = jsonResult.Value;
            Assert.True(value.GetType().GetProperty("success").GetValue(value));
            Assert.Equal("Lead created successfully", value.GetType().GetProperty("message").GetValue(value).ToString());
        }

        [Fact]
        public async Task Create_WithoutProduct_ReturnsBadRequest()
        {
            // Arrange
            var dto = new CreateLeadDto
            {
                CompanyName = "Test Lead Company",
                Employee = 50,
                ProductId = null, // Missing product
                LeadSource = "Website"
            };

            // Act
            var result = await _controller.Create(dto);

            // Assert
            var jsonResult = Assert.IsType<JsonResult>(result);
            dynamic value = jsonResult.Value;
            Assert.False(value.GetType().GetProperty("success").GetValue(value));
        }

        [Fact]
        public async Task Create_WithMultipleContacts_SavesAllContacts()
        {
            // Arrange
            var product = new Product
            {
                Id = Guid.NewGuid(),
                ProductName = "Test Product",
                ProductCode = "TP001",
                CompanyId = _testCompany.Id,
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };
            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            var dto = new CreateLeadDto
            {
                CompanyName = "Test Lead Company",
                ProductId = product.Id,
                ProductName = product.ProductName,
                ProductCode = product.ProductCode,
                ContactPersons = new List<string> { "John Doe", "Jane Smith", "Bob Johnson" },
                ContactDesignations = new List<string> { "Manager", "Director", "CEO" },
                ContactEmails = new List<string> { "john@test.com", "jane@test.com", "bob@test.com" },
                ContactPhones = new List<string> { "1111111111", "2222222222", "3333333333" }
            };

            var lead = new Lead
            {
                Id = Guid.NewGuid(),
                CompanyId = _testCompany.Id,
                CompanyName = dto.CompanyName,
                ProductName = dto.ProductName,
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };

            _mockLeadRepository.Setup(r => r.CreateAsync(It.IsAny<Lead>()))
                .ReturnsAsync(lead);

            // Act
            var result = await _controller.Create(dto);

            // Assert
            var jsonResult = Assert.IsType<JsonResult>(result);
            dynamic value = jsonResult.Value;
            Assert.True(value.GetType().GetProperty("success").GetValue(value));

            // Verify 3 contacts were created
            var contacts = _context.ContactPersons.Where(c => !c.IsDeleted).ToList();
            Assert.Equal(3, contacts.Count);
            Assert.Contains(contacts, c => c.Name == "John Doe");
            Assert.Contains(contacts, c => c.Name == "Jane Smith");
            Assert.Contains(contacts, c => c.Name == "Bob Johnson");
        }

        #endregion

        #region Update Tests

        [Fact]
        public async Task Update_WithoutNewDocument_PreservesExistingDocument()
        {
            // Arrange - This tests the bug we fixed!
            var leadId = Guid.NewGuid();
            var existingDocument = "/uploads/documents/test.pdf";
            var existingDocumentName = "test.pdf";

            var existingLead = new Lead
            {
                Id = leadId,
                CompanyId = _testCompany.Id,
                CompanyName = "Existing Company",
                Document = existingDocument,
                DocumentOriginalName = existingDocumentName,
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };

            _mockLeadRepository.Setup(r => r.GetByIdAsync(leadId))
                .ReturnsAsync(existingLead);

            _mockLeadRepository.Setup(r => r.UpdateAsync(It.IsAny<Lead>()))
                .ReturnsAsync(existingLead);

            var dto = new UpdateLeadDto
            {
                Id = leadId,
                CompanyName = "Updated Company",
                KeepExistingDocument = existingDocument, // This should preserve the document
                DocumentFile = null // No new file uploaded
            };

            // Act
            var result = await _controller.Update(leadId, dto);

            // Assert
            var jsonResult = Assert.IsType<JsonResult>(result);
            dynamic value = jsonResult.Value;
            Assert.True(value.GetType().GetProperty("success").GetValue(value));

            // Verify document was NOT deleted
            Assert.Equal(existingDocument, existingLead.Document);
            Assert.Equal(existingDocumentName, existingLead.DocumentOriginalName);
        }

        [Fact]
        public async Task Update_WithEmptyKeepExistingDocument_RemovesDocument()
        {
            // Arrange
            var leadId = Guid.NewGuid();
            var existingLead = new Lead
            {
                Id = leadId,
                CompanyId = _testCompany.Id,
                CompanyName = "Existing Company",
                Document = "/uploads/documents/test.pdf",
                DocumentOriginalName = "test.pdf",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };

            _mockLeadRepository.Setup(r => r.GetByIdAsync(leadId))
                .ReturnsAsync(existingLead);

            _mockLeadRepository.Setup(r => r.UpdateAsync(It.IsAny<Lead>()))
                .ReturnsAsync(existingLead);

            var dto = new UpdateLeadDto
            {
                Id = leadId,
                CompanyName = "Updated Company",
                KeepExistingDocument = "", // Empty means remove document
                DocumentFile = null
            };

            // Act
            var result = await _controller.Update(leadId, dto);

            // Assert
            var jsonResult = Assert.IsType<JsonResult>(result);
            dynamic value = jsonResult.Value;
            Assert.True(value.GetType().GetProperty("success").GetValue(value));

            // Verify document was deleted
            Assert.Null(existingLead.Document);
            Assert.Null(existingLead.DocumentOriginalName);
        }

        [Fact]
        public async Task Update_ValidLead_ReturnsSuccess()
        {
            // Arrange
            var leadId = Guid.NewGuid();
            var product = new Product
            {
                Id = Guid.NewGuid(),
                ProductName = "Updated Product",
                ProductCode = "UP001",
                CompanyId = _testCompany.Id,
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };
            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            var existingLead = new Lead
            {
                Id = leadId,
                CompanyId = _testCompany.Id,
                CompanyName = "Old Company",
                ProductName = "Old Product",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };

            _mockLeadRepository.Setup(r => r.GetByIdAsync(leadId))
                .ReturnsAsync(existingLead);

            _mockLeadRepository.Setup(r => r.UpdateAsync(It.IsAny<Lead>()))
                .ReturnsAsync(existingLead);

            var dto = new UpdateLeadDto
            {
                Id = leadId,
                CompanyName = "Updated Company",
                ProductId = product.Id,
                ProductName = product.ProductName,
                ProductCode = product.ProductCode,
                ContactPersons = new List<string> { "Updated Contact" },
                ContactDesignations = new List<string> { "Updated Title" },
                ContactEmails = new List<string> { "updated@test.com" },
                ContactPhones = new List<string> { "9999999999" }
            };

            // Act
            var result = await _controller.Update(leadId, dto);

            // Assert
            var jsonResult = Assert.IsType<JsonResult>(result);
            dynamic value = jsonResult.Value;
            Assert.True(value.GetType().GetProperty("success").GetValue(value));
            Assert.Equal("Updated Company", existingLead.CompanyName);
            Assert.Equal(product.ProductName, existingLead.ProductName);
        }

        #endregion

        #region Delete Tests

        [Fact]
        public async Task Delete_ExistingLead_SoftDeletesLead()
        {
            // Arrange
            var leadId = Guid.NewGuid();
            var lead = new Lead
            {
                Id = leadId,
                CompanyId = _testCompany.Id,
                CompanyName = "Test Company",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };

            _mockLeadRepository.Setup(r => r.GetByIdAsync(leadId))
                .ReturnsAsync(lead);

            _mockLeadRepository.Setup(r => r.UpdateAsync(It.IsAny<Lead>()))
                .ReturnsAsync(lead);

            // Act
            var result = await _controller.Delete(leadId);

            // Assert
            var jsonResult = Assert.IsType<JsonResult>(result);
            dynamic value = jsonResult.Value;
            Assert.True(value.GetType().GetProperty("success").GetValue(value));
            Assert.True(lead.IsDeleted);
            Assert.NotNull(lead.DateDeleted);
        }

        [Fact]
        public async Task Delete_NonExistentLead_ReturnsNotFound()
        {
            // Arrange
            var leadId = Guid.NewGuid();
            _mockLeadRepository.Setup(r => r.GetByIdAsync(leadId))
                .ReturnsAsync((Lead)null);

            // Act
            var result = await _controller.Delete(leadId);

            // Assert
            var notFoundResult = Assert.IsType<NotFoundObjectResult>(result);
            dynamic value = notFoundResult.Value;
            Assert.Equal("Lead not found", value.GetType().GetProperty("message").GetValue(value).ToString());
        }

        #endregion

        #region GetLeads Tests

        [Fact]
        public async Task GetLeads_ReturnsOnlyActiveLeads()
        {
            // Arrange
            var activeLeads = new List<Lead>
            {
                new Lead
                {
                    Id = Guid.NewGuid(),
                    CompanyId = _testCompany.Id,
                    CompanyName = "Active Lead 1",
                    IsDeleted = false,
                    IsActive = true,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow
                },
                new Lead
                {
                    Id = Guid.NewGuid(),
                    CompanyId = _testCompany.Id,
                    CompanyName = "Active Lead 2",
                    IsDeleted = false,
                    IsActive = true,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow
                },
                new Lead
                {
                    Id = Guid.NewGuid(),
                    CompanyId = _testCompany.Id,
                    CompanyName = "Deleted Lead",
                    IsDeleted = true, // This should be filtered out
                    IsActive = false,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow,
                    DateDeleted = DateTime.UtcNow
                }
            };

            _mockLeadRepository.Setup(r => r.GetAllAsync())
                .ReturnsAsync(activeLeads);

            // Act
            var result = await _controller.GetLeads();

            // Assert
            var jsonResult = Assert.IsType<JsonResult>(result);
            var leads = jsonResult.Value as List<LeadDto>;
            Assert.NotNull(leads);
            Assert.Equal(2, leads.Count); // Only active leads
            Assert.DoesNotContain(leads, l => l.Company == "Deleted Lead");
        }

        #endregion

        public void Dispose()
        {
            _context.Database.EnsureDeleted();
            _context.Dispose();
        }
    }
}
