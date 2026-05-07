using CRM.Core.Enums;
using System.ComponentModel.DataAnnotations;

namespace CRM.Application.DTOs
{
    public class UpdateClientCompanyDto
    {
        [Required]
        public Guid Id { get; set; }

        [Required(ErrorMessage = "Company Name is required")]
        public string CompName { get; set; } = string.Empty;

        public Guid? CompanyId { get; set; }
        public string? LogoPath { get; set; }
        public string? OwnerName { get; set; }
        public string? AccountName { get; set; }

        [Phone(ErrorMessage = "Invalid phone number format")]
        public string? PhoneNumber { get; set; }

        [EmailAddress(ErrorMessage = "Invalid email format")]
        public string? Email { get; set; }

        public string? Website { get; set; }
        public string? Website_Url { get; set; }
        public string? Http_Status { get; set; }
        public string? Url_Selection_Reason { get; set; }
        public short? FoundedYear { get; set; }
        public string? OrganizationSize { get; set; }
        public string? Location { get; set; }
        public string? Zone { get; set; }
        public string? Area { get; set; }
        public string? HowCompWorks { get; set; }
        public string? MissionVision { get; set; }
        public string? CoreValues { get; set; }
        public string? SocialLinks { get; set; }
        
        // Store as JSON string to support multiple types
        public string? CompType { get; set; }
    }
}
