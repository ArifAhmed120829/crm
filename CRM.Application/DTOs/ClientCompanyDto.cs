using CRM.Core.Enums;

namespace CRM.Application.DTOs
{
    public class ClientCompanyDto
    {
        public Guid Id { get; set; }
        public Guid? CompanyId { get; set; }
        public string? CompName { get; set; }
        public string? LogoPath { get; set; }
        public string? OwnerName { get; set; }
        public string? AccountName { get; set; }
        public string? PhoneNumber { get; set; }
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
        
        // Return as string (JSON array) to support multiple types
        public string? CompType { get; set; }
        
        public DateTime? DateAdded { get; set; }
        public DateTime? DateUpdated { get; set; }
        public bool IsActive { get; set; }
        public string? CreatedByUserId { get; set; }
    }
}
