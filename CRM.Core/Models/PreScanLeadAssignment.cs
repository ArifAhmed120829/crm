using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class PreScanLeadAssignment : BaseMix
    {
        public Guid PreScanLeadId { get; set; }
        
        [ForeignKey("PreScanLeadId")]
        public virtual PreScanLead? PreScanLead { get; set; }

        public Guid AssignedToUserId { get; set; }
        
        [ForeignKey("AssignedToUserId")]
        public virtual User? AssignedToUser { get; set; }

        public Guid? AssignedByUserId { get; set; }
        
        [ForeignKey("AssignedByUserId")]
        public virtual User? AssignedByUser { get; set; }

        public DateTime SharedAt { get; set; } = DateTime.UtcNow;
        
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        // public string? Department { get; set; }
    }
}
