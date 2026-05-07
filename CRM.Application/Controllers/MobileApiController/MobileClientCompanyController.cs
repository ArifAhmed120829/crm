using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Security.Claims;
using CRM.DataAccess.Data;
using CRM.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace CRM.Application.Controllers.MobileApi
{
    [ApiController]
    [Route("api/mobile/client-companies")]
    [Produces("application/json")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class MobileClientCompanyController : ControllerBase
    {
        private readonly AppDbContext _context;

        public MobileClientCompanyController(AppDbContext context)
        {
            _context = context;
        }

        private Guid? GetCompanyId() =>
            Guid.TryParse(User.FindFirst("cid")?.Value, out var id) ? id : null;

        private string? GetUserId() => User.FindFirst("uid")?.Value;

        /// <summary>Get all client companies</summary>
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            try
            {
                var companyId = GetCompanyId();
                if (companyId == null) return Unauthorized(new { success = false, message = "Invalid session" });

                var query = _context.ClientCompanies
                    .Where(c => !c.IsDeleted && c.CompanyId == companyId)
                    .AsQueryable();

                if (!string.IsNullOrEmpty(search))
                    query = query.Where(c => c.CompName.Contains(search) || (c.Email != null && c.Email.Contains(search)));

                var total = await query.CountAsync();
                var data = await query
                    .OrderByDescending(c => c.DateAdded)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(c => new
                    {
                        c.Id, c.CompName, c.OwnerName, c.PhoneNumber, c.Email,
                        c.Website, c.Location, c.Zone, c.Area, c.OrganizationSize,
                        c.IsActive, c.DateAdded
                    })
                    .ToListAsync();

                return Ok(new { success = true, total, page, pageSize, data });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get client company by ID</summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            try
            {
                var companyId = GetCompanyId();
                var company = await _context.ClientCompanies
                    .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted && c.CompanyId == companyId);

                if (company == null)
                    return NotFound(new { success = false, message = "Company not found" });

                return Ok(new { success = true, data = company });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Create a new client company</summary>
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] MobileCreateClientCompanyRequest dto)
        {
            try
            {
                var companyId = GetCompanyId();
                if (companyId == null) return Unauthorized(new { success = false, message = "Invalid session" });

                var company = new ClientCompany
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId.Value,
                    CompName = dto.CompName,
                    OwnerName = dto.OwnerName,
                    PhoneNumber = dto.PhoneNumber,
                    Email = dto.Email,
                    Website = dto.Website,
                    Location = dto.Location,
                    Zone = dto.Zone,
                    Area = dto.Area,
                    OrganizationSize = dto.OrganizationSize,
                    FoundedYear = dto.FoundedYear,
                    HowCompWorks = dto.HowCompWorks,
                    MissionVision = dto.MissionVision,
                    CreatedByUserId = GetUserId(),
                    IsActive = true,
                    IsDeleted = false,
                    DateAdded = DateTime.UtcNow,
                    DateUpdated = DateTime.UtcNow
                };

                _context.ClientCompanies.Add(company);
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Company created", data = new { company.Id, company.CompName } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Update a client company</summary>
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] MobileCreateClientCompanyRequest dto)
        {
            try
            {
                var companyId = GetCompanyId();
                var company = await _context.ClientCompanies
                    .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted && c.CompanyId == companyId);

                if (company == null)
                    return NotFound(new { success = false, message = "Company not found" });

                company.CompName = dto.CompName;
                company.OwnerName = dto.OwnerName;
                company.PhoneNumber = dto.PhoneNumber;
                company.Email = dto.Email;
                company.Website = dto.Website;
                company.Location = dto.Location;
                company.Zone = dto.Zone;
                company.Area = dto.Area;
                company.OrganizationSize = dto.OrganizationSize;
                company.FoundedYear = dto.FoundedYear;
                company.HowCompWorks = dto.HowCompWorks;
                company.MissionVision = dto.MissionVision;
                company.DateUpdated = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Company updated" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Delete a client company</summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                var companyId = GetCompanyId();
                var company = await _context.ClientCompanies
                    .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted && c.CompanyId == companyId);

                if (company == null)
                    return NotFound(new { success = false, message = "Company not found" });

                company.IsDeleted = true;
                company.DateUpdated = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Company deleted" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Get personas for a client company</summary>
        [HttpGet("{id}/personas")]
        public async Task<IActionResult> GetPersonas(Guid id)
        {
            try
            {
                var personas = await _context.Personas
                    .Where(p => p.ClientCompanyId == id && !p.IsDeleted)
                    .Select(p => new
                    {
                        p.Id, p.Name, p.Designation, p.Email, p.Phone,
                        p.Location, p.TotalScore, p.Band
                    })
                    .ToListAsync();

                return Ok(new { success = true, data = personas });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>Create a persona for a client company</summary>
        [HttpPost("{id}/personas")]
        public async Task<IActionResult> CreatePersona(Guid id, [FromBody] MobileCreatePersonaRequest dto)
        {
            try
            {
                var companyId = GetCompanyId();
                var clientCompany = await _context.ClientCompanies
                    .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

                if (clientCompany == null)
                    return NotFound(new { success = false, message = "Client company not found" });

                var persona = new Persona
                {
                    Id = Guid.NewGuid(),
                    ClientCompanyId = id,
                    CompanyId = companyId ?? Guid.Empty,
                    Name = dto.Name,
                    Designation = dto.Designation,
                    Email = dto.Email,
                    Phone = dto.Phone,
                    Location = dto.Location,
                    About = dto.About,
                    DateAdded = DateTime.UtcNow
                };

                _context.Personas.Add(persona);
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Persona created", data = new { persona.Id } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }

    public class MobileCreateClientCompanyRequest
    {
        public string CompName { get; set; } = string.Empty;
        public string? OwnerName { get; set; }
        public string? PhoneNumber { get; set; }
        public string? Email { get; set; }
        public string? Website { get; set; }
        public string? Location { get; set; }
        public string? Zone { get; set; }
        public string? Area { get; set; }
        public string? OrganizationSize { get; set; }
        public short? FoundedYear { get; set; }
        public string? HowCompWorks { get; set; }
        public string? MissionVision { get; set; }
    }

    public class MobileCreatePersonaRequest
    {
        public string Name { get; set; } = string.Empty;
        public string? Designation { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? Location { get; set; }
        public string? About { get; set; }
    }
}
