using CRM.Application.DTOs;
using CRM.Core.Models;
using CRM.DataAccess.Repositories;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CRM.Application.Controllers
{
    public class CommunicationController : Controller
    {
        private readonly ICommunicationRepository _communicationRepository;
        private readonly ILogger<CommunicationController> _logger;

        public CommunicationController(
            ICommunicationRepository communicationRepository,
            ILogger<CommunicationController> logger)
        {
            _communicationRepository = communicationRepository;
            _logger = logger;
        }

        private Guid GetActiveCompanyId(Guid? passedCompanyId = null)
        {
            if (passedCompanyId.HasValue && passedCompanyId.Value != Guid.Empty)
                return passedCompanyId.Value;

            var claim = User.Claims.FirstOrDefault(c => c.Type == "CompanyId")?.Value;
            if (!string.IsNullOrEmpty(claim) && Guid.TryParse(claim, out var companyId))
                return companyId;

            return Guid.Empty;
        }

        public IActionResult Index(Guid? companyId)
        {
            var resolvedCompanyId = GetActiveCompanyId(companyId);
            ViewBag.CompanyId = resolvedCompanyId != Guid.Empty ? resolvedCompanyId : (Guid?)null;
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(Guid? companyId)
        {
            try
            {
                var resolvedCompanyId = GetActiveCompanyId(companyId);

                IEnumerable<Communication> communications;
                if (resolvedCompanyId != Guid.Empty)
                    communications = await _communicationRepository.GetByCompanyIdAsync(resolvedCompanyId);
                else
                    communications = await _communicationRepository.GetAllAsync();

                var communicationDtos = communications.Select(c => new CommunicationDto
                {
                    Id = c.Id,
                    CompanyId = c.CompanyId,
                    Name = c.Name,
                    IsActive = c.IsActive,
                    DateAdded = c.DateAdded
                });

                return Json(new { success = true, data = communicationDtos });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving communications");
                return Json(new { success = false, message = "Failed to retrieve communications" });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetById(Guid id)
        {
            try
            {
                var communication = await _communicationRepository.GetByIdAsync(id);
                if (communication == null)
                {
                    return Json(new { success = false, message = "Communication not found" });
                }

                var communicationDto = new CommunicationDto
                {
                    Id = communication.Id,
                    CompanyId = communication.CompanyId,
                    Name = communication.Name,
                    IsActive = communication.IsActive,
                    DateAdded = communication.DateAdded
                };

                return Json(new { success = true, data = communicationDto });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving communication");
                return Json(new { success = false, message = "Failed to retrieve communication" });
            }
        }

        [HttpPost]
        public async Task<IActionResult> CreateBulk([FromBody] CreateCommunicationDto dto)
        {
            try
            {
                if (!ModelState.IsValid)
                    return Json(new { success = false, message = "Please fill in all required fields" });

                // Resolve companyId — use claim fallback if DTO has empty/missing value
                var resolvedCompanyId = GetActiveCompanyId(dto.CompanyId == Guid.Empty ? null : dto.CompanyId);
                if (resolvedCompanyId == Guid.Empty)
                    return Json(new { success = false, message = "Company ID is required" });

                if (dto.Items == null || !dto.Items.Any())
                    return Json(new { success = false, message = "At least one communication item is required" });

                var createdIds = new List<Guid>();
                foreach (var item in dto.Items)
                {
                    var communication = new Communication
                    {
                        CompanyId = resolvedCompanyId,
                        Name = item.Name,
                        IsActive = item.IsActive
                    };
                    var created = await _communicationRepository.CreateAsync(communication);
                    createdIds.Add(created.Id);
                }

                return Json(new { success = true, message = "Communications created successfully", data = createdIds });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating communications");
                return Json(new { success = false, message = "Failed to create communications" });
            }
        }

        [HttpPut]
        public async Task<IActionResult> Update([FromBody] UpdateCommunicationDto dto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return Json(new { success = false, message = "Please fill in all required fields" });
                }

                var communication = await _communicationRepository.GetByIdAsync(dto.Id);
                if (communication == null)
                {
                    return Json(new { success = false, message = "Communication not found" });
                }

                // Ensure DateAdded is UTC if it exists
                if (communication.DateAdded.HasValue && communication.DateAdded.Value.Kind == DateTimeKind.Unspecified)
                {
                    communication.DateAdded = DateTime.SpecifyKind(communication.DateAdded.Value, DateTimeKind.Utc);
                }

                // Ensure DateDeleted is UTC if it exists
                if (communication.DateDeleted.HasValue && communication.DateDeleted.Value.Kind == DateTimeKind.Unspecified)
                {
                    communication.DateDeleted = DateTime.SpecifyKind(communication.DateDeleted.Value, DateTimeKind.Utc);
                }

                communication.CompanyId = dto.CompanyId;
                communication.Name = dto.Name;
                communication.IsActive = dto.IsActive;
                communication.DateUpdated = DateTime.UtcNow;

                await _communicationRepository.UpdateAsync(communication);
                return Json(new { success = true, message = "Communication updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating communication");
                return Json(new { success = false, message = "Failed to update communication" });
            }
        }

        [HttpDelete]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                var result = await _communicationRepository.DeleteAsync(id);
                if (!result)
                {
                    return Json(new { success = false, message = "Communication not found" });
                }

                return Json(new { success = true, message = "Communication deleted successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting communication");
                return Json(new { success = false, message = "Failed to delete communication" });
            }
        }
    }
}
