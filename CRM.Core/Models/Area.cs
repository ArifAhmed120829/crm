using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class Area : BaseMix
    {
        public Guid ZoneId { get; set; }

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Code { get; set; }

        public Zone? Zone { get; set; }

        // Override CompanyId to make it nullable for global entities
        public new Guid? CompanyId { get; set; }
        
        // Hide the Company navigation property
        [NotMapped]
        public new Company? Company { get; set; }
    }
}
