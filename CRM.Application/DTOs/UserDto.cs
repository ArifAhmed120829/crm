namespace CRM.Application.DTOs
{
    public class UserDto
    {
        public Guid Id { get; set; }
        public Guid CompanyId { get; set; }
        public string? CompanyName { get; set; }
        public string? FullName { get; set; }
        public int? Role { get; set; }
        public string? RoleName { get; set; }
        public Guid? ZoneId { get; set; }
        public Guid? AreaId { get; set; }
        public string? Zone { get; set; }
        public string? Area { get; set; }
        public string? Designation { get; set; }
        public string? Department { get; set; }
        public string? ContactPhone { get; set; }
        public string? ContactEmail { get; set; }
        public string? Status { get; set; }
        public string? UserProfilePath { get; set; }
        public DateTime? DateAdded { get; set; }
        
        // Multi-company support
        public int CompanyCount { get; set; }
        public bool IsMultiCompany { get; set; }
    }
}
