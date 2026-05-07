using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class Zone : BaseMix
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Code { get; set; }

        public ICollection<Area> Areas { get; set; } = new List<Area>();

        // Override CompanyId to make it nullable for global entities
        public new Guid? CompanyId { get; set; }
        
        // Hide the Company navigation property
        [NotMapped]
        public new Company? Company { get; set; }
    }
}
