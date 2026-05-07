namespace CRM.Application.DTOs
{
    /// <summary>
    /// DTO for company switching request
    /// </summary>
    public class CompanySwitchDto
    {
        public Guid CompanyId { get; set; }
    }

    /// <summary>
    /// DTO for user's company list with roles
    /// </summary>
    public class UserCompanyDto
    {
        public Guid CompanyId { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public string? CompanyLogoPath { get; set; }
        public int Role { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public bool IsDefault { get; set; }
        public bool IsActive { get; set; }
    }

    /// <summary>
    /// DTO for setting default company
    /// </summary>
    public class SetDefaultCompanyDto
    {
        public Guid CompanyId { get; set; }
    }
}
