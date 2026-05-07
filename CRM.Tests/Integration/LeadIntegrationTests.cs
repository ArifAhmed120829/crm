using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using CRM.Application;
using CRM.Application.DTOs;
using CRM.DataAccess.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CRM.Tests.Integration
{
    public class LeadIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> _factory;
        private readonly HttpClient _client;

        public LeadIntegrationTests(WebApplicationFactory<Program> factory)
        {
            _factory = factory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    // Remove the existing DbContext
                    var descriptor = services.SingleOrDefault(
                        d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));

                    if (descriptor != null)
                    {
                        services.Remove(descriptor);
                    }

                    // Add InMemory database for testing
                    services.AddDbContext<AppDbContext>(options =>
                    {
                        options.UseInMemoryDatabase("TestDatabase");
                    });

                    // Build service provider and seed test data
                    var sp = services.BuildServiceProvider();
                    using (var scope = sp.CreateScope())
                    {
                        var scopedServices = scope.ServiceProvider;
                        var db = scopedServices.GetRequiredService<AppDbContext>();

                        db.Database.EnsureCreated();

                        // Seed test company
                        if (!db.Companies.Any())
                        {
                            db.Companies.Add(new CRM.Core.Models.Company
                            {
                                Id = Guid.NewGuid(),
                                CompanyName = "Test Company",
                                CompanyShortName = "TEST",
                                IsActive = true,
                                IsDeleted = false,
                                DateAdded = DateTime.UtcNow,
                                DateUpdated = DateTime.UtcNow
                            });
                            db.SaveChanges();
                        }
                    }
                });
            });

            _client = _factory.CreateClient();
        }

        [Fact]
        public async Task GetLeads_ReturnsSuccessStatusCode()
        {
            // Act
            var response = await _client.GetAsync("/Lead/GetLeads");

            // Assert
            response.EnsureSuccessStatusCode();
            Assert.Equal("application/json", response.Content.Headers.ContentType.MediaType);
        }

        [Fact]
        public async Task CreateLead_WithValidData_ReturnsSuccess()
        {
            // Arrange
            var formData = new MultipartFormDataContent
            {
                { new StringContent("Integration Test Company"), "CompanyName" },
                { new StringContent("100"), "Employee" },
                { new StringContent("Test Product"), "ProductName" },
                { new StringContent(Guid.NewGuid().ToString()), "ProductId" },
                { new StringContent("TP001"), "ProductCode" },
                { new StringContent("Website"), "LeadSource" },
                { new StringContent("Online"), "Demonstration" },
                { new StringContent("John Doe"), "ContactPersons[0]" },
                { new StringContent("Manager"), "ContactDesignations[0]" },
                { new StringContent("john@test.com"), "ContactEmails[0]" },
                { new StringContent("1234567890"), "ContactPhones[0]" }
            };

            // Act
            var response = await _client.PostAsync("/Lead/Create", formData);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var content = await response.Content.ReadAsStringAsync();
            Assert.Contains("success", content);
        }

        [Fact]
        public async Task UpdateLead_WithoutNewDocument_PreservesDocument()
        {
            // This is the critical test for the document preservation bug fix!

            // Arrange - First create a lead with a document
            var createFormData = new MultipartFormDataContent
            {
                { new StringContent("Document Test Company"), "CompanyName" },
                { new StringContent("50"), "Employee" },
                { new StringContent("Test Product"), "ProductName" },
                { new StringContent(Guid.NewGuid().ToString()), "ProductId" },
                { new StringContent("TP001"), "ProductCode" },
                { new StringContent("Website"), "LeadSource" },
                { new StringContent("John Doe"), "ContactPersons[0]" }
            };

            // Simulate document upload
            var documentContent = new ByteArrayContent(Encoding.UTF8.GetBytes("Test document content"));
            documentContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
            createFormData.Add(documentContent, "DocumentFile", "test.pdf");

            var createResponse = await _client.PostAsync("/Lead/Create", createFormData);
            Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);

            var createContent = await createResponse.Content.ReadAsStringAsync();
            var createResult = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(createContent);
            var leadId = createResult["leadId"].GetGuid();

            // Act - Update the lead WITHOUT uploading a new document
            var updateFormData = new MultipartFormDataContent
            {
                { new StringContent(leadId.ToString()), "Id" },
                { new StringContent("Updated Company Name"), "CompanyName" },
                { new StringContent("75"), "Employee" },
                { new StringContent("Test Product"), "ProductName" },
                { new StringContent(Guid.NewGuid().ToString()), "ProductId" },
                { new StringContent("TP001"), "ProductCode" },
                { new StringContent("/uploads/documents/test.pdf"), "KeepExistingDocument" }, // KEY: This preserves the document
                { new StringContent("John Doe"), "ContactPersons[0]" }
            };

            var updateResponse = await _client.PutAsync($"/Lead/Update/{leadId}", updateFormData);

            // Assert
            Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

            // Verify the lead still has the document
            var getResponse = await _client.GetAsync($"/Lead/GetLead?id={leadId}");
            var getContent = await getResponse.Content.ReadAsStringAsync();
            var lead = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(getContent);

            Assert.True(lead.ContainsKey("document"));
            Assert.NotNull(lead["document"].GetString());
            Assert.NotEqual("", lead["document"].GetString());
        }

        [Fact]
        public async Task DeleteLead_ExistingLead_ReturnsSuccess()
        {
            // Arrange - Create a lead first
            var formData = new MultipartFormDataContent
            {
                { new StringContent("To Delete Company"), "CompanyName" },
                { new StringContent("Test Product"), "ProductName" },
                { new StringContent(Guid.NewGuid().ToString()), "ProductId" },
                { new StringContent("TP001"), "ProductCode" },
                { new StringContent("John Doe"), "ContactPersons[0]" }
            };

            var createResponse = await _client.PostAsync("/Lead/Create", formData);
            var createContent = await createResponse.Content.ReadAsStringAsync();
            var createResult = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(createContent);
            var leadId = createResult["leadId"].GetGuid();

            // Act
            var deleteResponse = await _client.DeleteAsync($"/Lead/Delete/{leadId}");

            // Assert
            Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
            var deleteContent = await deleteResponse.Content.ReadAsStringAsync();
            Assert.Contains("success", deleteContent);
        }
    }
}
