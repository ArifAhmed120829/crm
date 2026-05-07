using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class CampaignAssignment : BaseMix
    {
        public Guid CampaignId { get; set; }
        
        [ForeignKey("CampaignId")]
        public virtual Campaign? Campaign { get; set; }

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
