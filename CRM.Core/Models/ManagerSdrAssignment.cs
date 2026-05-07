using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class ManagerSdrAssignment
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public Guid ManagerUserId { get; set; }

        public Guid SdrUserId { get; set; }

        public Guid CompanyId { get; set; }

        public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey("ManagerUserId")]
        public virtual User Manager { get; set; } = null!;

        [ForeignKey("SdrUserId")]
        public virtual User Sdr { get; set; } = null!;

        [ForeignKey("CompanyId")]
        public virtual Company Company { get; set; } = null!;
    }
}
