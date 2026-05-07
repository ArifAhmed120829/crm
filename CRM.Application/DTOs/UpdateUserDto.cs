using System.ComponentModel.DataAnnotations;

namespace CRM.Application.DTOs
{
    public class UpdateUserDto
    {
        [Required]
        public Guid Id { get; set; }

        [Required]
        public Guid CompanyId { get; set; }

        [Required]
        public string FullName { get; set; }

        [Required]
        [EmailAddress]
        public string ContactEmail { get; set; }

        public string? ContactPhone { get; set; }

        public int? Role { get; set; }

        public Guid? ZoneId { get; set; }

        public Guid? AreaId { get; set; }

        public string? Zone { get; set; }

        public string? Area { get; set; }

        public string? Designation { get; set; }

        public string? Department { get; set; }

        public string? Status { get; set; }

        public string? UserProfilePath { get; set; }
    }
}
