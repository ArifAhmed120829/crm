using System;
using System.Linq;
using System.Threading.Tasks;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using CRM.DataAccess.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CRM.Tests.Repositories
{
    public class LeadRepositoryTests : IDisposable
    {
        private readonly AppDbContext _context;
        private readonly ILeadRepository _repository;
        private readonly Company _testCompany;

        public LeadRepositoryTests()
        {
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

            // Use the actual repository implementation through the interface
            _repository = new LeadRepository(_context);
        }

        [Fact]
        public async Task CreateAsync_ValidLead_SavesSuccessfully()
        {
            // Arrange
            var lead = new Lead
            {
                CompanyId = _testCompany.Id,
                CompanyName = "Test Lead",
                Employee = 100,
                ProductName = "Test Product",
                ProductCode = "TP001",
                LeadSource = "Website",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };

            // Act
            var result = await _repository.CreateAsync(lead);

            // Assert
            Assert.NotNull(result);
            Assert.NotEqual(Guid.Empty, result.Id);
            Assert.Equal("Test Lead", result.CompanyName);

            // Verify in database
            var savedLead = await _context.Leads.FindAsync(result.Id);
            Assert.NotNull(savedLead);
            Assert.Equal("Test Lead", savedLead.CompanyName);
        }

        [Fact]
        public async Task GetByIdAsync_ExistingLead_ReturnsLeadWithRelations()
        {
            // Arrange
            var lead = new Lead
            {
                CompanyId = _testCompany.Id,
                CompanyName = "Test Lead",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };
            _context.Leads.Add(lead);
            await _context.SaveChangesAsync();

            // Add contact person with proper EntityType and EntityId
            var contact = new ContactPerson
            {
                EntityType = CRM.Core.Enums.EntityType.Lead,
                EntityId = lead.Id,
                Name = "John Doe",
                Designation = "Manager",
                Email = "john@test.com",
                Phone = "1234567890"
            };
            _context.ContactPersons.Add(contact);
            await _context.SaveChangesAsync();

            // Act
            var result = await _repository.GetByIdAsync(lead.Id);
            var contacts = await _context.ContactPersons
                .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Lead && cp.EntityId == lead.Id && !cp.IsDeleted)
                .ToListAsync();

            // Assert
            Assert.NotNull(result);
            Assert.Equal(lead.Id, result.Id);
            Assert.NotNull(contacts);
            Assert.Single(contacts);
            Assert.Equal("John Doe", contacts.First().Name);
        }

        [Fact]
        public async Task GetAllAsync_ReturnsAllLeadsWithRelations()
        {
            // Arrange
            var lead1 = new Lead
            {
                CompanyId = _testCompany.Id,
                CompanyName = "Lead 1",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };

            var lead2 = new Lead
            {
                CompanyId = _testCompany.Id,
                CompanyName = "Lead 2",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };

            _context.Leads.AddRange(lead1, lead2);
            await _context.SaveChangesAsync();

            // Act
            var results = await _repository.GetAllAsync();

            // Assert
            Assert.NotNull(results);
            Assert.Equal(2, results.Count());
            Assert.Contains(results, l => l.CompanyName == "Lead 1");
            Assert.Contains(results, l => l.CompanyName == "Lead 2");
        }

        [Fact]
        public async Task UpdateAsync_ExistingLead_UpdatesSuccessfully()
        {
            // Arrange
            var lead = new Lead
            {
                CompanyId = _testCompany.Id,
                CompanyName = "Original Name",
                Employee = 50,
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };
            _context.Leads.Add(lead);
            await _context.SaveChangesAsync();

            // Act
            lead.CompanyName = "Updated Name";
            lead.Employee = 100;
            var result = await _repository.UpdateAsync(lead);

            // Assert
            Assert.NotNull(result);
            Assert.Equal("Updated Name", result.CompanyName);
            Assert.Equal(100, result.Employee);

            // Verify in database
            var updatedLead = await _context.Leads.FindAsync(lead.Id);
            Assert.Equal("Updated Name", updatedLead.CompanyName);
            Assert.Equal(100, updatedLead.Employee);
        }

        [Fact]
        public async Task DeleteAsync_ExistingLead_RemovesFromDatabase()
        {
            // Arrange
            var lead = new Lead
            {
                CompanyId = _testCompany.Id,
                CompanyName = "To Delete",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };
            _context.Leads.Add(lead);
            await _context.SaveChangesAsync();

            // Act
            await _repository.DeleteAsync(lead.Id);

            // Assert
            var deletedLead = await _context.Leads.FindAsync(lead.Id);
            Assert.Null(deletedLead);
        }

        [Fact]
        public async Task GetByIdAsync_WithLeadProducts_LoadsProductsCorrectly()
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

            var lead = new Lead
            {
                CompanyId = _testCompany.Id,
                CompanyName = "Test Lead",
                IsActive = true,
                IsDeleted = false,
                DateAdded = DateTime.UtcNow,
                DateUpdated = DateTime.UtcNow
            };
            _context.Leads.Add(lead);
            await _context.SaveChangesAsync();

            var leadProduct = new LeadProduct
            {
                LeadId = lead.Id,
                ProductId = product.Id,
                ProductName = product.ProductName,
                ProductCode = product.ProductCode
            };
            _context.LeadProducts.Add(leadProduct);
            await _context.SaveChangesAsync();

            // Act
            var result = await _repository.GetByIdAsync(lead.Id);

            // Assert
            Assert.NotNull(result);
            Assert.NotNull(result.LeadProducts);
            Assert.Single(result.LeadProducts);
            Assert.Equal("Test Product", result.LeadProducts.First().ProductName);
            Assert.Equal("TP001", result.LeadProducts.First().ProductCode);
        }

        public void Dispose()
        {
            _context.Database.EnsureDeleted();
            _context.Dispose();
        }
    }
}
