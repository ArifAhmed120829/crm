using System.ComponentModel.DataAnnotations;

namespace CRM.Application.DTOs
{
    public class CreateCommunicationDto
    {
        [Required]
        public Guid CompanyId { get; set; }

        [Required]
        public List<CommunicationItemDto> Items { get; set; } = new List<CommunicationItemDto>();
    }

    public class CommunicationItemDto
    {
        [Required]
        public string Name { get; set; }
        
        public bool IsActive { get; set; } = true;
    }
}
