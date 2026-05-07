using Microsoft.AspNetCore.Mvc;
using CRM.Core.Models;
using CRM.DataAccess.Repositories;
using CRM.DataAccess.Data;
using CRM.Application.DTOs;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers
{
    public class AccountController : Controller
    {
        private readonly IAccountRepository _accountRepository;
        private readonly AppDbContext _context;

        public AccountController(IAccountRepository accountRepository, AppDbContext context)
        {
            _accountRepository = accountRepository;
            _context = context;
        }

        // View: GET /Account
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

        // API: GET /Account/GetAccounts
        [HttpGet]
        public async Task<IActionResult> GetAccounts()
        {
            try
            {
                var accounts = await _context.Accounts
                    .Include(a => a.Deal)
                    .Include(a => a.Product)
                    .Include(a => a.ClientCompany)
                    .Where(a => !a.IsDeleted)
                    .ToListAsync();
                
                // Load all contacts for these accounts in one query
                var accountIds = accounts.Select(a => a.Id).ToList();
                var allContacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Account && accountIds.Contains(cp.EntityId) && !cp.IsDeleted)
                    .ToListAsync();
                
                var accountDtos = accounts.Select(a => {
                    var contacts = allContacts.Where(cp => cp.EntityId == a.Id).ToList();
                    
                    // Prepare contact persons data for JSON serialization
                    var contactPersonsData = contacts.Select(c => new {
                        name = c.Name ?? "",
                        designation = c.Designation ?? "",
                        email = c.Email ?? "",
                        phone = c.Phone ?? ""
                    }).ToList();
                    
                    return new
                    {
                        id = a.Id,
                        // Get company name from linked Deal if available, otherwise fallback
                        company = a.Deal?.CompName ?? a.ClientCompany?.CompName ?? a.AccountName ?? "",
                        // Use direct ProductName and ProductCode fields
                        productName = a.ProductName ?? "",
                        productCode = a.ProductCode ?? "",
                        accountName = a.AccountName ?? "",
                        phoneNumber = a.PhoneNumber ?? "",
                        email = a.Email ?? "",
                        startDate = a.StartDate,
                        endDate = a.EndDate,
                        // Contact person display field (first contact name)
                        contactPerson = contacts.Any() ? contacts.First().Name : "",
                        // Contact persons data as JSON string
                        contactPersonsData = contacts.Any() ? System.Text.Json.JsonSerializer.Serialize(contactPersonsData) : "",
                        // Contact person fields with semicolon separators (for export)
                        contactName = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Name)) : "",
                        contactDesignation = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Designation ?? "")) : "",
                        contactEmail = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Email ?? "")) : "",
                        contactPhone = contacts.Any() ? string.Join("; ", contacts.Select(c => c.Phone ?? "")) : "",
                        action = ""
                    };
                }).ToList();

                return Json(accountDtos);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving accounts", error = ex.Message });
            }
        }

        // API: POST /Account/Create
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Create([FromForm] CreateAccountDto dto)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return BadRequest(new { success = false, message = "Validation failed", errors = errors });
            }

            try
            {
                // Get the first company from database
                var company = await _context.Companies.FirstOrDefaultAsync();
                if (company == null)
                {
                    return BadRequest(new { success = false, message = "No company found. Please create a company first." });
                }

                var account = new Account
                {
                    CompanyId = company.Id,
                    ProductId = dto.ProductId,
                    AccountName = dto.CompanyName, // Use CompanyName as AccountName
                    PhoneNumber = dto.PhoneNumber,
                    Email = dto.Email,
                    StartDate = dto.StartDate.HasValue ? DateTime.SpecifyKind(dto.StartDate.Value, DateTimeKind.Utc) : null,
                    EndDate = dto.EndDate.HasValue ? DateTime.SpecifyKind(dto.EndDate.Value, DateTimeKind.Utc) : null
                };

                // Look up product to get ProductName and ProductCode
                if (dto.ProductId.HasValue)
                {
                    var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == dto.ProductId.Value);
                    if (product != null)
                    {
                        account.ProductName = product.ProductName;
                        account.ProductCode = product.ProductCode;
                    }
                }

                var createdAccount = await _accountRepository.CreateAsync(account);

                // Handle ContactPersons - create contact person records
                var contactPersonsList = new List<ContactPerson>();
                
                if (dto.ContactPersons != null && dto.ContactPersons.Any())
                {
                    for (int i = 0; i < dto.ContactPersons.Count; i++)
                    {
                        if (!string.IsNullOrEmpty(dto.ContactPersons[i]))
                        {
                            contactPersonsList.Add(new ContactPerson
                            {
                                EntityType = CRM.Core.Enums.EntityType.Account,
                                EntityId = createdAccount.Id,
                                Name = dto.ContactPersons[i],
                                Designation = dto.ContactDesignations != null && i < dto.ContactDesignations.Count 
                                    ? dto.ContactDesignations[i] 
                                    : null,
                                Email = dto.ContactEmails != null && i < dto.ContactEmails.Count 
                                    ? dto.ContactEmails[i] 
                                    : null,
                                Phone = dto.ContactPhones != null && i < dto.ContactPhones.Count 
                                    ? dto.ContactPhones[i] 
                                    : null,
                                IsActive = true,
                                IsDeleted = false,
                                DateAdded = DateTime.UtcNow
                            });
                        }
                    }
                }
                
                if (contactPersonsList.Any())
                {
                    _context.ContactPersons.AddRange(contactPersonsList);
                    await _context.SaveChangesAsync();
                }

                return Json(new { success = true, message = "Account created successfully", accountId = createdAccount.Id });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception creating account: {ex.Message}");
                return Json(new { success = false, message = "Error creating account", error = ex.Message });
            }
        }

        // API: GET /Account/GetAccount/5
        [HttpGet]
        public async Task<IActionResult> GetAccount(Guid id)
        {
            try
            {
                var account = await _accountRepository.GetByIdAsync(id);
                if (account == null)
                {
                    return NotFound(new { success = false, message = "Account not found" });
                }

                // Load contacts separately
                var contacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Account && cp.EntityId == id && !cp.IsDeleted)
                    .ToListAsync();

                var accountDto = new
                {
                    id = account.Id,
                    companyName = account.AccountName, // AccountName is actually the company name
                    productId = account.ProductId,
                    productName = account.ProductName,
                    productCode = account.ProductCode,
                    phoneNumber = account.PhoneNumber,
                    email = account.Email,
                    startDate = account.StartDate,
                    endDate = account.EndDate,
                    contactPersons = contacts.Select(cp => new {
                        name = cp.Name,
                        designation = cp.Designation,
                        email = cp.Email,
                        phone = cp.Phone
                    }).ToList()
                };

                return Json(accountDto);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving account", error = ex.Message });
            }
        }

        // API: PUT /Account/Update/5
        [HttpPut]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Update(Guid id, [FromForm] CreateAccountDto dto)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return BadRequest(new { success = false, message = "Validation failed", errors = errors });
            }

            try
            {
                var existingAccount = await _accountRepository.GetByIdAsync(id);
                if (existingAccount == null)
                {
                    return NotFound(new { success = false, message = "Account not found" });
                }

                existingAccount.ProductId = dto.ProductId;
                existingAccount.AccountName = dto.CompanyName; // Use CompanyName as AccountName
                existingAccount.PhoneNumber = dto.PhoneNumber;
                existingAccount.Email = dto.Email;
                existingAccount.StartDate = dto.StartDate.HasValue ? DateTime.SpecifyKind(dto.StartDate.Value, DateTimeKind.Utc) : null;
                existingAccount.EndDate = dto.EndDate.HasValue ? DateTime.SpecifyKind(dto.EndDate.Value, DateTimeKind.Utc) : null;

                // Look up product to get ProductName and ProductCode
                if (dto.ProductId.HasValue)
                {
                    var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == dto.ProductId.Value);
                    if (product != null)
                    {
                        existingAccount.ProductName = product.ProductName;
                        existingAccount.ProductCode = product.ProductCode;
                    }
                }
                else
                {
                    existingAccount.ProductName = null;
                    existingAccount.ProductCode = null;
                }

                await _accountRepository.UpdateAsync(existingAccount);

                // Handle ContactPersons update - soft delete old ones and add new ones
                // Soft delete the old contact persons that belong to this account
                var existingContacts = await _context.ContactPersons
                    .Where(cp => cp.EntityType == CRM.Core.Enums.EntityType.Account && cp.EntityId == existingAccount.Id && !cp.IsDeleted)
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
                                EntityType = CRM.Core.Enums.EntityType.Account,
                                EntityId = existingAccount.Id,
                                Name = dto.ContactPersons[i],
                                Designation = dto.ContactDesignations != null && i < dto.ContactDesignations.Count 
                                    ? dto.ContactDesignations[i] 
                                    : null,
                                Email = dto.ContactEmails != null && i < dto.ContactEmails.Count 
                                    ? dto.ContactEmails[i] 
                                    : null,
                                Phone = dto.ContactPhones != null && i < dto.ContactPhones.Count 
                                    ? dto.ContactPhones[i] 
                                    : null,
                                IsActive = true,
                                IsDeleted = false,
                                DateAdded = DateTime.UtcNow
                            });
                        }
                    }
                }
                
                if (contactPersonsList.Any())
                {
                    _context.ContactPersons.AddRange(contactPersonsList);
                    await _context.SaveChangesAsync();
                }

                return Json(new { success = true, message = "Account updated successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error updating account", error = ex.Message });
            }
        }

        // API: DELETE /Account/Delete/5
        [HttpDelete]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                var account = await _context.Accounts
                    .FirstOrDefaultAsync(a => a.Id == id);
                    
                if (account == null)
                {
                    return NotFound(new { success = false, message = "Account not found" });
                }

                // If this account is linked to a deal, uncheck the deal's ProceedToAccount
                if (account.DealId.HasValue)
                {
                    var deal = await _context.Deals.FirstOrDefaultAsync(d => d.Id == account.DealId.Value);
                    if (deal != null)
                    {
                        deal.ProceedToAccount = false;
                        deal.AccountName = null;
                        deal.DateUpdated = DateTime.UtcNow;
                    }
                }

                await _accountRepository.DeleteAsync(id);

                return Json(new { success = true, message = "Account deleted successfully" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Error deleting account", error = ex.Message });
            }
        }

        // API: POST /Account/BulkDelete
        [HttpPost]
        public async Task<IActionResult> BulkDelete([FromBody] List<Guid> accountIds)
        {
            try
            {
                if (accountIds == null || !accountIds.Any())
                {
                    return BadRequest(new { success = false, message = "No accounts selected for deletion" });
                }

                int deletedCount = 0;
                foreach (var accountId in accountIds)
                {
                    var account = await _context.Accounts
                        .FirstOrDefaultAsync(a => a.Id == accountId);
                        
                    if (account != null)
                    {
                        // If this account is linked to a deal, uncheck the deal's ProceedToAccount
                        if (account.DealId.HasValue)
                        {
                            var deal = await _context.Deals.FirstOrDefaultAsync(d => d.Id == account.DealId.Value);
                            if (deal != null)
                            {
                                deal.ProceedToAccount = false;
                                deal.AccountName = null;
                                deal.DateUpdated = DateTime.UtcNow;
                            }
                        }
                        
                        await _accountRepository.DeleteAsync(accountId);
                        deletedCount++;
                    }
                }

                return Json(new { success = true, message = $"{deletedCount} account(s) deleted successfully" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Error deleting accounts", error = ex.Message });
            }
        }

        // API: POST /Account/Import
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Import()
        {
            var file = Request.Form.Files.FirstOrDefault();
            
            if (file == null || file.Length == 0)
            {
                return BadRequest(new { success = false, message = "No file uploaded. Please select a CSV or Excel file." });
            }

            try
            {
                var company = await _context.Companies.FirstOrDefaultAsync();
                if (company == null)
                {
                    return BadRequest(new { success = false, message = "No company found in the system. Please create a company first." });
                }

                var accounts = new List<AccountImportResult>();
                var extension = Path.GetExtension(file.FileName).ToLower();

                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);
                    stream.Position = 0;

                    if (extension == ".csv")
                    {
                        accounts = ParseCsv(stream, company.Id);
                    }
                    else if (extension == ".xlsx" || extension == ".xls")
                    {
                        accounts = ParseExcel(stream, company.Id);
                    }
                    else
                    {
                        return BadRequest(new { success = false, message = $"Invalid file format '{extension}'. Only CSV (.csv) and Excel (.xlsx, .xls) files are supported." });
                    }
                }

                if (!accounts.Any())
                {
                    return BadRequest(new { success = false, message = "No valid accounts found in the file. Please ensure the file has a header row and at least one data row with a Company name." });
                }

                // Save accounts to database first
                var accountsToAdd = accounts.Select(a => a.Account).ToList();
                await _context.Accounts.AddRangeAsync(accountsToAdd);
                await _context.SaveChangesAsync();

                // Now save contacts with proper EntityType and EntityId
                var contactsToAdd = new List<ContactPerson>();
                for (int i = 0; i < accounts.Count; i++)
                {
                    var accountResult = accounts[i];
                    var account = accountsToAdd[i];
                    
                    foreach (var contact in accountResult.Contacts)
                    {
                        contact.EntityType = CRM.Core.Enums.EntityType.Account;
                        contact.EntityId = account.Id;
                        contactsToAdd.Add(contact);
                    }
                }
                
                if (contactsToAdd.Any())
                {
                    await _context.ContactPersons.AddRangeAsync(contactsToAdd);
                    await _context.SaveChangesAsync();
                }

                return Json(new { success = true, message = $"{accountsToAdd.Count} account(s) imported successfully", count = accountsToAdd.Count });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception importing accounts: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"Inner exception: {ex.InnerException.Message}");
                }
                return StatusCode(500, new { success = false, message = "Error importing accounts", error = ex.Message });
            }
        }

        private class AccountImportResult
        {
            public Account Account { get; set; }
            public List<ContactPerson> Contacts { get; set; } = new List<ContactPerson>();
            public string? ProductName { get; set; }
            public string? ProductCode { get; set; }
        }

        private List<AccountImportResult> ParseCsv(Stream stream, Guid companyId)
        {
            var accounts = new List<AccountImportResult>();
            using (var reader = new StreamReader(stream))
            {
                var headerLine = reader.ReadLine();
                if (string.IsNullOrEmpty(headerLine)) return accounts;

                var headers = ParseCsvLine(headerLine).Select(h => h.Trim().Trim('"').ToLower()).ToArray();

                while (!reader.EndOfStream)
                {
                    var line = reader.ReadLine();
                    if (string.IsNullOrEmpty(line)) continue;

                    var values = ParseCsvLine(line).Select(v => v.Trim().Trim('"')).ToArray();
                    var account = MapAccountFromRow(headers, values, companyId);
                    if (account != null) accounts.Add(account);
                }
            }
            return accounts;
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

        private List<AccountImportResult> ParseExcel(Stream stream, Guid companyId)
        {
            var accounts = new List<AccountImportResult>();
            using (var package = new OfficeOpenXml.ExcelPackage(stream))
            {
                var worksheet = package.Workbook.Worksheets[0];
                var rowCount = worksheet.Dimension?.Rows ?? 0;
                var colCount = worksheet.Dimension?.Columns ?? 0;

                if (rowCount < 2) return accounts;

                var headers = new string[colCount];
                for (int col = 1; col <= colCount; col++)
                {
                    headers[col - 1] = worksheet.Cells[1, col].Value?.ToString()?.Trim().ToLower() ?? "";
                }

                for (int row = 2; row <= rowCount; row++)
                {
                    var values = new string[colCount];
                    for (int col = 1; col <= colCount; col++)
                    {
                        values[col - 1] = worksheet.Cells[row, col].Value?.ToString()?.Trim() ?? "";
                    }

                    var account = MapAccountFromRow(headers, values, companyId);
                    if (account != null) accounts.Add(account);
                }
            }

            return accounts;
        }

        private AccountImportResult? MapAccountFromRow(string[] headers, string[] values, Guid companyId)
        {
            if (values.Length != headers.Length) return null;

            var account = new Account { CompanyId = companyId };
            var contactNames = new List<string>();
            var contactDesignations = new List<string>();
            var contactEmails = new List<string>();
            var contactPhones = new List<string>();
            string? productName = null;
            string? productCode = null;

            for (int i = 0; i < headers.Length; i++)
            {
                var header = headers[i];
                var value = values[i];

                switch (header)
                {
                    case "company":
                    case "companyname":
                    case "company name":
                        account.AccountName = value;
                        break;
                    case "productname":
                    case "product name":
                    case "product":
                        account.ProductName = value;
                        break;
                    case "productcode":
                    case "product code":
                        account.ProductCode = value;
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
                                account.StartDate = parsedDate;
                            }
                            else if (DateTime.TryParse(value, out parsedDate))
                            {
                                account.StartDate = parsedDate;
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
                                account.EndDate = parsedDate;
                            }
                            else if (DateTime.TryParse(value, out parsedDate))
                            {
                                account.EndDate = parsedDate;
                            }
                        }
                        break;
                    case "contactname":
                    case "contact name":
                    case "contactpersonname":
                    case "contact person name":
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
                }
            }

            // Validate required fields
            if (string.IsNullOrEmpty(account.AccountName))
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
            }

            return new AccountImportResult 
            { 
                Account = account, 
                Contacts = contacts,
                ProductName = productName,
                ProductCode = productCode
            };
        }
    }
}
