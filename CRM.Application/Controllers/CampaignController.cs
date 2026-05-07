using System;
using System.Diagnostics;
using CRM.Application.Models;
using CRM.Application.DTOs;
using CRM.Application.Attributes;
using CRM.Core.Models;
using CRM.Core.Enums;
using CRM.DataAccess.Repositories;
using Microsoft.AspNetCore.Mvc;
using ExcelDataReader;
using System.Data;
using Microsoft.AspNetCore.Http;
using System.Text.Json;
using System.Text;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Controllers
{
    [RoleAuthorize("Admin", "CMO", "CSO")]
    public class CampaignController : Controller
    {
        private readonly ICampaignRepository _campaignRepository;
        private readonly IProductRepository _productRepository;
        private readonly AppDbContext _context;
        private readonly ILogger<CampaignController> _logger;

        public CampaignController(ICampaignRepository campaignRepository, IProductRepository productRepository, AppDbContext context, ILogger<CampaignController> logger)
        {
            _campaignRepository = campaignRepository;
            _productRepository = productRepository;
            _context = context;
            _logger = logger;
        }
        public async Task<IActionResult> Overview(Guid id)
        {
            // Important: Use the repository that includes the Product data
            var campaign = await _campaignRepository.GetByIdAsync(id);

            if (campaign == null)
            {
                return RedirectToAction("Index");
            }

            return View(campaign);
        }

        public async Task<IActionResult> Compare(string ids)
        {
            if (string.IsNullOrEmpty(ids)) return RedirectToAction("Index");

            var idList = ids.Split(',', StringSplitOptions.RemoveEmptyEntries)
                           .Select(s => s.Trim())
                           .Where(s => Guid.TryParse(s, out _))
                           .Select(Guid.Parse)
                           .ToList();

            if (!idList.Any()) return RedirectToAction("Index");

            var campaigns = new List<Campaign>();
            foreach (var id in idList)
            {
                var campaign = await _campaignRepository.GetByIdAsync(id);
                if (campaign != null) campaigns.Add(campaign);
            }

            return View(campaigns);
        }

        public IActionResult Index()
        {
            return View();
        }

        public async Task<IActionResult> GetList()
        {
            try
            {
                // Get current user's CompanyId from claims
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                
                _logger.LogInformation($"GetList called. CompanyId claim: {companyIdClaim}");
                
                if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                {
                    _logger.LogWarning("No valid CompanyId found in claims");
                    return Json(new List<CampaignGridDto>());
                }

                var campaigns = await _campaignRepository.GetAllAsync();
                _logger.LogInformation($"Total campaigns from repository: {campaigns.Count()}");
                
                // Filter by CompanyId
                var filteredCampaigns = campaigns.Where(c => c.CompanyId == companyId).ToList();
                _logger.LogInformation($"Filtered campaigns for company {companyId}: {filteredCampaigns.Count}");
                
                // Log some campaign details for debugging
                if (filteredCampaigns.Any())
                {
                    var firstCampaign = filteredCampaigns.First();
                    _logger.LogInformation($"First campaign: Id={firstCampaign.Id}, Name={firstCampaign.CampaignName}, CompanyId={firstCampaign.CompanyId}");
                }
                
                var dtos = filteredCampaigns.Select(c => new CampaignGridDto
                {
                    Id = c.Id,
                    No = c.Id.ToString().Substring(0, 8),
                    ProductName = c.Product?.ProductName ?? "N/A",
                    CampaignId = c.PlatformCampaignId ?? "",
                    CampaignName = c.CampaignName ?? "",
                    PlatformName = c.PlatformName ?? "",
                    Date = c.StartDate?.ToString("yyyy-MM-dd") + (c.EndDate.HasValue ? " to " + c.EndDate.Value.ToString("yyyy-MM-dd") : ""),
                    TotalLeads = c.TotalLeads ?? "0",
                    TotalCost = c.TotalCost ?? "0",
                    CostPerLead = c.PerLeadCost ?? "0",
                    // Remarks = c.Description ?? ""
                    AssignedToUserId = c.AssignedToUserId,
                    AssignedToUserName = c.AssignedToUser != null ? c.AssignedToUser.FullName : null
                }).ToList();

                _logger.LogInformation($"Returning {dtos.Count} campaign DTOs");
                return Json(dtos);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in GetList");
                return Json(new List<CampaignGridDto>());
            }
        }


        [HttpGet]
        public async Task<IActionResult> GetById(Guid id)
        {
            var campaign = await _campaignRepository.GetByIdAsync(id);
            if (campaign == null) return NotFound();

            var dto = new SaveCampaignDto
            {
                Id = campaign.Id,
                ProductId = campaign.ProductId,
                CampaignId = campaign.PlatformCampaignId,
                CampaignName = campaign.CampaignName,
                PlatformName = campaign.PlatformName,
                Date = campaign.StartDate?.ToString("yyyy-MM-dd") + (campaign.EndDate.HasValue ? " to " + campaign.EndDate.Value.ToString("yyyy-MM-dd") : ""),
                TotalLeads = campaign.TotalLeads,
                TotalCost = campaign.TotalCost,
                CostPerLead = campaign.PerLeadCost,
                // Remarks = campaign.Description
            };

            return Json(dto);
        }

        [HttpPost]
        public async Task<IActionResult> Save([FromBody] SaveCampaignDto dto)
        {
            if (!ModelState.IsValid)
            {
                // This returns the specific error (e.g., "The ProductId field is required")
                return BadRequest(ModelState);
            }


            if (dto == null) return BadRequest("Invalid data");

            Campaign campaign;
            if (dto.Id.HasValue && dto.Id.Value != Guid.Empty)
            {
                campaign = await _campaignRepository.GetByIdAsync(dto.Id.Value);
                if (campaign == null) return NotFound();
            }
            else
            {
                campaign = new Campaign();

                // Get current user's CompanyId from claims
                var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
                if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
                {
                    return BadRequest("Company context not found. Please log in again.");
                }
                
                campaign.CompanyId = companyId;
                _logger.LogInformation($"Creating new campaign for company: {companyId}");
            }

            // Set properties on campaign (for both new and existing)
            campaign.ProductId = dto.ProductId;
            campaign.PlatformCampaignId = dto.CampaignId;
            campaign.CampaignName = dto.CampaignName;
            campaign.PlatformName = dto.PlatformName;

            // In your model, these are strings. Ensure the DTO handles them.
            campaign.TotalLeads = dto.TotalLeads?.ToString();
            campaign.TotalCost = dto.TotalCost?.ToString();
            campaign.PerLeadCost = dto.CostPerLead?.ToString();
            // campaign.Description = dto.Remarks;

            // Handle Date Range
            if (!string.IsNullOrEmpty(dto.Date))
            {
                var dates = dto.Date.Split(new[] { " to " }, StringSplitOptions.None);

                if (DateTime.TryParse(dates[0], out var start))
                {
                    // Force the Kind to Utc so PostgreSQL accepts it
                    campaign.StartDate = DateTime.SpecifyKind(start, DateTimeKind.Utc);
                }

                if (dates.Length > 1 && DateTime.TryParse(dates[1], out var end))
                {
                    // Force the Kind to Utc
                    campaign.EndDate = DateTime.SpecifyKind(end, DateTimeKind.Utc);
                }
                else
                {
                    campaign.EndDate = null;
                }
            }

            // Save to database
            if (dto.Id.HasValue && dto.Id.Value != Guid.Empty)
                await _campaignRepository.UpdateAsync(campaign);
            else
                await _campaignRepository.CreateAsync(campaign);

            return Json(new { success = true, id = campaign.Id });
        }

        [HttpPost]
        public async Task<IActionResult> Delete(Guid id)
        {
            var result = await _campaignRepository.DeleteAsync(id);
            return Json(new { success = result });
        }

        // API: POST /Campaign/BulkDelete
        [HttpPost]
        public async Task<IActionResult> BulkDelete([FromBody] List<Guid> campaignIds)
        {
            try
            {
                if (campaignIds == null || !campaignIds.Any())
                {
                    return BadRequest(new { success = false, message = "No campaigns selected for deletion" });
                }

                int deletedCount = 0;
                foreach (var campaignId in campaignIds)
                {
                    var result = await _campaignRepository.DeleteAsync(campaignId);
                    if (result)
                    {
                        deletedCount++;
                    }
                }

                return Json(new { success = true, message = $"{deletedCount} campaign(s) deleted successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error deleting campaigns", error = ex.Message });
            }
        }

       [HttpPost]
public async Task<IActionResult> Upload(IFormFile file)
{
    try
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { success = false, message = "No file uploaded." });

        // Get current user's CompanyId from claims
        var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
        if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
        {
            return BadRequest(new { success = false, message = "Company context not found. Please log in again." });
        }
        
        _logger.LogInformation($"Uploading campaign file for company: {companyId}");
            
        var campaignNameFromFile = Path.GetFileNameWithoutExtension(file.FileName);
        var fileExtension = Path.GetExtension(file.FileName).ToLower();

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        var products = await _productRepository.GetAllAsync();
        var defaultProduct = products.FirstOrDefault(p => p.IsActive) ?? products.FirstOrDefault();
        if (defaultProduct == null)
            return BadRequest(new { success = false, message = "No products found. Please create a product first." });

        // Detect if file is UTF-16 TSV (Facebook/Meta export format)
        bool isUtf16Tsv = await IsUtf16FileAsync(file);

        List<Dictionary<string, string>> rows;

        if (isUtf16Tsv)
            rows = ParseUtf16TsvFile(file);
        else
            rows = ParseExcelFile(file, fileExtension);

        if (rows.Count == 0)
            return BadRequest(new { success = false, message = "No data rows found in file." });

        // Build Campaign from first row campaign-level fields
        var firstRow = rows[0];
        var campaign = new Campaign
        {
            Id          = Guid.NewGuid(),
            CompanyId   = companyId,
            ProductId   = defaultProduct.Id,
            CampaignName = campaignNameFromFile,
            PlatformName = firstRow.GetValueOrDefault("platform") ?? "",
            PlatformCampaignId = firstRow.GetValueOrDefault("campaign_id") is { Length: > 0 } cid 
                            ? cid : Guid.NewGuid().ToString("N")[..10],
            DateAdded   = DateTime.UtcNow,
            IsActive    = true,
            PreScanLeads = new List<PreScanLead>()
        };

        if (firstRow.TryGetValue("created_time", out var ctStr) && 
            DateTime.TryParse(ctStr, out var ct))
            campaign.StartDate = DateTime.SpecifyKind(ct, DateTimeKind.Utc);

        // Columns that are campaign-level only — skip from ExtraData
        var campaignLevelColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "campaign_id", "campaign_name", "created_time", "platform",
            "adset_id", "adset_name", "form_id", "form_name"
        };
                foreach (var rowData in rows)
            {
                var lead = new PreScanLead
                {
                    Id         = Guid.NewGuid(),
                    CampaignId = campaign.Id,
                    CompanyId  = companyId,
                    DateAdded  = DateTime.UtcNow,
                    IsActive   = true,
                    Status     = PreScanLeadStatus.New,
                    ProductName = defaultProduct.ProductName, // Fallback product name
                    ProductCode = defaultProduct.ProductCode  // Fallback product code
                };

            var extra = new Dictionary<string, string>();

            foreach (var kvp in rowData)
            {
                var colKey = kvp.Key.Trim();
                var value  = kvp.Value?.Trim() ?? "";

                bool isWh = false;
                var lowerColKey = colKey.ToLower().Trim(' ', '_', '-', '"', '\'');
                var whWords = new[] { "why", "how", "what", "when", "where", "who", "which", "whose", "whom" };
                if (whWords.Any(w => lowerColKey.StartsWith(w)) || colKey.Contains("?"))
                {
                    isWh = true;
                    extra[colKey] = value;
                }

                if (ColumnMappings.TryGetValue(colKey, out var setter))
                {
                    setter(lead, value);
                }
                else if (!isWh && !campaignLevelColumns.Contains(colKey))
                {
                    // Everything unrecognized goes to ExtraData
                    extra[colKey] = value;
                }
            }

            lead.ExtraData = extra.Any() ? JsonSerializer.Serialize(extra) : null;
            campaign.PreScanLeads.Add(lead);
        }

        campaign.TotalLeads = campaign.PreScanLeads.Count.ToString();
        await _campaignRepository.CreateAsync(campaign);

        return Json(new { success = true, name = campaign.CampaignName, count = campaign.PreScanLeads.Count });
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Error occurred during Excel upload in Campaign.");
        return Json(new { success = false, message = ex.Message, innerException = ex.InnerException?.Message ?? "No inner exception", stackTrace = ex.StackTrace });
    }
}

// ── Helpers ──────────────────────────────────────────────────────────────────

private static async Task<bool> IsUtf16FileAsync(IFormFile file)
{
    using var stream = file.OpenReadStream();
    var bom = new byte[2];
    await stream.ReadAsync(bom, 0, 2);
    // UTF-16 LE BOM = FF FE
    return bom[0] == 0xFF && bom[1] == 0xFE;
}

private static List<Dictionary<string, string>> ParseUtf16TsvFile(IFormFile file)
{
    var rows = new List<Dictionary<string, string>>();
    using var stream = file.OpenReadStream();
    using var reader = new StreamReader(stream, Encoding.Unicode); // UTF-16 LE

    var headerLine = reader.ReadLine();
    if (string.IsNullOrEmpty(headerLine)) return rows;

    var headers = headerLine.Split('\t').Select(h => h.Trim()).ToList();

    while (!reader.EndOfStream)
    {
        var line = reader.ReadLine();
        if (string.IsNullOrWhiteSpace(line)) continue;

        var values = line.Split('\t').Select(v => v.Trim().Trim('"')).ToList();
        var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < headers.Count && i < values.Count; i++)
            row[headers[i]] = values[i];

        rows.Add(row);
    }
    return rows;
}

private static List<Dictionary<string, string>> ParseExcelFile(IFormFile file, string extension)
{
    var rows = new List<Dictionary<string, string>>();
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    using var stream = file.OpenReadStream();
    IExcelDataReader reader = extension switch
    {
        ".csv"  => ExcelReaderFactory.CreateCsvReader(stream),
        ".xlsx" => ExcelReaderFactory.CreateOpenXmlReader(stream),
        ".xls"  => ExcelReaderFactory.CreateBinaryReader(stream),
        _       => ExcelReaderFactory.CreateReader(stream)
    };

    using (reader)
    {
        var result = reader.AsDataSet(new ExcelDataSetConfiguration
        {
            ConfigureDataTable = _ => new ExcelDataTableConfiguration { UseHeaderRow = true }
        });

        if (result.Tables.Count == 0) return rows;
        var table = result.Tables[0];
        var headers = table.Columns.Cast<DataColumn>().Select(c => c.ColumnName.Trim()).ToList();

        foreach (DataRow row in table.Rows)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < headers.Count; i++)
                dict[headers[i]] = row[i]?.ToString().Trim() ?? "";
            rows.Add(dict);
        }
    }
    return rows;
}
        public async Task<IActionResult> Detailed(Guid campaignId)
        {
            var campaign = await _campaignRepository.GetByIdAsync(campaignId);
            if (campaign == null) return RedirectToAction("Index");

            return View(campaign);
        }

        // public async Task<IActionResult> GetDetailedList()
        // {
        //     var campaigns = await _campaignRepository.GetAllAsync();
        //     var flattenedList = new List<Dictionary<string, object>>();

        //     foreach (var c in campaigns)
        //     {
        //         var row = new Dictionary<string, object>
        //         {
        //             { "Id", c.Id },
        //             { "CampaignName", c.CampaignName ?? "" },
        //             { "PlatformName", c.PlatformName ?? "" },
        //             { "Date", c.StartDate?.ToString("yyyy-MM-dd") ?? "" },
        //             { "TotalLeads", c.TotalLeads ?? "0" },
        //             { "TotalCost", c.TotalCost ?? "0" },
        //             { "PerLeadCost", c.PerLeadCost ?? "0" },
        //             { "ProductName", c.Product?.ProductName ?? "N/A" }
        //         };

        //         if (!string.IsNullOrEmpty(c.ExtraData))
        //         {
        //             try
        //             {
        //                 var extra = JsonSerializer.Deserialize<Dictionary<string, object>>(c.ExtraData);
        //                 if (extra != null)
        //                 {
        //                     foreach (var kvp in extra)
        //                     {
        //                         if (!row.ContainsKey(kvp.Key)) row[kvp.Key] = kvp.Value;
        //                     }
        //                 }
        //             }
        //             catch { }
        //         }

        //         flattenedList.Add(row);
        //     }

        //     return Json(flattenedList);
        // }

        // private List<string> ParseCsvLine(string line)
        // {
        //     var values = new List<string>();
        //     bool inQuotes = false;
        //     string currentValue = "";

        //     for (int i = 0; i < line.Length; i++)
        //     {
        //         char c = line[i];

        //         if (c == '\"')
        //         {
        //             if (inQuotes && i + 1 < line.Length && line[i + 1] == '\"')
        //             {
        //                 // Escaped quote
        //                 currentValue += '\"';
        //                 i++;
        //             }
        //             else
        //             {
        //                 inQuotes = !inQuotes;
        //             }
        //         }
        //         else if (c == ',' && !inQuotes)
        //         {
        //             values.Add(currentValue);
        //             currentValue = "";
        //         }
        //         else
        //         {
        //             currentValue += c;
        //         }
        //     }
        //     values.Add(currentValue);
        //     return values;
        // }

        public async Task<IActionResult> GetDetailedList()
        {
            // Get current user's CompanyId from claims
            var companyIdClaim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
            if (string.IsNullOrEmpty(companyIdClaim) || !Guid.TryParse(companyIdClaim, out Guid companyId))
            {
                return Json(new List<Dictionary<string, object>>());
            }

            var campaigns = await _campaignRepository.GetAllAsync();
            
            // Filter by CompanyId
            var filteredCampaigns = campaigns.Where(c => c.CompanyId == companyId);
            
            var flattenedList = new List<Dictionary<string, object>>();

            foreach (var c in filteredCampaigns)
            {
                var row = new Dictionary<string, object>
                {
                    { "Id", c.Id },
                    { "CampaignName", c.CampaignName ?? "" },
                    { "PlatformName", c.PlatformName ?? "" },
                    { "Date", c.StartDate?.ToString("yyyy-MM-dd") ?? "" },
                    { "TotalLeads", c.TotalLeads ?? "0" },
                    { "TotalCost", c.TotalCost ?? "0" },
                    { "PerLeadCost", c.PerLeadCost ?? "0" },
                    { "ProductName", c.Product?.ProductName ?? "N/A" }
                };

                // Merge ExtraData
                //if (!string.IsNullOrEmpty(c.ExtraData))
                //{
                //     try
                //     {
                //         var extra = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(c.ExtraData);
                //         if (extra != null)
                //         {
                //             foreach (var kvp in extra)
                //             {
                //                 // Avoid overwriting standard keys if collision occurs (optional safety)
                //                 if (!row.ContainsKey(kvp.Key))
                //                 {
                //                     row[kvp.Key] = kvp.Value;
                //                 }
                //             }
                //         }
                //     }
                //     catch { /* ignore invalid json */ }
                // }

                flattenedList.Add(row);
            }

            return Json(flattenedList);
        }
      

        public async Task<IActionResult> GetProducts()
        {
            var products = await _productRepository.GetAllAsync();
            // Repository already filters IsDeleted, just return all products
            return Json(products.Select(p => new { id = p.Id, name = p.ProductName }));
        }

        // Diagnostic endpoint to check product status
        [HttpGet]
        public async Task<IActionResult> CheckProducts()
        {
            var products = await _productRepository.GetAllAsync();
            var productList = products.Select(p => new
            {
                id = p.Id,
                name = p.ProductName,
                code = p.ProductCode,
                isActive = p.IsActive,
                isDeleted = p.IsDeleted,
                companyId = p.CompanyId
            }).ToList();

            return Json(new
            {
                totalProducts = productList.Count,
                products = productList,
                message = productList.Count == 0 
                    ? "No products found. Repository filters IsDeleted=true automatically." 
                    : $"Found {productList.Count} product(s)"
            });
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        [HttpGet]
        public async Task<IActionResult> GetShareFormData()
        {
            var currentUserIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            Guid? currentUserId = null;
            if (Guid.TryParse(currentUserIdStr, out var parsedId))
            {
                currentUserId = parsedId;
            }

            var employees = await _context.Users
                .Where(u => !u.IsDeleted && u.IsActive && u.Id != currentUserId)
                .Select(u => new { id = u.Id, name = u.FullName })
                .ToListAsync();

            // var departments = await _context.Users
            //     .Where(u => !u.IsDeleted && u.IsActive && !string.IsNullOrEmpty(u.Designation))
            //     .Select(u => u.Designation)
            //     .Distinct()
            //     .ToListAsync();

            return Json(new { employees});
        }

        [HttpPost]
        public async Task<IActionResult> ShareCampaign([FromBody] CampaignAssignmentDto dto)
        {
            if (dto == null || dto.CampaignId == Guid.Empty || dto.AssignedToUserIds == null || !dto.AssignedToUserIds.Any())
            {
                return BadRequest("Invalid sharing data. Please select at least one user.");
            }

            var campaign = await _campaignRepository.GetByIdAsync(dto.CampaignId);
            if (campaign == null)
            {
                return BadRequest("Campaign not found.");
            }

            // Get current user ID (assuming you have a way to get it from HttpContext)
            var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            Guid? assignedByUserId = null;
            if (!string.IsNullOrEmpty(currentUserId) && Guid.TryParse(currentUserId, out var userId))
            {
                assignedByUserId = userId;
            }

            // Create assignments for each selected user
            var assignments = new List<CampaignAssignment>();
            var sharedAt = DateTime.UtcNow;
            
            // Parse Date Range if provided
            DateTime? startDate = null;
            DateTime? endDate = null;
            if (!string.IsNullOrEmpty(dto.DateRange))
            {
                var dates = dto.DateRange.Split(new[] { " to " }, StringSplitOptions.None);
                if (DateTime.TryParse(dates[0], out var start))
                {
                    startDate = DateTime.SpecifyKind(start, DateTimeKind.Utc);
                }
                if (dates.Length > 1 && DateTime.TryParse(dates[1], out var end))
                {
                    endDate = DateTime.SpecifyKind(end, DateTimeKind.Utc);
                }
            }
            
            foreach (var assignedToUserId in dto.AssignedToUserIds)
            {
                var assignment = new CampaignAssignment
                {
                    CampaignId = dto.CampaignId,
                    AssignedToUserId = assignedToUserId,
                    AssignedByUserId = assignedByUserId,
                    CompanyId = campaign.CompanyId,
                    // Department = dto.Department,
                    StartDate = startDate,
                    EndDate = endDate,
                    IsActive = true,
                    DateAdded = sharedAt,
                    SharedAt = sharedAt
                };
                assignments.Add(assignment);
            }

            _context.CampaignAssignments.AddRange(assignments);
            await _context.SaveChangesAsync();

            return Json(new { success = true, count = assignments.Count });
        }
        [HttpPost]
        [HttpPost]
        public async Task<IActionResult> BulkAssign([FromBody] BulkAssignDto dto)
        {
            if (dto == null || dto.LeadIds == null || !dto.LeadIds.Any() || string.IsNullOrEmpty(dto.AssignedToUserId))
            {
                return BadRequest("Invalid assignment data.");
            }

            if (!Guid.TryParse(dto.AssignedToUserId, out Guid assignedToUserId))
            {
                return BadRequest("Invalid user ID.");
            }

            var currentUserIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            Guid? assignedByUserId = null;
            if (Guid.TryParse(currentUserIdStr, out var parsedId))
            {
                assignedByUserId = parsedId;
            }

            var assignments = new List<CampaignAssignment>();
            var now = DateTime.UtcNow;

            foreach (var campaignId in dto.LeadIds)
            {
                // Remove existing assignment
                var existing = await _context.CampaignAssignments
                    .FirstOrDefaultAsync(a => a.CampaignId == campaignId && !a.IsDeleted);
                if (existing != null)
                {
                    existing.IsDeleted = true;
                    existing.DateDeleted = now;
                    _context.CampaignAssignments.Update(existing);
                }

                var assignment = new CampaignAssignment
                {
                    CampaignId = campaignId,
                    AssignedToUserId = assignedToUserId,
                    AssignedByUserId = assignedByUserId,
                    CompanyId = (await _context.Campaigns.FindAsync(campaignId))?.CompanyId ?? Guid.Empty,
                    SharedAt = now,
                    DateAdded = now,
                    DateUpdated = now,
                    IsActive = true,
                    IsDeleted = false
                };
                assignments.Add(assignment);
            }

            _context.CampaignAssignments.AddRange(assignments);
            await _context.SaveChangesAsync();

            return Json(new { success = true, count = assignments.Count });
        }

        [HttpPost]
        public async Task<IActionResult> AssignCampaign([FromBody] AssignCampaignDto dto)
        {
            if (dto == null || dto.CampaignId == Guid.Empty || dto.AssignedToUserId == Guid.Empty)
            {
                return BadRequest("Invalid assignment data. Please select a user.");
            }

            var campaign = await _campaignRepository.GetByIdAsync(dto.CampaignId);
            if (campaign == null)
            {
                return BadRequest("Campaign not found.");
            }
            // Check if campaign is already assigned to someone else
            if (campaign.AssignedToUserId != null && campaign.AssignedToUserId != dto.AssignedToUserId)
            {
                var existingUser = await _context.Users.FindAsync(campaign.AssignedToUserId);
                var existingUserName = existingUser?.FullName ?? "Unknown User";
                return Json(new { 
                    success = false, 
                    message = $"This campaign is already assigned to {existingUserName}. Cannot reassign.",
                    alreadyAssigned = true
                });
            }

            // Update the assigned user
            campaign.AssignedToUserId = dto.AssignedToUserId;
            await _campaignRepository.UpdateAsync(campaign);

            // Get all PreScanLeads for this campaign and assign them to the same user
            var preScanLeads = await _context.PreScanLeads
                .Where(psl => psl.CampaignId == dto.CampaignId && !psl.IsDeleted)
                .ToListAsync();

            var currentUserIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            Guid? currentUserId = null;
            if (!string.IsNullOrEmpty(currentUserIdStr) && Guid.TryParse(currentUserIdStr, out var userId))
            {
                currentUserId = userId;
            }

            foreach (var preScanLead in preScanLeads)
            {
                // Check if there's an existing assignment for this PreScanLead
                var existingAssignment = await _context.PreScanLeadAssignments
                    .FirstOrDefaultAsync(a => a.PreScanLeadId == preScanLead.Id && !a.IsDeleted);

                if (existingAssignment != null)
                {
                    // Update existing assignment
                    existingAssignment.AssignedToUserId = dto.AssignedToUserId;
                    existingAssignment.AssignedByUserId = currentUserId;
                    existingAssignment.SharedAt = DateTime.UtcNow;
                }
                else
                {
                    // Create new assignment
                    var newAssignment = new PreScanLeadAssignment
                    {
                        Id = Guid.NewGuid(),
                        PreScanLeadId = preScanLead.Id,
                        AssignedToUserId = dto.AssignedToUserId,
                        AssignedByUserId = currentUserId,
                        SharedAt = DateTime.UtcNow,
                        IsDeleted = false
                    };
                    await _context.PreScanLeadAssignments.AddAsync(newAssignment);
                }

                // Also set the direct AssignedToUserId on PreScanLead for convenience
                preScanLead.AssignedToUserId = dto.AssignedToUserId;
            }

            if (preScanLeads.Any())
            {
                await _context.SaveChangesAsync();
            }

            // Get assigned user name for response
            var assignedUser = await _context.Users.FindAsync(dto.AssignedToUserId);
            var assignedUserName = assignedUser?.FullName ?? "Unknown User";

            return Json(new { 
                success = true, 
                assignedTo = assignedUserName,
                preScanLeadsCount = preScanLeads.Count
            });
        }

        [HttpPost]
        public async Task<IActionResult> UnassignCampaign([FromBody] Guid campaignId)
        {
            if (campaignId == Guid.Empty)
            {
                return BadRequest("Invalid campaign ID.");
            }

            var campaign = await _campaignRepository.GetByIdAsync(campaignId);
            if (campaign == null)
            {
                return BadRequest("Campaign not found.");
            }

            // Remove assignment
            campaign.AssignedToUserId = null;

            await _campaignRepository.UpdateAsync(campaign);

            return Json(new { success = true });
        }


        /// <summary>
        /// Get the complete sharing chain for a campaign
        /// Shows who shared to whom and when
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetSharingChain(Guid campaignId)
        {
            var sharingChain = await _context.CampaignAssignments
                .Where(ca => ca.CampaignId == campaignId && !ca.IsDeleted)
                .OrderBy(ca => ca.SharedAt)
                .Select(ca => new
                {
                    id = ca.Id,
                    assignedToUserId = ca.AssignedToUserId,
                    assignedToUserName = ca.AssignedToUser != null ? ca.AssignedToUser.FullName : "Unknown",
                    assignedByUserId = ca.AssignedByUserId,
                    assignedByUserName = ca.AssignedByUser != null ? ca.AssignedByUser.FullName : "Original Owner",
                    sharedAt = ca.SharedAt,
                    isActive = ca.IsActive
                })
                .ToListAsync();

            return Json(new { success = true, chain = sharingChain });
        }

      private static readonly Dictionary<string, Action<PreScanLead, string>> ColumnMappings =
    new Dictionary<string, Action<PreScanLead, string>>(StringComparer.OrdinalIgnoreCase)
{
    // Contact Person (with spaces for Excel compatibility)
    { "Contact Person",     (lead, v) => lead.ContactPerson = v },
    { "full_name",          (lead, v) => lead.ContactPerson = v },
    { "username",           (lead, v) => lead.ContactPerson = v },
    { "user_name",          (lead, v) => lead.ContactPerson = v },
    { "ig_handle",          (lead, v) => lead.ContactPerson = v },
    { "name",               (lead, v) => lead.ContactPerson = v },
    { "visitor_name",       (lead, v) => lead.ContactPerson = v },
    { "attendee_name",      (lead, v) => lead.ContactPerson = v },
    { "contact",            (lead, v) => lead.ContactPerson = v },

    // Company Name (with spaces for Excel compatibility)
    { "Company Name",       (lead, v) => lead.CompanyName = v },
    { "organization",       (lead, v) => lead.CompanyName = v },
    { "company",            (lead, v) => lead.CompanyName = v },
    {"company_name",        (lead,v)  => lead.CompanyName = v },
    
    // Phone / Mobile No (with spaces for Excel compatibility)
    { "Mobile No",          (lead, v) => lead.Phone = v.Replace("p:", "").Trim() },
    { "phone_number",       (lead, v) => lead.Phone = v.Replace("p:", "").Trim() },
    { "phone",              (lead, v) => lead.Phone = v },
    { "mobile",             (lead, v) => lead.Phone = v },

    // Email / Mail ID (with spaces for Excel compatibility)
    { "Mail ID",            (lead, v) => lead.Email = v },
    { "email",              (lead, v) => lead.Email = v },

    // Location - Zone and Area (with spaces for Excel compatibility)
    { "Zone",               (lead, v) => lead.Zone = v },
    { "city",               (lead, v) => lead.Zone = v },
    { "Area",               (lead, v) => lead.Area = v },
    { "are",                (lead, v) => lead.Area = v },
    { "Area Name",          (lead, v) => lead.Area = v },
    { "area_",              (lead, v) => lead.Area = v },
    { "Location",           (lead, v) => lead.Area = v },
    { "District",           (lead, v) => lead.Area = v },

    // Job / Designation (with spaces for Excel compatibility)
    { "Designation",        (lead, v) => lead.Designation = v },
    { "job_title",          (lead, v) => lead.Designation = v },

    // Query/Rating/Next Step (with spaces for Excel compatibility)
    { "Query",              (lead, v) => lead.Query = v },
    { "Rating",             (lead, v) => lead.Remarks = string.IsNullOrEmpty(lead.Remarks) ? $"Rating: {v}" : $"{lead.Remarks}; Rating: {v}" },
    { "Next Step",          (lead, v) => lead.Remarks = string.IsNullOrEmpty(lead.Remarks) ? $"Next Step: {v}" : $"{lead.Remarks}; Next Step: {v}" },
    { "next_step",          (lead, v) => lead.Remarks = string.IsNullOrEmpty(lead.Remarks) ? $"Next Step: {v}" : $"{lead.Remarks}; Next Step: {v}" },

    // Lead source
    { "platform",           (lead, v) => lead.LeadSource = v },
    { "source",             (lead, v) => lead.LeadSource = v },
    { "lead_source",        (lead, v) => lead.LeadSource = v },
    { "campaign_platform",  (lead, v) => lead.LeadSource = v },
    { "lead_platform",      (lead, v) => lead.LeadSource = v },
    { "medium",             (lead, v) => lead.Medium = v },

    // Employees
    { "__how_many_employees_do_you_have?", (lead, v) => {
        var digits = new string(v.Where(char.IsDigit).ToArray());
        if (int.TryParse(digits, out int emp)) lead.Employee = emp;
    }},
    { "how_many_employees_do_you_have?", (lead, v) => {
        var digits = new string(v.Where(char.IsDigit).ToArray());
        if (int.TryParse(digits, out int emp)) lead.Employee = emp;
    }},
    { "employee",           (lead, v) => { if (int.TryParse(v, out int e)) lead.Employee = e; }},
    { "employees",          (lead, v) => { if (int.TryParse(v, out int e)) lead.Employee = e; }},

    // Dates
    { "start_date",         (lead, v) => lead.StartDate = DateTime.TryParse(v, out var sd) ? DateTime.SpecifyKind(sd, DateTimeKind.Utc) : (DateTime?)null },
    { "end_date",           (lead, v) => lead.EndDate   = DateTime.TryParse(v, out var ed) ? DateTime.SpecifyKind(ed, DateTimeKind.Utc) : (DateTime?)null },

    // Demonstration
    { "how_would_you_like_the_demonstration?", (lead, v) => {
        if (v.Contains("online", StringComparison.OrdinalIgnoreCase)) lead.Demonstration = "Online";
        else if (v.Contains("physical", StringComparison.OrdinalIgnoreCase)) lead.Demonstration = "Physical";
        else lead.Demonstration = v;
    }},
    { "how would you like the demonstration?", (lead, v) => {
        if (v.Contains("online", StringComparison.OrdinalIgnoreCase)) lead.Demonstration = "Online";
        else if (v.Contains("physical", StringComparison.OrdinalIgnoreCase)) lead.Demonstration = "Physical";
        else lead.Demonstration = v;
    }},
    { "online_demonstration_(via_meeting)", (lead, v) => {
        if (v.Contains("online", StringComparison.OrdinalIgnoreCase)) lead.Demonstration = "Online";
        else if (v.Contains("physical", StringComparison.OrdinalIgnoreCase)) lead.Demonstration = "Physical";
        else lead.Demonstration = v;
    }},
    { "online demonstration (via meeting)", (lead, v) => {
        if (v.Contains("online", StringComparison.OrdinalIgnoreCase)) lead.Demonstration = "Online";
        else if (v.Contains("physical", StringComparison.OrdinalIgnoreCase)) lead.Demonstration = "Physical";
        else lead.Demonstration = v;
    }},
    { "demonstration", (lead, v) => {
        if (v.Contains("online", StringComparison.OrdinalIgnoreCase)) lead.Demonstration = "Online";
        else if (v.Contains("physical", StringComparison.OrdinalIgnoreCase)) lead.Demonstration = "Physical";
        else lead.Demonstration = v;
    }},

    // Other model fields
    { "owner_name",         (lead, v) => lead.OwnerName = v },
    { "owner",              (lead, v) => lead.OwnerName = v },
    { "product_name",       (lead, v) => lead.ProductName = v },
    { "product",            (lead, v) => lead.ProductName = v },
    { "product_logo",       (lead, v) => lead.ProductLogo = v },
    { "product_code",       (lead, v) => lead.ProductCode = v },
    { "lead_assigned",      (lead, v) => lead.LeadAssigned = v },
    { "assigned_to",        (lead, v) => lead.LeadAssigned = v },
    { "lead_type",          (lead, v) => {
        if (Enum.TryParse<LeadType>(v.Replace(" ", ""), true, out var lt))
            lead.LeadType = lt;
    }},

    // Campaign-level — intentionally no-op here, handled in Upload()
    { "campaign_id",        (lead, v) => { } },
    { "campaign_name",      (lead, v) => { } },
    { "created_time",       (lead, v) => { } },
};
        [HttpPost]
        [Route("Campaign/{campaignId}/ImportLeads")]
        public async Task<IActionResult> ImportLeads(Guid campaignId, IFormFile file)
        {
            try
            {
                if (file == null || file.Length == 0)
                    return BadRequest("No file uploaded.");

                var campaign = await _campaignRepository.GetByIdAsync(campaignId);
                if (campaign == null)
                    return NotFound("Campaign not found.");

                var companyId = campaign.CompanyId;
                // Get product details if available through the campaign
                string productName = campaign.Product?.ProductName ?? "";
                string productCode = campaign.Product?.ProductCode ?? "";

                var extension = Path.GetExtension(file.FileName).ToLower();
                var leads = new List<PreScanLead>();
                if (extension == ".csv")
                    leads = ParseCsvLeads(file, campaignId, companyId, productName, productCode);
                else if (extension == ".xlsx" || extension == ".xls")
                    leads = ParseExcelLeads(file, campaignId, companyId, productName, productCode);
                else
                    return BadRequest("Unsupported file format. Please upload a CSV or Excel file.");


                foreach (var lead in leads)
                    campaign.PreScanLeads.Add(lead);

                campaign.TotalLeads = campaign.PreScanLeads.Count.ToString();
                await _campaignRepository.UpdateAsync(campaign);

                return Json(new { success = true, imported = leads.Count });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred during ImportLeads.");
                return Json(new { success = false, message = ex.Message, innerException = ex.InnerException?.Message ?? "No inner exception", stackTrace = ex.StackTrace });
            }
        }
        private List<string> ParseCsvLine(string line)
        {
            var values = new List<string>();
            bool inQuotes = false;
            string currentValue = "";

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (c == '\"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '\"')
                    {
                        // Escaped quote
                        currentValue += '\"';
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == ',' && !inQuotes)
                {
                    values.Add(currentValue);
                    currentValue = "";
                }
                else
                {
                    currentValue += c;
                }
            }
            values.Add(currentValue);
            return values;
        }
        private List<PreScanLead> ParseCsvLeads(IFormFile file, Guid campaignId, Guid companyId, string defaultProductName, string defaultProductCode)
        {
            var leads = new List<PreScanLead>();
            using var reader = new StreamReader(file.OpenReadStream());
            var headerLine = reader.ReadLine();
            if (headerLine == null) return leads;

            // Use your existing ParseCsvLine method for headers too
            var headers = ParseCsvLine(headerLine).Select(h => h.Trim()).ToList();

            while (!reader.EndOfStream)
            {
                var line = reader.ReadLine();
                if (string.IsNullOrWhiteSpace(line)) continue;

                // FIX: Use ParseCsvLine instead of line.Split(',')
                var values = ParseCsvLine(line);

                var lead = new PreScanLead
                {
                    CampaignId = campaignId,
                    CompanyId = companyId,
                    DateAdded = DateTime.UtcNow,
                    IsActive = true,
                    ProductName = defaultProductName,
                    ProductCode = defaultProductCode
                };

                var extra = new Dictionary<string, string>();
                for (int i = 0; i < headers.Count && i < values.Count; i++)
                {
                    var column = headers[i].Trim();
                    var value = values[i].Trim();

                    bool isWh = false;
                    var lowerCol = column.ToLower().Trim(' ', '_', '-', '"', '\'');
                    var whWords = new[] { "why", "how", "what", "when", "where", "who", "which", "whose", "whom" };
                    if (whWords.Any(w => lowerCol.StartsWith(w)) || column.Contains("?"))
                    {
                        isWh = true;
                        extra[column] = value;
                    }

                    if (ColumnMappings.TryGetValue(column, out var setter))
                        setter(lead, value);
                    else if (!isWh)
                        extra[column] = value;
                }

                lead.ExtraData = extra.Any() ? JsonSerializer.Serialize(extra) : null;
                leads.Add(lead);
            }
            return leads;
        }
        private List<PreScanLead> ParseExcelLeads(IFormFile file, Guid campaignId, Guid companyId, string defaultProductName, string defaultProductCode)
        {
            var leads = new List<PreScanLead>();

            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            using var stream = file.OpenReadStream();
            using var reader = ExcelReaderFactory.CreateReader(stream);
            var result = reader.AsDataSet(new ExcelDataSetConfiguration()
            {
                ConfigureDataTable = (_) => new ExcelDataTableConfiguration()
                {
                    UseHeaderRow = true
                }
            });

            if (result.Tables.Count == 0) return leads;

            var table = result.Tables[0];
            var headers = table.Columns.Cast<DataColumn>()
                .Select(c => c.ColumnName.Trim())
                .ToList();

            foreach (DataRow row in table.Rows)
            {
                var lead = new PreScanLead
                {
                    CampaignId = campaignId,
                    CompanyId = companyId,
                    DateAdded = DateTime.UtcNow,
                    IsActive = true,
                    ProductName = defaultProductName,
                    ProductCode = defaultProductCode
                };

                var extra = new Dictionary<string, string>();

                for (int i = 0; i < headers.Count; i++)
                {
                    var column = headers[i].Trim();
                    var value = row[i]?.ToString().Trim() ?? "";

                    bool isWh = false;
                    var lowerCol = column.ToLower().Trim(' ', '_', '-', '"', '\'');
                    var whWords = new[] { "why", "how", "what", "when", "where", "who", "which", "whose", "whom" };
                    if (whWords.Any(w => lowerCol.StartsWith(w)) || column.Contains("?"))
                    {
                        isWh = true;
                        extra[column] = value;
                    }

                    if (ColumnMappings.TryGetValue(column, out var setter))
                        setter(lead, value);
                    else if (!isWh)
                        extra[column] = value;
                }

                lead.ExtraData = extra.Any()
                    ? JsonSerializer.Serialize(extra)
                    : null;

                leads.Add(lead);
            }

            return leads;
        }
        }
    }
