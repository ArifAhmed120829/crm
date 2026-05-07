using Microsoft.AspNetCore.Mvc;
using CRM.Core.Models;
using CRM.DataAccess.Repositories;
using CRM.DataAccess.Data;
using CRM.Application.DTOs;
using CRM.Application.Attributes;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.IO;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "Manager", "TeamLead")]
    public class DealController : Controller
    {
        private readonly IDealRepository _dealRepository;
        private readonly AppDbContext _context;

        public DealController(IDealRepository dealRepository, AppDbContext context)
        {
            _dealRepository = dealRepository;
            _context = context;
        }

        // View: GET /Deal
        public async Task<IActionResult> Index()
        {
            // Get all active products for the product dropdown
            var products = await _context.Products
                .Where(p => !p.IsDeleted)
                .OrderBy(p => p.ProductName)
                .Select(p => new ProductDto
                {
                    Id = p.Id,
                    ProductName = p.ProductName,
                    ProductCode = p.ProductCode
                })
                .ToListAsync();
            
            ViewBag.Products = products;
            
            return View();
        }

        // API: GET /Deal/GetDeals
        [HttpGet]
        public async Task<IActionResult> GetDeals()
        {
            try
            {
                var deals = await _dealRepository.GetAllAsync();
                
                // Filter out soft-deleted deals
                var activeDeals = deals.Where(d => !d.IsDeleted).ToList();
                
                // Load all contacts for these deals in one query
                var dealIds = activeDeals.Select(d => d.Id).ToList();
                var allContacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Deal && dealIds.Contains(cp.EntityId) && !cp.IsDeleted)
                    .ToListAsync();
                
                var dealDtos = activeDeals.Select(d => {
                    var contacts = allContacts.Where(cp => cp.EntityId == d.Id).ToList();
                    var contactsJson = contacts.Any() 
                        ? System.Text.Json.JsonSerializer.Serialize(contacts.Select(c => new { 
                            name = c.Name, 
                            designation = c.Designation,
                            email = c.Email,
                            phone = c.Phone
                        }))
                        : "";
                    
                    // Create semicolon-separated strings for export
                    var contactNames = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Name)) : "";
                    var contactDesignations = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Designation ?? "")) : "";
                    var contactEmails = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Email ?? "")) : "";
                    var contactPhones = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Phone ?? "")) : "";
                    
                    return new
                    {
                        id = d.Id,
                        no = d.DealNumber ?? "N/A",
                        company = d.CompName ?? "",
                        productId = d.ProductId,
                        productCode = d.ProductCode ?? "",
                        productName = d.ProductName ?? "",
                        proceedToAccount = d.ProceedToAccount == true ? "Yes" : "No",
                        campaignName = d.CampaignName ?? "",
                        leadSource = d.LeadSource ?? "",
                        expectedRevenue = d.ExpectedRevenue ?? 0,
                        startDate = d.StartDate,
                        endDate = d.EndDate,
                        contactPerson = contacts.Any() ? contacts.First().Name : "",
                        contactPersonsData = contactsJson,
                        // Export fields with semicolon separators
                        contactName = contactNames,
                        contactDesignation = contactDesignations,
                        contactEmail = contactEmails,
                        contactPhone = contactPhones,
                        probability = d.Probality ?? 0,
                        amount = d.Amount ?? 0,
                        action = ""
                    };
                }).ToList();

                return Json(dealDtos);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving deals", error = ex.Message });
            }
        }

        // API: POST /Deal/Create
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Create([FromForm] CreateDealDto dto)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return BadRequest(new { success = false, message = "Validation failed", errors = errors });
            }

            try
            {
                // Get the first company from database (TODO: implement proper company selection)
                var company = await _context.Companies.FirstOrDefaultAsync();
                if (company == null)
                {
                    return BadRequest(new { success = false, message = "No company found. Please create a company first." });
                }

                // Generate sequential deal number
                var lastDeal = await _context.Deals
                    .Where(d => !d.IsDeleted && d.DealNumber != null)
                    .OrderByDescending(d => d.DateAdded)
                    .FirstOrDefaultAsync();
                
                int nextNumber = 1;
                if (lastDeal != null && !string.IsNullOrEmpty(lastDeal.DealNumber))
                {
                    // Extract number from "D-00001" format
                    var numberPart = lastDeal.DealNumber.Replace("D-", "");
                    if (int.TryParse(numberPart, out int lastNumber))
                    {
                        nextNumber = lastNumber + 1;
                    }
                }
                
                string dealNumber = $"D-{nextNumber:D5}"; // Format as D-00001

                var deal = new Deal
                {
                    // BaseMix required properties
                    CompanyId = company.Id,
                    
                    // Deal number
                    DealNumber = dealNumber,
                    
                    // Deal properties
                    CompName = dto.CompName,
                    ProductId = dto.ProductId,
                    ProductName = dto.ProductName,
                    ProductCode = dto.ProductCode,
                    CampaignName = dto.CampaignName,
                    LeadSource = dto.LeadSource,
                    ExpectedRevenue = dto.ExpectedRevenue,
                    Probality = dto.Probality,
                    Amount = dto.Amount,
                    ProceedToAccount = dto.ProceedToAccount,
                    StartDate = dto.StartDate.HasValue ? DateTime.SpecifyKind(dto.StartDate.Value, DateTimeKind.Utc) : null,
                    EndDate = dto.EndDate.HasValue ? DateTime.SpecifyKind(dto.EndDate.Value, DateTimeKind.Utc) : null
                };

                var createdDeal = await _dealRepository.CreateAsync(deal);

                // Handle ContactPersons from the array
                var contactPersonsList = new List<ContactPerson>();
                
                if (dto.ContactPersons != null && dto.ContactPersons.Any())
                {
                    for (int i = 0; i < dto.ContactPersons.Count; i++)
                    {
                        if (!string.IsNullOrEmpty(dto.ContactPersons[i]))
                        {
                            contactPersonsList.Add(new ContactPerson
                            {
                                EntityType = CRM.Core.Enums.EntityType.Deal,
                                EntityId = createdDeal.Id,
                                Name = dto.ContactPersons[i],
                                Designation = dto.ContactDesignations != null && i < dto.ContactDesignations.Count 
                                    ? dto.ContactDesignations[i] 
                                    : null,
                                Email = dto.ContactEmails != null && i < dto.ContactEmails.Count 
                                    ? dto.ContactEmails[i] 
                                    : null,
                                Phone = dto.ContactPhones != null && i < dto.ContactPhones.Count 
                                    ? dto.ContactPhones[i] 
                                    : null
                            });
                        }
                    }
                }
                
                // Save all contact persons
                if (contactPersonsList.Any())
                {
                    _context.ContactPersons.AddRange(contactPersonsList);
                    await _context.SaveChangesAsync();
                }

                return Json(new { success = true, message = "Deal created successfully", dealId = createdDeal.Id });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception creating deal: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return Json(new { success = false, message = "Error creating deal", error = ex.Message });
            }
        }

        // API: GET /Deal/GetDeal/5
        [HttpGet]
        public async Task<IActionResult> GetDeal(Guid id)
        {
            try
            {
                var deal = await _dealRepository.GetByIdAsync(id);
                if (deal == null)
                {
                    return NotFound(new { success = false, message = "Deal not found" });
                }

                // Load contacts separately
                var contacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Deal && cp.EntityId == id && !cp.IsDeleted)
                    .ToListAsync();

                var dealDto = new
                {
                    id = deal.Id,
                    compName = deal.CompName,
                    productId = deal.ProductId,
                    productName = deal.ProductName,
                    productCode = deal.ProductCode,
                    campaignName = deal.CampaignName,
                    leadSource = deal.LeadSource,
                    expectedRevenue = deal.ExpectedRevenue,
                    probality = deal.Probality,
                    amount = deal.Amount,
                    proceedToAccount = deal.ProceedToAccount,
                    startDate = deal.StartDate,
                    endDate = deal.EndDate,
                    contactPersons = contacts.Select(cp => new
                    {
                        name = cp.Name,
                        designation = cp.Designation,
                        email = cp.Email,
                        phone = cp.Phone
                    }).ToList()
                };

                return Json(dealDto);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving deal", error = ex.Message });
            }
        }

        // API: PUT /Deal/Update/5
        [HttpPut]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Update(Guid id, [FromForm] CreateDealDto dto)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return BadRequest(new { success = false, message = "Validation failed", errors = errors });
            }

            try
            {
                var existingDeal = await _context.Deals
                    .FirstOrDefaultAsync(d => d.Id == id);

                if (existingDeal == null)
                {
                    return NotFound(new { success = false, message = "Deal not found" });
                }

                // Update deal properties
                existingDeal.CompName = dto.CompName;
                existingDeal.ProductId = dto.ProductId;
                existingDeal.ProductName = dto.ProductName;
                existingDeal.ProductCode = dto.ProductCode;
                existingDeal.CampaignName = dto.CampaignName;
                existingDeal.LeadSource = dto.LeadSource;
                existingDeal.ExpectedRevenue = dto.ExpectedRevenue;
                existingDeal.Probality = dto.Probality;
                existingDeal.Amount = dto.Amount;
                existingDeal.ProceedToAccount = dto.ProceedToAccount;
                existingDeal.StartDate = dto.StartDate.HasValue ? DateTime.SpecifyKind(dto.StartDate.Value, DateTimeKind.Utc) : null;
                existingDeal.EndDate = dto.EndDate.HasValue ? DateTime.SpecifyKind(dto.EndDate.Value, DateTimeKind.Utc) : null;

                // Remove existing contact persons - soft delete
                var existingContacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Deal && cp.EntityId == existingDeal.Id && !cp.IsDeleted)
                    .ToListAsync();
                
                foreach (var contact in existingContacts)
                {
                    contact.IsDeleted = true;
                    contact.DateDeleted = DateTime.UtcNow;
                }
                
                if (existingContacts.Any())
                {
                    _context.ContactPersons.UpdateRange(existingContacts);
                    await _context.SaveChangesAsync();
                }

                // Add new contact persons
                var contactPersonsList = new List<ContactPerson>();
                
                if (dto.ContactPersons != null && dto.ContactPersons.Any())
                {
                    for (int i = 0; i < dto.ContactPersons.Count; i++)
                    {
                        if (!string.IsNullOrEmpty(dto.ContactPersons[i]))
                        {
                            contactPersonsList.Add(new ContactPerson
                            {
                                EntityType = CRM.Core.Enums.EntityType.Deal,
                                EntityId = existingDeal.Id,
                                Name = dto.ContactPersons[i],
                                Designation = dto.ContactDesignations != null && i < dto.ContactDesignations.Count 
                                    ? dto.ContactDesignations[i] 
                                    : null,
                                Email = dto.ContactEmails != null && i < dto.ContactEmails.Count 
                                    ? dto.ContactEmails[i] 
                                    : null,
                                Phone = dto.ContactPhones != null && i < dto.ContactPhones.Count 
                                    ? dto.ContactPhones[i] 
                                    : null
                            });
                        }
                    }
                }

                // Save new contact persons
                if (contactPersonsList.Any())
                {
                    _context.ContactPersons.AddRange(contactPersonsList);
                    await _context.SaveChangesAsync();
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Deal updated successfully" });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception updating deal: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return Json(new { success = false, message = "Error updating deal", error = ex.Message });
            }
        }

        // API: DELETE /Deal/Delete/5
        [HttpDelete]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                var deal = await _dealRepository.GetByIdAsync(id);
                if (deal == null)
                {
                    return NotFound(new { success = false, message = "Deal not found" });
                }

                // Soft delete
                deal.IsDeleted = true;
                deal.DateDeleted = DateTime.UtcNow;
                await _dealRepository.UpdateAsync(deal);

                return Json(new { success = true, message = "Deal deleted successfully" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Error deleting deal", error = ex.Message });
            }
        }

        // API: POST /Deal/BulkDelete
        [HttpPost]
        public async Task<IActionResult> BulkDelete([FromBody] List<Guid> dealIds)
        {
            try
            {
                if (dealIds == null || !dealIds.Any())
                {
                    return BadRequest(new { success = false, message = "No deals selected for deletion" });
                }

                int deletedCount = 0;
                foreach (var dealId in dealIds)
                {
                    var deal = await _dealRepository.GetByIdAsync(dealId);
                    if (deal != null && !deal.IsDeleted)
                    {
                        deal.IsDeleted = true;
                        deal.DateDeleted = DateTime.UtcNow;
                        await _dealRepository.UpdateAsync(deal);
                        deletedCount++;
                    }
                }

                return Json(new { success = true, message = $"{deletedCount} deal(s) deleted successfully" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Error deleting deals", error = ex.Message });
            }
        }

        // API: POST /Deal/UpdateProceedToAccount/5
        [HttpPost]
        public async Task<IActionResult> UpdateProceedToAccount(Guid id, [FromBody] UpdateProceedToAccountDto dto)
        {
            try
            {
                var deal = await _context.Deals
                    .Include(d => d.Product)
                    .FirstOrDefaultAsync(d => d.Id == id);
                    
                if (deal == null)
                {
                    return NotFound(new { success = false, message = "Deal not found" });
                }

                deal.ProceedToAccount = dto.ProceedToAccount;
                deal.DateUpdated = DateTime.UtcNow;

                // If checking the box, create or restore an Account
                if (dto.ProceedToAccount == true)
                {
                    // Check if account already exists for this deal (including soft-deleted)
                    var existingAccount = await _context.Accounts
                        .FirstOrDefaultAsync(a => a.DealId == deal.Id);

                    if (existingAccount == null)
                    {
                        // Get contact persons from deal
                        var dealContacts = await _context.ContactPersons
                            .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Deal && cp.EntityId == deal.Id && !cp.IsDeleted)
                            .ToListAsync();
                        
                        // Create new Account linked to this Deal
                        var account = new Account
                        {
                            DealId = deal.Id,
                            AccountName = deal.CompName,
                            ProductId = deal.ProductId,
                            ProductName = deal.ProductName,
                            ProductCode = deal.ProductCode,
                            Email = dealContacts.FirstOrDefault()?.Email,
                            PhoneNumber = dealContacts.FirstOrDefault()?.Phone,
                            StartDate = deal.StartDate,
                            EndDate = deal.EndDate,
                            Status = "Active",
                            CompanyId = deal.CompanyId,
                            DateAdded = DateTime.UtcNow,
                            IsActive = true,
                            IsDeleted = false
                        };

                        _context.Accounts.Add(account);
                        await _context.SaveChangesAsync();

                        // Copy contact persons to the account using the new snapshot model
                        foreach (var dealContact in dealContacts)
                        {
                            var accountContact = new ContactPerson
                            {
                                EntityType = CRM.Core.Enums.EntityType.Account,
                                EntityId = account.Id,
                                Name = dealContact.Name,
                                Designation = dealContact.Designation,
                                Email = dealContact.Email,
                                Phone = dealContact.Phone,
                                IsActive = true,
                                IsDeleted = false,
                                DateAdded = DateTime.UtcNow
                            };
                            _context.ContactPersons.Add(accountContact);
                        }

                        deal.AccountName = deal.CompName;
                    }
                    else
                    {
                        // Get contact persons from deal to sync
                        var dealContacts = await _context.ContactPersons
                            .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Deal && cp.EntityId == deal.Id && !cp.IsDeleted)
                            .ToListAsync();
                        
                        // Account exists, restore it if it was soft-deleted
                        if (existingAccount.IsDeleted)
                        {
                            existingAccount.IsDeleted = false;
                            existingAccount.DateDeleted = null;
                            existingAccount.DateUpdated = DateTime.UtcNow;
                            existingAccount.IsActive = true;
                            
                            // Update dates from deal
                            existingAccount.StartDate = deal.StartDate;
                            existingAccount.EndDate = deal.EndDate;
                            
                            // Restore the contact persons that belong to this account
                            var accountContacts = await _context.ContactPersons
                                .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Account && cp.EntityId == existingAccount.Id && cp.IsDeleted)
                                .ToListAsync();
                            
                            foreach (var contact in accountContacts)
                            {
                                contact.IsDeleted = false;
                                contact.DateDeleted = null;
                                contact.IsActive = true;
                            }
                            
                            if (accountContacts.Any())
                            {
                                _context.ContactPersons.UpdateRange(accountContacts);
                            }
                        }
                        else
                        {
                            // Account exists and is active, update dates from deal
                            existingAccount.StartDate = deal.StartDate;
                            existingAccount.EndDate = deal.EndDate;
                            existingAccount.DateUpdated = DateTime.UtcNow;
                        }
                        
                        // Sync contact persons from deal to account (for both restored and active accounts)
                        // First, soft-delete existing account contacts
                        var existingAccountContacts = await _context.ContactPersons
                            .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Account && cp.EntityId == existingAccount.Id && !cp.IsDeleted)
                            .ToListAsync();
                        
                        foreach (var contact in existingAccountContacts)
                        {
                            contact.IsDeleted = true;
                            contact.DateDeleted = DateTime.UtcNow;
                            contact.IsActive = false;
                        }
                        
                        if (existingAccountContacts.Any())
                        {
                            _context.ContactPersons.UpdateRange(existingAccountContacts);
                        }
                        
                        // Then, copy fresh contacts from deal
                        foreach (var dealContact in dealContacts)
                        {
                            var accountContact = new ContactPerson
                            {
                                EntityType = CRM.Core.Enums.EntityType.Account,
                                EntityId = existingAccount.Id,
                                Name = dealContact.Name,
                                Designation = dealContact.Designation,
                                Email = dealContact.Email,
                                Phone = dealContact.Phone,
                                IsActive = true,
                                IsDeleted = false,
                                DateAdded = DateTime.UtcNow
                            };
                            _context.ContactPersons.Add(accountContact);
                        }
                        
                        deal.AccountName = existingAccount.AccountName;
                    }
                }
                else
                {
                    // If unchecking, soft-delete the linked account and its contacts
                    var linkedAccount = await _context.Accounts
                        .FirstOrDefaultAsync(a => a.DealId == deal.Id && !a.IsDeleted);
                    
                    if (linkedAccount != null)
                    {
                        linkedAccount.IsDeleted = true;
                        linkedAccount.DateDeleted = DateTime.UtcNow;
                        linkedAccount.IsActive = false;
                        
                        // Also soft-delete the contact persons that belong to this account
                        var accountContacts = await _context.ContactPersons
                            .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Account && cp.EntityId == linkedAccount.Id && !cp.IsDeleted)
                            .ToListAsync();
                        
                        foreach (var contact in accountContacts)
                        {
                            contact.IsDeleted = true;
                            contact.DateDeleted = DateTime.UtcNow;
                            contact.IsActive = false;
                        }
                        
                        if (accountContacts.Any())
                        {
                            _context.ContactPersons.UpdateRange(accountContacts);
                        }
                    }
                    
                    deal.AccountName = null;
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Proceed to Account updated successfully" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Error updating Proceed to Account", error = ex.Message });
            }
        }

        // API: POST /Deal/Import
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Import()
        {
            Console.WriteLine("Import endpoint called");
            
            // Check if file exists in request
            var file = Request.Form.Files.FirstOrDefault();
            Console.WriteLine($"File from form: {file?.FileName ?? "null"}");
            
            if (file == null || file.Length == 0)
            {
                Console.WriteLine("No file uploaded or file is empty");
                return BadRequest(new { success = false, message = "No file uploaded. Please select a CSV or Excel file." });
            }

            Console.WriteLine($"File name: {file.FileName}, Size: {file.Length}");

            try
            {
                var company = await _context.Companies.FirstOrDefaultAsync();
                if (company == null)
                {
                    Console.WriteLine("No company found in database");
                    return BadRequest(new { success = false, message = "No company found in the system. Please create a company first in the admin settings." });
                }

                Console.WriteLine($"Company found: {company.Id}");

                var deals = new List<DealImportResult>();
                var extension = Path.GetExtension(file.FileName).ToLower();
                Console.WriteLine($"File extension: {extension}");

                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);
                    stream.Position = 0;
                    Console.WriteLine($"Stream length: {stream.Length}");

                    if (extension == ".csv")
                    {
                        deals = ParseCsv(stream, company.Id);
                    }
                    else if (extension == ".xlsx" || extension == ".xls")
                    {
                        deals = ParseExcel(stream, company.Id);
                    }
                    else
                    {
                        return BadRequest(new { success = false, message = $"Invalid file format '{extension}'. Only CSV (.csv) and Excel (.xlsx, .xls) files are supported." });
                    }
                }

                Console.WriteLine($"Parsed {deals.Count} deals");

                if (!deals.Any())
                {
                    return BadRequest(new { success = false, message = "No valid deals found in the file. Please ensure the file has a header row and at least one data row with a Company name." });
                }

                // Save deals to database first
                var dealsToAdd = deals.Select(d => d.Deal).ToList();
                await _context.Deals.AddRangeAsync(dealsToAdd);
                await _context.SaveChangesAsync();

                // Now save contacts with proper EntityType and EntityId
                var contactsToAdd = new List<ContactPerson>();
                for (int i = 0; i < deals.Count; i++)
                {
                    var dealResult = deals[i];
                    var deal = dealsToAdd[i];
                    
                    foreach (var contact in dealResult.Contacts)
                    {
                        contact.EntityType = CRM.Core.Enums.EntityType.Deal;
                        contact.EntityId = deal.Id;
                        contactsToAdd.Add(contact);
                    }
                }
                
                if (contactsToAdd.Any())
                {
                    await _context.ContactPersons.AddRangeAsync(contactsToAdd);
                    await _context.SaveChangesAsync();
                }

                Console.WriteLine("Deals saved successfully");
                return Json(new { success = true, message = $"{dealsToAdd.Count} deal(s) imported successfully", count = dealsToAdd.Count });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception importing deals: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"Inner exception: {ex.InnerException.Message}");
                }
                return StatusCode(500, new { success = false, message = "Error importing deals", error = ex.Message });
            }
        }

        private List<DealImportResult> ParseCsv(Stream stream, Guid companyId)
        {
            var deals = new List<DealImportResult>();
            using (var reader = new StreamReader(stream))
            {
                var headerLine = reader.ReadLine();
                if (string.IsNullOrEmpty(headerLine)) return deals;

                var headers = ParseCsvLine(headerLine).Select(h => h.Trim().Trim('"').ToLower()).ToArray();

                while (!reader.EndOfStream)
                {
                    var line = reader.ReadLine();
                    if (string.IsNullOrEmpty(line)) continue;

                    var values = ParseCsvLine(line).Select(v => v.Trim().Trim('"')).ToArray();
                    var deal = MapDealFromRow(headers, values, companyId);
                    if (deal != null) deals.Add(deal);
                }
            }
            return deals;
        }

        private string[] ParseCsvLine(string line)
        {
            var values = new List<string>();
            var currentValue = new System.Text.StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (c == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (c == ',' && !inQuotes)
                {
                    values.Add(currentValue.ToString());
                    currentValue.Clear();
                }
                else
                {
                    currentValue.Append(c);
                }
            }

            values.Add(currentValue.ToString());
            return values.ToArray();
        }

        private List<DealImportResult> ParseExcel(Stream stream, Guid companyId)
        {
            var deals = new List<DealImportResult>();
            
            using (var package = new OfficeOpenXml.ExcelPackage(stream))
            {
                var worksheet = package.Workbook.Worksheets[0];
                var rowCount = worksheet.Dimension?.Rows ?? 0;
                var colCount = worksheet.Dimension?.Columns ?? 0;

                if (rowCount < 2) return deals;

                // Read headers from first row
                var headers = new string[colCount];
                for (int col = 1; col <= colCount; col++)
                {
                    headers[col - 1] = worksheet.Cells[1, col].Value?.ToString()?.Trim().ToLower() ?? "";
                }

                // Read data rows
                for (int row = 2; row <= rowCount; row++)
                {
                    var values = new string[colCount];
                    for (int col = 1; col <= colCount; col++)
                    {
                        values[col - 1] = worksheet.Cells[row, col].Value?.ToString()?.Trim() ?? "";
                    }

                    var deal = MapDealFromRow(headers, values, companyId);
                    if (deal != null) deals.Add(deal);
                }
            }

            return deals;
        }

        private class DealImportResult
        {
            public Deal Deal { get; set; }
            public List<ContactPerson> Contacts { get; set; } = new List<ContactPerson>();
        }

        private DealImportResult? MapDealFromRow(string[] headers, string[] values, Guid companyId)
        {
            if (values.Length != headers.Length) return null;

            var deal = new Deal { CompanyId = companyId };
            var contactNames = new List<string>();
            var contactDesignations = new List<string>();
            var contactEmails = new List<string>();
            var contactPhones = new List<string>();

            for (int i = 0; i < headers.Length; i++)
            {
                var header = headers[i];
                var value = values[i];

                switch (header)
                {
                    case "company":
                    case "companyname":
                    case "compname":
                        deal.CompName = value;
                        break;
                    case "productname":
                    case "product name":
                    case "product":
                        deal.ProductName = value;
                        break;
                    case "productcode":
                    case "product code":
                        deal.ProductCode = value;
                        break;
                    case "campaignname":
                    case "campaign name":
                    case "campaign":
                        deal.CampaignName = value;
                        break;
                    case "leadsource":
                    case "lead source":
                    case "source":
                        deal.LeadSource = value;
                        break;
                    case "startdate":
                    case "start date":
                    case "start_date":
                        if (!string.IsNullOrEmpty(value))
                        {
                            // Try multiple date formats
                            DateTime parsedDate;
                            if (DateTime.TryParseExact(value, new[] { "dd-MMM-yyyy", "dd-MM-yyyy", "dd/MM/yyyy", "yyyy-MM-dd", "MM/dd/yyyy" }, 
                                System.Globalization.CultureInfo.InvariantCulture, 
                                System.Globalization.DateTimeStyles.None, out parsedDate))
                            {
                                deal.StartDate = parsedDate;
                            }
                            else if (DateTime.TryParse(value, out parsedDate))
                            {
                                deal.StartDate = parsedDate;
                            }
                        }
                        break;
                    case "enddate":
                    case "end date":
                    case "end_date":
                        if (!string.IsNullOrEmpty(value))
                        {
                            // Try multiple date formats
                            DateTime parsedDate;
                            if (DateTime.TryParseExact(value, new[] { "dd-MMM-yyyy", "dd-MM-yyyy", "dd/MM/yyyy", "yyyy-MM-dd", "MM/dd/yyyy" }, 
                                System.Globalization.CultureInfo.InvariantCulture, 
                                System.Globalization.DateTimeStyles.None, out parsedDate))
                            {
                                deal.EndDate = parsedDate;
                            }
                            else if (DateTime.TryParse(value, out parsedDate))
                            {
                                deal.EndDate = parsedDate;
                            }
                        }
                        break;
                    case "expectedrevenue":
                    case "expected revenue":
                        if (double.TryParse(value, out var expectedRevenue))
                            deal.ExpectedRevenue = expectedRevenue;
                        break;
                    case "probability":
                    case "probality":
                        if (double.TryParse(value, out var probability))
                            deal.Probality = probability;
                        break;
                    case "amount":
                        if (double.TryParse(value, out var amount))
                            deal.Amount = amount;
                        break;
                    case "contactname":
                    case "contact name":
                    case "contactpersonname":
                    case "contact person name":
                        // Split by semicolon or comma for multiple contacts
                        contactNames = value.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(n => n.Trim()).Where(n => !string.IsNullOrEmpty(n)).ToList();
                        break;
                    case "contactdesignation":
                    case "contact designation":
                    case "designation":
                        contactDesignations = value.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(d => d.Trim()).ToList();
                        break;
                    case "contactemail":
                    case "contact email":
                    case "email":
                        contactEmails = value.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(e => e.Trim()).ToList();
                        break;
                    case "contactphone":
                    case "contact phone":
                    case "phone":
                        contactPhones = value.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).ToList();
                        break;
                    case "proceedtoaccount":
                    case "proceed to account":
                        deal.ProceedToAccount = value.ToLower() == "yes" || value.ToLower() == "true" || value == "1";
                        break;
                }
            }

            // Validate required fields
            if (string.IsNullOrEmpty(deal.CompName))
                return null;

            // Build ContactPersons list from the parsed data
            var contacts = new List<ContactPerson>();
            if (contactNames.Any())
            {
                for (int i = 0; i < contactNames.Count; i++)
                {
                    var contactPerson = new ContactPerson
                    {
                        Name = contactNames[i],
                        Designation = i < contactDesignations.Count ? contactDesignations[i] : null,
                        Email = i < contactEmails.Count ? contactEmails[i] : null,
                        Phone = i < contactPhones.Count ? contactPhones[i] : null
                    };
                    contacts.Add(contactPerson);
                }
                
                // Set ContactPersonName for backward compatibility
                deal.ContactPersonName = contactNames.First();
            }

            return new DealImportResult { Deal = deal, Contacts = contacts };
        }
    }
}
