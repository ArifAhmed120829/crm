using System.ComponentModel.DataAnnotations;

namespace CRM.Application.DTOs
{
    public class UpdateCommunicationDto
    {
        [Required]
        public Guid Id { get; set; }

        [Required]
        public Guid CompanyId { get; set; }

        [Required]
        public required string Name { get; set; }

        public bool IsActive { get; set; }
    }
}
