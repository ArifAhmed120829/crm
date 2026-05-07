using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class Designation : BaseMix
    {
        public Guid DepartmentId { get; set; }

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public Department? Department { get; set; }

        // Override CompanyId to make it nullable — Designation is scoped to Department, not Company directly
        public new Guid? CompanyId { get; set; }

        [NotMapped]
        public new Company? Company { get; set; }
    }
}
