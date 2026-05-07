using CRM.Application.DTOs;
using CRM.Application.Attributes;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using CRM.DataAccess.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using System.Text;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
    public class ClientCompanyController : Controller
    {
        private readonly IClientCompanyRepository _repository;
        private readonly AppDbContext _context;

        public ClientCompanyController(IClientCompanyRepository repository, AppDbContext context)
        {
            _repository = repository;
            _context = context;
        }

        public IActionResult Index(Guid? companyId)
        {
            ViewBag.CompanyId = companyId;
            return View();
        }

        public async Task<IActionResult> Details(Guid id)
        {
            try
            {
                var company = await _repository.GetByIdAsync(id);
                if (company == null)
                {
                    return NotFound();
                }

                var companyDto = new ClientCompanyDto
                {
                    Id = company.Id,
                    CompanyId = company.CompanyId,
                    CompName = company.CompName,
                    LogoPath = company.LogoPath,
                    OwnerName = company.OwnerName,
                    AccountName = company.AccountName,
                    PhoneNumber = company.PhoneNumber,
                    Email = company.Email,
                    Website = company.Website,
                    Website_Url = company.Website_Url,
                    Http_Status = company.Http_Status,
                    Url_Selection_Reason = company.Url_Selection_Reason,
                    FoundedYear = company.FoundedYear,
                    OrganizationSize = company.OrganizationSize,
                    Location = company.Location,
                    HowCompWorks = company.HowCompWorks,
                    MissionVision = company.MissionVision,
                    CoreValues = company.CoreValues,
                    SocialLinks = company.SocialLinks,
                    CompType = company.CompType,
                    DateAdded = company.DateAdded,
                    DateUpdated = company.DateUpdated,
                    IsActive = company.IsActive
                };

                // Load products with their lead status if CompanyId exists
                if (company.CompanyId != Guid.Empty)
                {
                    // Get all products for this company
                    var products = await _context.Products
                        .Where(p => p.CompanyId == company.CompanyId && !p.IsDeleted && p.IsActive)
                        .ToListAsync();

                    // Get all leads for this client company
                    var leads = await _context.Leads
                        .Include(l => l.LeadProducts)
                        .Where(l => l.CompanyName == company.CompName && !l.IsDeleted)
                        .ToListAsync();

                    // Create a dictionary to track product status
                    var productStatusMap = new Dictionary<Guid, string>();
                    
                    foreach (var lead in leads)
                    {
                        if (lead.LeadProducts != null)
                        {
                            foreach (var leadProduct in lead.LeadProducts)
                            {
                                // If product is already marked as sold, keep it as sold
                                if (productStatusMap.ContainsKey(leadProduct.ProductId) && 
                                    productStatusMap[leadProduct.ProductId] == "Sold")
                                {
                                    continue;
                                }
                                
                                // Check if this lead has ClosedWon status
                                if (lead.LeadStatus == CRM.Core.Enums.LeadStatus.ClosedWon)
                                {
                                    productStatusMap[leadProduct.ProductId] = "Sold";
                                }
                                else if (!productStatusMap.ContainsKey(leadProduct.ProductId))
                                {
                                    productStatusMap[leadProduct.ProductId] = "In Progress";
                                }
                            }
                        }
                    }

                    // Create product list with status
                    var productList = products.Select(p => new ProductStatusDto
                    {
                        Name = p.ProductName,
                        Status = productStatusMap.ContainsKey(p.Id) ? productStatusMap[p.Id] : "Available",
                        Category = p.Category.ToString()
                    }).ToList();

                    ViewBag.ProductsWithStatus = productList;
                }
                else
                {
                    ViewBag.ProductsWithStatus = new List<object>();
                }

                return View(companyDto);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading company details: {ex.Message}");
                return NotFound();
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(Guid? companyId)
        {
            try
            {
                var query = _context.ClientCompanies
                    .AsNoTracking() // Disable change tracking for read-only operation
                    .Where(c => !c.IsDeleted);

                // Filter by companyId if provided
                if (companyId.HasValue && companyId.Value != Guid.Empty)
                {
                    query = query.Where(c => c.CompanyId == companyId.Value);
                }

                // Project directly to DTO in the database query (LINQ-to-SQL)
                var companyDtos = await query
                    .OrderByDescending(c => c.DateAdded)
                    .Select(c => new ClientCompanyDto
                    {
                        Id = c.Id,
                        CompanyId = c.CompanyId,
                        CompName = c.CompName,
                        LogoPath = c.LogoPath,
                        OwnerName = c.OwnerName,
                        AccountName = c.AccountName,
                        PhoneNumber = c.PhoneNumber,
                        Email = c.Email,
                        Website = c.Website,
                        Website_Url = c.Website_Url,
                        Http_Status = c.Http_Status,
                        Url_Selection_Reason = c.Url_Selection_Reason,
                        FoundedYear = c.FoundedYear,
                        OrganizationSize = c.OrganizationSize,
                        Location = c.Location,
                        Zone = c.Zone,
                        Area = c.Area,
                        HowCompWorks = c.HowCompWorks,
                        MissionVision = c.MissionVision,
                        CoreValues = c.CoreValues,
                        SocialLinks = c.SocialLinks,
                        CompType = c.CompType,
                        DateAdded = c.DateAdded,
                        DateUpdated = c.DateUpdated,
                        IsActive = c.IsActive,
                        CreatedByUserId = c.CreatedByUserId
                    })
                    .ToListAsync();

                return Json(new { success = true, data = companyDtos });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
        [HttpGet]
        public async Task<IActionResult> SearchCompanyNames(string query)
        {
            try
            {
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                {
                    return Json(new { success = true, data = new List<object>() });
                }

                var dbQuery = _context.ClientCompanies
                    .AsNoTracking()
                    .Where(c => !c.IsDeleted && c.CompanyId == companyId);

                if (!string.IsNullOrWhiteSpace(query))
                    dbQuery = dbQuery.Where(c => c.CompName.Contains(query));

                var companies = await dbQuery
                    .OrderBy(c => c.CompName)
                    .Select(c => new {
                        id = c.Id,
                        name = c.CompName,
                        ownerName = c.OwnerName,
                        email = c.Email,
                        phoneNumber = c.PhoneNumber,
                        location = c.Location,
                        organizationSize = c.OrganizationSize
                    })
                    .Take(50)
                    .ToListAsync();

                return Json(new { success = true, data = companies });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetById(Guid id)
        {
            try
            {
                var company = await _repository.GetByIdAsync(id);
                if (company == null)
                {
                    return Json(new { success = false, message = "Company not found" });
                }

                var companyDto = new ClientCompanyDto
                {
                    Id = company.Id,
                    CompanyId = company.CompanyId,
                    CompName = company.CompName,
                    LogoPath = company.LogoPath,
                    OwnerName = company.OwnerName,
                    AccountName = company.AccountName,
                    PhoneNumber = company.PhoneNumber,
                    Email = company.Email,
                    Website = company.Website,
                    Website_Url = company.Website_Url,
                    Http_Status = company.Http_Status,
                    Url_Selection_Reason = company.Url_Selection_Reason,
                    FoundedYear = company.FoundedYear,
                    OrganizationSize = company.OrganizationSize,
                    Location = company.Location,
                    Zone = company.Zone,
                    Area = company.Area,
                    HowCompWorks = company.HowCompWorks,
                    MissionVision = company.MissionVision,
                    CoreValues = company.CoreValues,
                    SocialLinks = company.SocialLinks,
                    CompType = company.CompType,
                    DateAdded = company.DateAdded,
                    DateUpdated = company.DateUpdated,
                    IsActive = company.IsActive
                };

                return Json(new { success = true, data = companyDto });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> Create([FromBody] CreateClientCompanyDto dto)
        {
            try
            {
                // Log received data for debugging
                Console.WriteLine($"Received CompType: {dto.CompType}");
                Console.WriteLine($"Received CoreValues: {dto.CoreValues}");
                Console.WriteLine($"Received SocialLinks: {dto.SocialLinks}");

                if (!ModelState.IsValid)
                {
                    return Json(new { success = false, message = "Invalid data", errors = ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage)) });
                }

                // Validate JSON fields
                if (!string.IsNullOrEmpty(dto.CompType) && !IsValidJson(dto.CompType))
                {
                    Console.WriteLine($"Invalid CompType JSON: {dto.CompType}");
                    return Json(new { success = false, message = "Invalid CompType JSON format" });
                }
                if (!string.IsNullOrEmpty(dto.CoreValues) && !IsValidJson(dto.CoreValues))
                {
                    Console.WriteLine($"Invalid CoreValues JSON: {dto.CoreValues}");
                    return Json(new { success = false, message = "Invalid CoreValues JSON format" });
                }
                if (!string.IsNullOrEmpty(dto.SocialLinks) && !IsValidJson(dto.SocialLinks))
                {
                    Console.WriteLine($"Invalid SocialLinks JSON: {dto.SocialLinks}");
                    return Json(new { success = false, message = "Invalid SocialLinks JSON format" });
                }

                var company = new ClientCompany
                {
                    CompanyId = dto.CompanyId ?? Guid.Empty,
                    CompName = dto.CompName,
                    LogoPath = dto.LogoPath,
                    OwnerName = dto.OwnerName,
                    AccountName = dto.AccountName,
                    PhoneNumber = dto.PhoneNumber,
                    Email = dto.Email,
                    Website = dto.Website,
                    Website_Url = dto.Website_Url,
                    Http_Status = dto.Http_Status,
                    Url_Selection_Reason = dto.Url_Selection_Reason,
                    FoundedYear = dto.FoundedYear,
                    OrganizationSize = dto.OrganizationSize,
                    Location = dto.Location,
                    Zone = dto.Zone,
                    Area = dto.Area,
                    HowCompWorks = dto.HowCompWorks,
                    MissionVision = dto.MissionVision,
                    CoreValues = dto.CoreValues,
                    SocialLinks = dto.SocialLinks,
                    CompType = dto.CompType,
                    CreatedByUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                };

                Console.WriteLine($"About to save - CompType: {company.CompType}");
                var createdCompany = await _repository.CreateAsync(company);
                return Json(new { success = true, message = "Company created successfully", data = createdCompany });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error creating company: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPut]
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> Update([FromBody] UpdateClientCompanyDto dto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return Json(new { success = false, message = "Invalid data", errors = ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage)) });
                }

                // Validate JSON fields
                if (!string.IsNullOrEmpty(dto.CompType) && !IsValidJson(dto.CompType))
                {
                    return Json(new { success = false, message = "Invalid CompType JSON format" });
                }
                if (!string.IsNullOrEmpty(dto.CoreValues) && !IsValidJson(dto.CoreValues))
                {
                    return Json(new { success = false, message = "Invalid CoreValues JSON format" });
                }
                if (!string.IsNullOrEmpty(dto.SocialLinks) && !IsValidJson(dto.SocialLinks))
                {
                    return Json(new { success = false, message = "Invalid SocialLinks JSON format" });
                }

                var existingCompany = await _repository.GetByIdAsync(dto.Id);
                if (existingCompany == null)
                {
                    return Json(new { success = false, message = "Company not found" });
                }

                // SDR can only update companies they created
                if (User.IsInRole("SDR"))
                {
                    var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                    if (existingCompany.CreatedByUserId != currentUserId)
                    {
                        return Json(new { success = false, message = "You can only edit companies you created." });
                    }
                }

                existingCompany.CompanyId = dto.CompanyId ?? existingCompany.CompanyId;
                existingCompany.CompName = dto.CompName;
                existingCompany.LogoPath = dto.LogoPath;
                existingCompany.OwnerName = dto.OwnerName;
                existingCompany.AccountName = dto.AccountName;
                existingCompany.PhoneNumber = dto.PhoneNumber;
                existingCompany.Email = dto.Email;
                existingCompany.Website = dto.Website;
                existingCompany.Website_Url = dto.Website_Url;
                existingCompany.Http_Status = dto.Http_Status;
                existingCompany.Url_Selection_Reason = dto.Url_Selection_Reason;
                existingCompany.FoundedYear = dto.FoundedYear;
                existingCompany.OrganizationSize = dto.OrganizationSize;
                existingCompany.Location = dto.Location;
                existingCompany.Zone = dto.Zone;
                existingCompany.Area = dto.Area;
                existingCompany.HowCompWorks = dto.HowCompWorks;
                existingCompany.MissionVision = dto.MissionVision;
                existingCompany.CoreValues = dto.CoreValues;
                existingCompany.SocialLinks = dto.SocialLinks;
                existingCompany.CompType = dto.CompType;

                var updatedCompany = await _repository.UpdateAsync(existingCompany);
                return Json(new { success = true, message = "Company updated successfully", data = updatedCompany });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        private bool IsValidJson(string jsonString)
        {
            if (string.IsNullOrWhiteSpace(jsonString))
                return false;

            try
            {
                System.Text.Json.JsonDocument.Parse(jsonString);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private async Task CalculatePersonaScore(Persona persona)
        {
            // Calculate Firmographic Score (X-axis) - Max: 50
            int firmographicScore = 0;

            // R - Role / Decision Power (max 20)
            if (persona.HasDecisionMakerRole)
                firmographicScore += 20;
            else if (persona.HasExecutiveRole)
                firmographicScore += 15;
            else if (persona.HasManagerRole)
                firmographicScore += 5;

            // C - Company Size (max 15)
            if (persona.IsLargeCompany)
                firmographicScore += 15;
            else if (persona.IsMediumCompany)
                firmographicScore += 13;
            else if (persona.IsSmallCompany)
                firmographicScore += 10;

            // I - Industry Fit Score (0-5)
            firmographicScore += Math.Min(Math.Max(persona.IndustryFitScore, 0), 5);

            // G - Geography Score (0-5)
            firmographicScore += Math.Min(Math.Max(persona.GeographyScore, 0), 5);

            // B - Budget Signal (0 or 5)
            if (persona.HasBudgetConfirmed)
                firmographicScore += 5;

            // Calculate Behavioral Score (Y-axis) - Max: 37
            int behavioralScore = 0;

            if (persona.HasProductPageVisit)
                behavioralScore += 10;

            if (persona.HasPricingPageVisit)
                behavioralScore += 5;

            if (persona.HasEmailReply)
                behavioralScore += 7;

            if (persona.HasEmailEngagement)
                behavioralScore += 5;

            if (persona.HasDemoAttended)
                behavioralScore += 5;

            if (persona.HasIntentSignal)
                behavioralScore += 5;

            // Calculate Total Score
            int totalScore = firmographicScore + behavioralScore;

            // Determine Band
            string band = "COLD";
            if (totalScore >= 60)
                band = "HOT";
            else if (totalScore >= 40)
                band = "WARM";

            // Update persona
            persona.FirmographicScore = firmographicScore;
            persona.BehavioralScore = behavioralScore;
            persona.TotalScore = totalScore;
            persona.Band = band;
            persona.LastScoreCalculatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
        }

        [HttpDelete]
        [RoleAuthorize("Admin", "CMO", "CSO")]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                var result = await _repository.DeleteAsync(id);
                if (!result)
                {
                    return Json(new { success = false, message = "Company not found" });
                }

                return Json(new { success = true, message = "Company deleted successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetCompanies()
        {
            try
            {
                var companies = await _context.Companies
                    .Where(c => !c.IsDeleted && c.IsActive)
                    .Select(c => new { id = c.Id, name = c.CompanyName })
                    .ToListAsync();

                return Json(new { success = true, data = companies });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetProductsByCompany(Guid companyId)
        {
            try
            {
                var products = await _context.Products
                    .Where(p => p.CompanyId == companyId && !p.IsDeleted && p.IsActive)
                    .Select(p => new { id = p.Id, name = p.ProductName })
                    .ToListAsync();

                return Json(new { success = true, data = products });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // Persona Management Endpoints
        [HttpGet]
        public async Task<IActionResult> GetPersonas(Guid clientCompanyId)
        {
            try
            {
                var personas = await _context.Personas
                    .Where(p => p.ClientCompanyId == clientCompanyId && !p.IsDeleted)
                    .OrderByDescending(p => p.DateAdded)
                    .ToListAsync();

                var personaDtos = personas.Select(p => new PersonaDto
                {
                    Id = p.Id,
                    ClientCompanyId = p.ClientCompanyId,
                    Name = p.Name,
                    Designation = p.Designation,
                    Age = p.Age,
                    Location = p.Location,
                    FamilyStatus = p.FamilyStatus,
                    Education = p.Education,
                    About = p.About,
                    FacebookLink = p.FacebookLink,
                    TwitterLink = p.TwitterLink,
                    InstagramLink = p.InstagramLink,
                    LinkedinLink = p.LinkedinLink,
                    RatingPayment = p.RatingPayment,
                    RatingBehaviour = p.RatingBehaviour,
                    RatingBuyingCapacity = p.RatingBuyingCapacity,
                    RatingOpenToIdea = p.RatingOpenToIdea,
                    Goals = p.Goals,
                    ToolsUses = p.ToolsUses,
                    // Lead Scoring Fields
                    HasDecisionMakerRole = p.HasDecisionMakerRole,
                    HasExecutiveRole = p.HasExecutiveRole,
                    HasManagerRole = p.HasManagerRole,
                    IsLargeCompany = p.IsLargeCompany,
                    IsMediumCompany = p.IsMediumCompany,
                    IsSmallCompany = p.IsSmallCompany,
                    IndustryFitScore = p.IndustryFitScore,
                    GeographyScore = p.GeographyScore,
                    HasBudgetConfirmed = p.HasBudgetConfirmed,
                    HasProductPageVisit = p.HasProductPageVisit,
                    HasPricingPageVisit = p.HasPricingPageVisit,
                    HasEmailReply = p.HasEmailReply,
                    HasEmailEngagement = p.HasEmailEngagement,
                    HasDemoAttended = p.HasDemoAttended,
                    HasIntentSignal = p.HasIntentSignal,
                    FirmographicScore = p.FirmographicScore,
                    BehavioralScore = p.BehavioralScore,
                    TotalScore = p.TotalScore,
                    Band = p.Band,
                    LastScoreCalculatedAt = p.LastScoreCalculatedAt,
                    // Contact info for lead forms
                    Email = p.Email,
                    Phone = p.Phone
                });

                return Json(new { success = true, data = personaDtos });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // New endpoint to get personas by company name (for lead forms)
        [HttpGet]
        public async Task<IActionResult> GetPersonasByCompanyName(string companyName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(companyName))
                {
                    return Json(new { success = false, message = "Company name is required" });
                }

                // Get the current user's CompanyId from claims (tenant scoping)
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                Guid.TryParse(companyIdClaim, out Guid companyId);

                // Find the client company by name scoped to the current tenant
                ClientCompany? clientCompany = null;
                if (companyId != Guid.Empty)
                {
                    clientCompany = await _context.ClientCompanies
                        .FirstOrDefaultAsync(c => c.CompName == companyName && !c.IsDeleted && c.CompanyId == companyId);
                }

                // Fallback: if no tenant match, try without tenant filter (e.g. admin)
                if (clientCompany == null)
                {
                    clientCompany = await _context.ClientCompanies
                        .FirstOrDefaultAsync(c => c.CompName == companyName && !c.IsDeleted);
                }

                if (clientCompany == null)
                {
                    return Json(new { success = true, data = new List<object>() });
                }

                // Get all personas for this company
                var personas = await _context.Personas
                    .Where(p => p.ClientCompanyId == clientCompany.Id && !p.IsDeleted)
                    .OrderByDescending(p => p.DateAdded)
                    .Select(p => new
                    {
                        id = p.Id,
                        name = p.Name,
                        designation = p.Designation,
                        email = p.Email,
                        phone = p.Phone,
                        location = p.Location
                    })
                    .ToListAsync();

                return Json(new { success = true, data = personas });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetPersona(Guid id)
        {
            try
            {
                var persona = await _context.Personas
                    .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);

                if (persona == null)
                {
                    return Json(new { success = false, message = "Persona not found" });
                }

                var personaDto = new PersonaDto
                {
                    Id = persona.Id,
                    ClientCompanyId = persona.ClientCompanyId,
                    Name = persona.Name,
                    Designation = persona.Designation,
                    Email = persona.Email,
                    Phone = persona.Phone,
                    Age = persona.Age,
                    Location = persona.Location,
                    FamilyStatus = persona.FamilyStatus,
                    Education = persona.Education,
                    About = persona.About,
                    FacebookLink = persona.FacebookLink,
                    TwitterLink = persona.TwitterLink,
                    InstagramLink = persona.InstagramLink,
                    LinkedinLink = persona.LinkedinLink,
                    RatingPayment = persona.RatingPayment,
                    RatingBehaviour = persona.RatingBehaviour,
                    RatingBuyingCapacity = persona.RatingBuyingCapacity,
                    RatingOpenToIdea = persona.RatingOpenToIdea,
                    Goals = persona.Goals,
                    ToolsUses = persona.ToolsUses,
                    Frustrations = persona.Frustrations,
                    Industry = persona.Industry
                };

                return Json(new { success = true, data = personaDto });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> CreatePersona([FromBody] CreatePersonaDto dto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return Json(new { success = false, message = "Invalid data" });
                }

                // Validate and sanitize JSON fields
                if (!string.IsNullOrEmpty(dto.Goals) && !IsValidJson(dto.Goals))
                {
                    return Json(new { success = false, message = "Invalid Goals JSON format" });
                }
                if (!string.IsNullOrEmpty(dto.ToolsUses) && !IsValidJson(dto.ToolsUses))
                {
                    return Json(new { success = false, message = "Invalid ToolsUses JSON format" });
                }
                if (!string.IsNullOrEmpty(dto.Frustrations) && !IsValidJson(dto.Frustrations))
                {
                    return Json(new { success = false, message = "Invalid Frustrations JSON format" });
                }

                // Get the ClientCompany to retrieve its CompanyId
                Guid companyId = Guid.Empty;
                if (dto.ClientCompanyId.HasValue)
                {
                    var clientCompany = await _context.ClientCompanies
                        .FirstOrDefaultAsync(cc => cc.Id == dto.ClientCompanyId.Value);
                    
                    if (clientCompany != null && clientCompany.CompanyId != Guid.Empty)
                    {
                        companyId = clientCompany.CompanyId;
                    }
                }

                var persona = new Persona
                {
                    CompanyId = companyId,
                    ClientCompanyId = dto.ClientCompanyId,
                    Name = dto.Name,
                    Designation = dto.Designation,
                    Email = dto.Email,
                    Phone = dto.Phone,
                    Age = dto.Age,
                    Location = dto.Location,
                    FamilyStatus = dto.FamilyStatus,
                    Education = dto.Education,
                    About = dto.About,
                    FacebookLink = dto.FacebookLink,
                    TwitterLink = dto.TwitterLink,
                    InstagramLink = dto.InstagramLink,
                    LinkedinLink = dto.LinkedinLink,
                    RatingPayment = dto.RatingPayment,
                    RatingBehaviour = dto.RatingBehaviour,
                    RatingBuyingCapacity = dto.RatingBuyingCapacity,
                    RatingOpenToIdea = dto.RatingOpenToIdea,
                    Goals = dto.Goals,
                    ToolsUses = dto.ToolsUses,
                    Frustrations = dto.Frustrations,
                    Industry = dto.Industry,
                    // Lead Scoring Fields
                    HasDecisionMakerRole = dto.HasDecisionMakerRole,
                    HasExecutiveRole = dto.HasExecutiveRole,
                    HasManagerRole = dto.HasManagerRole,
                    IsLargeCompany = dto.IsLargeCompany,
                    IsMediumCompany = dto.IsMediumCompany,
                    IsSmallCompany = dto.IsSmallCompany,
                    IndustryFitScore = dto.IndustryFitScore,
                    GeographyScore = dto.GeographyScore,
                    HasBudgetConfirmed = dto.HasBudgetConfirmed,
                    HasProductPageVisit = dto.HasProductPageVisit,
                    HasPricingPageVisit = dto.HasPricingPageVisit,
                    HasEmailReply = dto.HasEmailReply,
                    HasEmailEngagement = dto.HasEmailEngagement,
                    HasDemoAttended = dto.HasDemoAttended,
                    HasIntentSignal = dto.HasIntentSignal
                };

                _context.Personas.Add(persona);
                await _context.SaveChangesAsync();

                // Calculate initial score
                await CalculatePersonaScore(persona);

                return Json(new { success = true, message = "Persona created successfully", data = persona.Id });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error creating persona: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPut]
        [RoleAuthorize("Admin", "CMO", "CSO", "SDR")]
        public async Task<IActionResult> UpdatePersona([FromBody] UpdatePersonaDto dto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return Json(new { success = false, message = "Invalid data" });
                }

                // Validate and sanitize JSON fields
                if (!string.IsNullOrEmpty(dto.Goals) && !IsValidJson(dto.Goals))
                {
                    return Json(new { success = false, message = "Invalid Goals JSON format" });
                }
                if (!string.IsNullOrEmpty(dto.ToolsUses) && !IsValidJson(dto.ToolsUses))
                {
                    return Json(new { success = false, message = "Invalid ToolsUses JSON format" });
                }
                if (!string.IsNullOrEmpty(dto.Frustrations) && !IsValidJson(dto.Frustrations))
                {
                    return Json(new { success = false, message = "Invalid Frustrations JSON format" });
                }

                var persona = await _context.Personas
                    .FirstOrDefaultAsync(p => p.Id == dto.Id && !p.IsDeleted);

                if (persona == null)
                {
                    return Json(new { success = false, message = "Persona not found" });
                }

                // Update CompanyId if ClientCompanyId changed
                if (dto.ClientCompanyId.HasValue && dto.ClientCompanyId != persona.ClientCompanyId)
                {
                    var clientCompany = await _context.ClientCompanies
                        .FirstOrDefaultAsync(cc => cc.Id == dto.ClientCompanyId.Value);
                    
                    if (clientCompany != null && clientCompany.CompanyId != Guid.Empty)
                    {
                        persona.CompanyId = clientCompany.CompanyId;
                    }
                }

                persona.ClientCompanyId = dto.ClientCompanyId ?? persona.ClientCompanyId;
                persona.Name = dto.Name;
                persona.Designation = dto.Designation;
                persona.Email = dto.Email;
                persona.Phone = dto.Phone;
                persona.Age = dto.Age;
                persona.Location = dto.Location;
                persona.FamilyStatus = dto.FamilyStatus;
                persona.Education = dto.Education;
                persona.About = dto.About;
                persona.FacebookLink = dto.FacebookLink;
                persona.TwitterLink = dto.TwitterLink;
                persona.InstagramLink = dto.InstagramLink;
                persona.LinkedinLink = dto.LinkedinLink;
                persona.RatingPayment = dto.RatingPayment;
                persona.RatingBehaviour = dto.RatingBehaviour;
                persona.RatingBuyingCapacity = dto.RatingBuyingCapacity;
                persona.RatingOpenToIdea = dto.RatingOpenToIdea;
                persona.Goals = dto.Goals;
                persona.ToolsUses = dto.ToolsUses;
                persona.Frustrations = dto.Frustrations;
                persona.Industry = dto.Industry;
                // Lead Scoring Fields
                persona.HasDecisionMakerRole = dto.HasDecisionMakerRole;
                persona.HasExecutiveRole = dto.HasExecutiveRole;
                persona.HasManagerRole = dto.HasManagerRole;
                persona.IsLargeCompany = dto.IsLargeCompany;
                persona.IsMediumCompany = dto.IsMediumCompany;
                persona.IsSmallCompany = dto.IsSmallCompany;
                persona.IndustryFitScore = dto.IndustryFitScore;
                persona.GeographyScore = dto.GeographyScore;
                persona.HasBudgetConfirmed = dto.HasBudgetConfirmed;
                persona.HasProductPageVisit = dto.HasProductPageVisit;
                persona.HasPricingPageVisit = dto.HasPricingPageVisit;
                persona.HasEmailReply = dto.HasEmailReply;
                persona.HasEmailEngagement = dto.HasEmailEngagement;
                persona.HasDemoAttended = dto.HasDemoAttended;
                persona.HasIntentSignal = dto.HasIntentSignal;
                persona.DateUpdated = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                // Recalculate score
                await CalculatePersonaScore(persona);

                return Json(new { success = true, message = "Persona updated successfully" });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating persona: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpDelete]
        [RoleAuthorize("Admin", "CMO", "CSO")]
        public async Task<IActionResult> DeletePersona(Guid id)
        {
            try
            {
                var persona = await _context.Personas
                    .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);

                if (persona == null)
                {
                    return Json(new { success = false, message = "Persona not found" });
                }

                persona.IsDeleted = true;
                persona.DateUpdated = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Persona deleted successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [RoleAuthorize("Admin", "CMO", "CSO")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Import()
        {
            var file = Request.Form.Files.FirstOrDefault();
            var companyIdStr = Request.Form["companyId"].FirstOrDefault();

            if (file == null || file.Length == 0)
            {
                return BadRequest(new { success = false, message = "No file uploaded. Please select a CSV or Excel file." });
            }

            Guid? companyId = null;
            if (!string.IsNullOrEmpty(companyIdStr) && Guid.TryParse(companyIdStr, out Guid parsedCompanyId))
            {
                companyId = parsedCompanyId;
            }

            try
            {
                var companies = new List<ClientCompany>();
                var extension = Path.GetExtension(file.FileName).ToLower();

                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);
                    stream.Position = 0;

                    if (extension == ".csv")
                    {
                        companies = ParseCsv(stream, companyId);
                    }
                    else if (extension == ".xlsx" || extension == ".xls")
                    {
                        companies = ParseExcel(stream, companyId);
                    }
                    else
                    {
                        return BadRequest(new { success = false, message = $"Invalid file format '{extension}'. Only CSV (.csv) and Excel (.xlsx, .xls) files are supported." });
                    }
                }

                if (!companies.Any())
                {
                    return BadRequest(new { success = false, message = "No valid companies found in the file. Please ensure the file has a header row and at least one data row with Company Name." });
                }

                // Validate email uniqueness
                var emails = companies.Where(c => !string.IsNullOrEmpty(c.Email)).Select(c => c.Email).ToList();
                if (emails.Any())
                {
                    var existingEmails = await _context.ClientCompanies
                        .Where(c => !c.IsDeleted && emails.Contains(c.Email))
                        .Select(c => c.Email)
                        .ToListAsync();

                    if (existingEmails.Any())
                    {
                        return BadRequest(new { success = false, message = $"The following emails already exist: {string.Join(", ", existingEmails)}" });
                    }
                }

                // Save companies to database
                foreach (var company in companies)
                {
                    company.Id = Guid.NewGuid();
                    company.DateAdded = DateTime.UtcNow;
                    company.DateUpdated = DateTime.UtcNow;
                    company.IsActive = true;
                    company.IsDeleted = false;
                }

                await _context.ClientCompanies.AddRangeAsync(companies);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = $"{companies.Count} company(ies) imported successfully", count = companies.Count });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Error importing companies", error = ex.Message });
            }
        }

        private List<ClientCompany> ParseCsv(Stream stream, Guid? companyId)
        {
            var companies = new List<ClientCompany>();

            stream.Position = 0;
            var bom = new byte[2];
            stream.Read(bom, 0, 2);
            stream.Position = 0;

            var encoding = Encoding.UTF8;
            if (bom[0] == 0xFF && bom[1] == 0xFE)
            {
                encoding = Encoding.Unicode;
            }
            else if (bom[0] == 0xFE && bom[1] == 0xFF)
            {
                encoding = Encoding.BigEndianUnicode;
            }

            using (var reader = new StreamReader(stream, encoding))
            {
                var headerLine = reader.ReadLine();

                if (string.IsNullOrEmpty(headerLine))
                {
                    return companies;
                }

                var headers = ParseCsvLine(headerLine).Select(h => h.Trim().Trim('"').ToLower()).ToArray();

                while (!reader.EndOfStream)
                {
                    var line = reader.ReadLine();

                    if (string.IsNullOrEmpty(line))
                    {
                        continue;
                    }

                    var values = ParseCsvLine(line).Select(v => v.Trim().Trim('"')).ToArray();

                    var company = MapCompanyFromRow(headers, values, companyId);
                    if (company != null)
                    {
                        companies.Add(company);
                    }
                }
            }
            return companies;
        }

        private string[] ParseCsvLine(string line)
        {
            int tabCount = line.Count(c => c == '\t');
            int commaCount = line.Count(c => c == ',');

            if (tabCount > 0 && tabCount > commaCount)
            {
                return line.Split('\t')
                    .Select(v => v.Trim().Trim('"'))
                    .ToArray();
            }

            var values = new List<string>();
            var currentValue = new StringBuilder();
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

        private List<ClientCompany> ParseExcel(Stream stream, Guid? companyId)
        {
            var companies = new List<ClientCompany>();
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            using (var package = new ExcelPackage(stream))
            {
                var worksheet = package.Workbook.Worksheets[0];
                var rowCount = worksheet.Dimension?.Rows ?? 0;
                var colCount = worksheet.Dimension?.Columns ?? 0;

                if (rowCount < 2) return companies;

                var headers = new string[colCount];
                for (int col = 1; col <= colCount; col++)
                {
                    headers[col - 1] = worksheet.Cells[1, col].Text.Trim().ToLower();
                }

                for (int row = 2; row <= rowCount; row++)
                {
                    var values = new string[colCount];
                    for (int col = 1; col <= colCount; col++)
                    {
                        values[col - 1] = worksheet.Cells[row, col].Text.Trim();
                    }

                    var company = MapCompanyFromRow(headers, values, companyId);
                    if (company != null)
                    {
                        companies.Add(company);
                    }
                }
            }

            return companies;
        }

        private ClientCompany? MapCompanyFromRow(string[] headers, string[] values, Guid? companyId)
        {
            var companyName = GetValue(headers, values, "company name", "compname");

            if (string.IsNullOrWhiteSpace(companyName))
            {
                return null;
            }

            var company = new ClientCompany
            {
                CompanyId = companyId ?? Guid.Empty,
                CompName = companyName,
                OwnerName = GetValue(headers, values, "owner name", "ownername"),
                PhoneNumber = GetValue(headers, values, "phone number", "phonenumber", "phone"),
                Email = GetValue(headers, values, "email"),
                Website = GetValue(headers, values, "website"),
                Website_Url = GetValue(headers, values, "website url", "website_url", "websiteurl"),
                OrganizationSize = GetValue(headers, values, "organization size", "organizationsize", "org size", "orgsize"),
                Location = GetValue(headers, values, "location"),
                Zone = GetValue(headers, values, "zone"),
                Area = GetValue(headers, values, "area"),
                MissionVision = GetValue(headers, values, "mission/vision", "mission", "vision", "missionvision"),
                IsActive = true,
                IsDeleted = false
            };

            // Parse Founded Year
            var foundedStr = GetValue(headers, values, "founded year", "foundedyear", "founded");
            if (!string.IsNullOrWhiteSpace(foundedStr) && short.TryParse(foundedStr, out short foundedYear))
            {
                company.FoundedYear = foundedYear;
            }

            // Parse Company Type (1=B2C, 2=B2B, 3=SAAS)
            var compTypeStr = GetValue(headers, values, "company type", "companytype", "type");
            if (!string.IsNullOrWhiteSpace(compTypeStr))
            {
                var types = compTypeStr.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => t.Trim())
                    .Where(t => !string.IsNullOrEmpty(t))
                    .ToList();

                if (types.Any())
                {
                    company.CompType = System.Text.Json.JsonSerializer.Serialize(types);
                }
            }

            return company;
        }

        private string GetValue(string[] headers, string[] values, params string[] possibleNames)
        {
            foreach (var name in possibleNames)
            {
                var index = Array.FindIndex(headers, h => h == name.ToLower());
                if (index >= 0 && index < values.Length)
                {
                    return values[index];
                }
            }
            return string.Empty;
        }

        // Load Company Data from External API
        [HttpPost]
        [RoleAuthorize("Admin", "CMO", "CSO")]
        public async Task<IActionResult> StartLoadCompanyData([FromBody] LoadCompanyDataRequest request)
        {
            try
            {
                Console.WriteLine($"=== StartLoadCompanyData called with company name: {request.CompanyName} ===");
                
                if (string.IsNullOrWhiteSpace(request.CompanyName))
                {
                    return Json(new { success = false, message = "Company name is required" });
                }

                // Generate a unique job ID
                var jobId = Guid.NewGuid().ToString();
                Console.WriteLine($"Generated Job ID: {jobId}");

                // Store job status in a static dictionary (in production, use Redis or database)
                CompanyDataLoadJobs[jobId] = new CompanyDataLoadJob
                {
                    JobId = jobId,
                    Status = "processing",
                    CompanyName = request.CompanyName,
                    StartTime = DateTime.UtcNow
                };

                Console.WriteLine($"Job stored in dictionary. Total jobs: {CompanyDataLoadJobs.Count}");

                // Start background task
                Console.WriteLine("Starting background task...");
                _ = Task.Run(async () => await LoadCompanyDataBackground(jobId, request.CompanyName));

                Console.WriteLine($"Background task started. Returning jobId: {jobId}");
                return Json(new { success = true, jobId = jobId });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in StartLoadCompanyData: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public IActionResult CheckLoadDataStatus(string jobId)
        {
            try
            {
                if (CompanyDataLoadJobs.TryGetValue(jobId, out var job))
                {
                    return Json(new
                    {
                        status = job.Status,
                        data = job.Data,
                        message = job.ErrorMessage
                    });
                }

                return Json(new { status = "not_found", message = "Job not found" });
            }
            catch (Exception ex)
            {
                return Json(new { status = "error", message = ex.Message });
            }
        }

        private async Task LoadCompanyDataBackground(string jobId, string companyName)
        {
            Console.WriteLine($"=== LoadCompanyDataBackground started for jobId: {jobId}, company: {companyName} ===");
            
            try
            {
                using var httpClient = new HttpClient();
                httpClient.Timeout = TimeSpan.FromMinutes(5);

                // The correct endpoint is POST to /extract-company with query parameter
                // Based on Swagger docs: https://c294793ab98d31.lhr.life/docs
                var correctApiUrl = $"https://c294793ab98d31.lhr.life/extract-company?company_name={Uri.EscapeDataString(companyName)}";
                
                Console.WriteLine($"Calling API: {correctApiUrl}");

                HttpResponseMessage? successResponse = null;
                string? successContent = null;

                // Try POST request (the API uses POST method according to Swagger docs)
                try
                {
                    var response = await httpClient.PostAsync(correctApiUrl, null);
                    var content = await response.Content.ReadAsStringAsync();
                    
                    Console.WriteLine($"Response Status: {response.StatusCode}");
                    Console.WriteLine($"Response Content Preview: {content.Substring(0, Math.Min(500, content.Length))}");
                    
                    if (response.IsSuccessStatusCode && (content.TrimStart().StartsWith("{") || content.TrimStart().StartsWith("[")))
                    {
                        successResponse = response;
                        successContent = content;
                    }
                    else
                    {
                        Console.WriteLine($"API call failed with status: {response.StatusCode}");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error calling API: {ex.Message}");
                }
                
                if (successResponse != null && successContent != null)
                {
                    Console.WriteLine($"API call successful!");
                    
                    // Check if response is JSON
                    if (successContent.TrimStart().StartsWith("{") || successContent.TrimStart().StartsWith("["))
                    {
                        try
                        {
                            var companyData = System.Text.Json.JsonSerializer.Deserialize<CompanyDataResponse>(successContent, new System.Text.Json.JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            });

                            if (CompanyDataLoadJobs.TryGetValue(jobId, out var job))
                            {
                                job.Status = "completed";
                                job.Data = companyData;
                                job.CompletedTime = DateTime.UtcNow;
                                Console.WriteLine("Data loaded successfully!");
                            }
                        }
                        catch (System.Text.Json.JsonException jsonEx)
                        {
                            Console.WriteLine($"JSON Parsing Error: {jsonEx.Message}");
                            if (CompanyDataLoadJobs.TryGetValue(jobId, out var job))
                            {
                                job.Status = "failed";
                                job.ErrorMessage = $"Failed to parse API response: {jsonEx.Message}";
                            }
                        }
                    }
                    else
                    {
                        Console.WriteLine("API returned non-JSON content");
                        if (CompanyDataLoadJobs.TryGetValue(jobId, out var job))
                        {
                            job.Status = "failed";
                            job.ErrorMessage = "API returned non-JSON content";
                        }
                    }
                }
                else
                {
                    if (CompanyDataLoadJobs.TryGetValue(jobId, out var job))
                    {
                        job.Status = "failed";
                        job.ErrorMessage = "All API endpoints returned errors. Please check the API URL and ensure it's accessible.";
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in LoadCompanyDataBackground: {ex.Message}");
                Console.WriteLine($"Stack Trace: {ex.StackTrace}");
                if (CompanyDataLoadJobs.TryGetValue(jobId, out var job))
                {
                    job.Status = "failed";
                    job.ErrorMessage = ex.Message;
                }
            }
        }

        // Static dictionary to store job statuses (in production, use Redis or database)
        private static readonly Dictionary<string, CompanyDataLoadJob> CompanyDataLoadJobs = new();

        public class LoadCompanyDataRequest
        {
            public string CompanyName { get; set; } = string.Empty;
        }

        public class CompanyDataLoadJob
        {
            public string JobId { get; set; } = string.Empty;
            public string Status { get; set; } = "processing"; // processing, completed, failed
            public string CompanyName { get; set; } = string.Empty;
            public DateTime StartTime { get; set; }
            public DateTime? CompletedTime { get; set; }
            public CompanyDataResponse? Data { get; set; }
            public string? ErrorMessage { get; set; }
        }

        public class CompanyDataResponse
        {
            public string comp_name { get; set; } = string.Empty;
            public string? account_name { get; set; }
            public string? owner_name { get; set; }
            public string? phone_number { get; set; }
            public string? email { get; set; }
            public int? founded_year { get; set; }
            public string? how_comp_works { get; set; }
            public string? location { get; set; }
            public string website { get; set; } = string.Empty;
            public string? website_url { get; set; }
            public string? http_status { get; set; }
            public SocialLinksData? social_links { get; set; }
            public string? mission_vision { get; set; }
            public CoreValuesData? core_values { get; set; }
            public string? url_selection_reason { get; set; }
            public string? organization_size { get; set; }
        }

        public class SocialLinksData
        {
            public List<string>? links { get; set; }
        }

        public class CoreValuesData
        {
            public string? data { get; set; }
        }

        // Print and PDF Export Methods
        [HttpGet]
        public async Task<IActionResult> ExportToPdf(Guid? companyId, string? searchTerm, string? columns)
        {
            try
            {
                var query = _context.ClientCompanies
                    .AsNoTracking()
                    .Where(c => !c.IsDeleted);

                // Filter by companyId if provided
                if (companyId.HasValue && companyId.Value != Guid.Empty)
                {
                    query = query.Where(c => c.CompanyId == companyId.Value);
                }

                // Apply search filter if provided
                if (!string.IsNullOrWhiteSpace(searchTerm))
                {
                    query = query.Where(c =>
                        c.CompName.Contains(searchTerm) ||
                        c.OwnerName.Contains(searchTerm) ||
                        c.Email.Contains(searchTerm) ||
                        c.PhoneNumber.Contains(searchTerm) ||
                        c.Location.Contains(searchTerm)
                    );
                }

                var companies = await query.OrderByDescending(c => c.DateAdded).ToListAsync();

                // Parse selected columns
                var selectedColumns = string.IsNullOrWhiteSpace(columns)
                    ? new[] { "compName", "ownerName", "phoneNumber", "email", "location", "zone", "area" }
                    : columns.Split(',');

                // Generate HTML for PDF
                var html = GeneratePdfHtml(companies, selectedColumns);

                // Return HTML that will be converted to PDF on client side
                return Content(html, "text/html");
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetPrintData(Guid? companyId, string? searchTerm, string? columns)
        {
            try
            {
                var query = _context.ClientCompanies
                    .AsNoTracking()
                    .Where(c => !c.IsDeleted);

                // Filter by companyId if provided
                if (companyId.HasValue && companyId.Value != Guid.Empty)
                {
                    query = query.Where(c => c.CompanyId == companyId.Value);
                }

                // Apply search filter if provided
                if (!string.IsNullOrWhiteSpace(searchTerm))
                {
                    query = query.Where(c =>
                        c.CompName.Contains(searchTerm) ||
                        c.OwnerName.Contains(searchTerm) ||
                        c.Email.Contains(searchTerm) ||
                        c.PhoneNumber.Contains(searchTerm) ||
                        c.Location.Contains(searchTerm)
                    );
                }

                var companies = await query.OrderByDescending(c => c.DateAdded).ToListAsync();

                // Parse selected columns
                var selectedColumns = string.IsNullOrWhiteSpace(columns)
                    ? new[] { "compName", "ownerName", "phoneNumber", "email", "location", "zone", "area" }
                    : columns.Split(',');

                // Generate HTML for printing
                var html = GeneratePrintHtml(companies, selectedColumns);

                return Content(html, "text/html");
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        private string GeneratePdfHtml(List<ClientCompany> companies, string[] columns)
        {
            var columnHeaders = new Dictionary<string, string>
            {
                { "compName", "Company" },
                { "ownerName", "Owner Name" },
                { "phoneNumber", "Phone Number" },
                { "email", "Email" },
                { "foundedYear", "Founded" },
                { "compType", "Type" },
                { "location", "Location" },
                { "zone", "Zone" },
                { "area", "Area" },
                { "organizationSize", "Org Size" },
                { "website", "Website" }
            };

            var html = new System.Text.StringBuilder();
            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html><head>");
            html.AppendLine("<meta charset='UTF-8'>");
            html.AppendLine("<meta name='viewport' content='width=device-width, initial-scale=1.0'>");
            html.AppendLine("<title>Company List - PDF Export</title>");
            html.AppendLine("<style>");
            html.AppendLine(@"
                * { margin: 0; padding: 0; box-sizing: border-box; }
                body { 
                    font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; 
                    margin: 15mm; 
                    color: #333; 
                    font-size: 10pt;
                    line-height: 1.4;
                }
                .header { 
                    text-align: center; 
                    margin-bottom: 20px; 
                    border-bottom: 3px solid #111827; 
                    padding-bottom: 15px; 
                }
                .header h1 { 
                    margin: 0 0 8px 0; 
                    color: #111827; 
                    font-size: 24pt; 
                    font-weight: 600;
                }
                .header p { 
                    margin: 3px 0; 
                    color: #666; 
                    font-size: 9pt; 
                }
                table { 
                    width: 100%; 
                    border-collapse: collapse; 
                    margin-top: 15px; 
                    font-size: 9pt;
                    table-layout: fixed;
                }
                th { 
                    background-color: #111827; 
                    color: white; 
                    padding: 10px 6px; 
                    text-align: left; 
                    font-weight: 600; 
                    border: 1px solid #000;
                    font-size: 9pt;
                }
                td { 
                    padding: 8px 6px; 
                    border: 1px solid #ddd;
                    word-wrap: break-word;
                    overflow-wrap: break-word;
                }
                tr:nth-child(even) { 
                    background-color: #f9fafb; 
                }
                .footer { 
                    margin-top: 20px; 
                    text-align: center; 
                    font-size: 8pt; 
                    color: #999; 
                    border-top: 1px solid #ddd; 
                    padding-top: 10px; 
                }
                .badge { 
                    display: inline-block; 
                    padding: 2px 6px; 
                    border-radius: 3px; 
                    font-size: 7pt; 
                    margin: 0 2px; 
                    background: #e5e7eb; 
                    color: #374151;
                    font-weight: 500;
                    white-space: nowrap;
                }
                .no-data {
                    text-align: center;
                    padding: 40px;
                    color: #999;
                    font-style: italic;
                }
                @media print {
                    body { 
                        margin: 10mm; 
                    }
                    .header { 
                        page-break-after: avoid; 
                    }
                    tr { 
                        page-break-inside: avoid; 
                    }
                    thead {
                        display: table-header-group;
                    }
                    tfoot {
                        display: table-footer-group;
                    }
                }
                @page {
                    size: A4 landscape;
                    margin: 10mm;
                }
            ");
            html.AppendLine("</style></head><body>");
            
            html.AppendLine("<div class='header'>");
            html.AppendLine("<h1>Company List</h1>");
            html.AppendLine($"<p>Generated on {DateTime.Now:MMMM dd, yyyy 'at' hh:mm tt}</p>");
            html.AppendLine($"<p>Total Companies: {companies.Count}</p>");
            html.AppendLine("</div>");

            if (companies.Count == 0)
            {
                html.AppendLine("<div class='no-data'>No companies found matching your criteria.</div>");
            }
            else
            {
                html.AppendLine("<table>");
                html.AppendLine("<thead><tr>");
                html.AppendLine("<th style='width: 40px;'>No.</th>");
                
                foreach (var col in columns)
                {
                    if (columnHeaders.ContainsKey(col))
                    {
                        var width = col switch
                        {
                            "compName" => "15%",
                            "ownerName" => "12%",
                            "phoneNumber" => "10%",
                            "email" => "15%",
                            "location" => "18%",
                            "zone" => "8%",
                            "area" => "8%",
                            "foundedYear" => "6%",
                            "compType" => "10%",
                            "organizationSize" => "8%",
                            "website" => "12%",
                            _ => "auto"
                        };
                        html.AppendLine($"<th style='width: {width};'>{columnHeaders[col]}</th>");
                    }
                }
                
                html.AppendLine("</tr></thead><tbody>");

                int rowNum = 1;
                foreach (var company in companies)
                {
                    html.AppendLine("<tr>");
                    html.AppendLine($"<td style='text-align: center;'>{rowNum++}</td>");

                    foreach (var col in columns)
                    {
                        var value = col switch
                        {
                            "compName" => company.CompName ?? "-",
                            "ownerName" => company.OwnerName ?? "-",
                            "phoneNumber" => company.PhoneNumber ?? "-",
                            "email" => company.Email ?? "-",
                            "foundedYear" => company.FoundedYear?.ToString() ?? "-",
                            "compType" => FormatCompanyType(company.CompType),
                            "location" => company.Location ?? "-",
                            "zone" => company.Zone ?? "-",
                            "area" => company.Area ?? "-",
                            "organizationSize" => company.OrganizationSize ?? "-",
                            "website" => company.Website_Url ?? company.Website ?? "-",
                            _ => "-"
                        };
                        html.AppendLine($"<td>{System.Net.WebUtility.HtmlEncode(value)}</td>");
                    }

                    html.AppendLine("</tr>");
                }

                html.AppendLine("</tbody></table>");
            }
            
            html.AppendLine("<div class='footer'>");
            html.AppendLine("<p>© 2026 CRM System - Confidential Document</p>");
            html.AppendLine("</div>");
            html.AppendLine("</body></html>");

            return html.ToString();
        }

        private string GeneratePrintHtml(List<ClientCompany> companies, string[] columns)
        {
            // Use the same HTML generation as PDF but optimized for printing
            return GeneratePdfHtml(companies, columns);
        }

        private string FormatCompanyType(string? compType)
        {
            if (string.IsNullOrWhiteSpace(compType)) return "-";

            try
            {
                var types = System.Text.Json.JsonSerializer.Deserialize<List<int>>(compType);
                if (types == null || types.Count == 0) return "-";

                var typeMap = new Dictionary<int, string> { { 1, "B2C" }, { 2, "B2B" }, { 3, "SAAS" } };
                var badges = types.Select(t => typeMap.ContainsKey(t) ? $"<span class='badge'>{typeMap[t]}</span>" : "").ToList();
                return string.Join(" ", badges.Where(b => !string.IsNullOrEmpty(b)));
            }
            catch
            {
                return compType;
            }
        }
    }
}
