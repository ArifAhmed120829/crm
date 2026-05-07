using System;
using System.ComponentModel.DataAnnotations;

namespace CRM.Core.Models
{
    public class StageApprovalRequest : BaseMix
    {
        public Guid LeadId { get; set; }
        public virtual Lead? Lead { get; set; }

        public int FromStage { get; set; }
        public int ToStage { get; set; }

        public string? FromStageName { get; set; }
        public string? ToStageName { get; set; }

        // Who requested
        public string? RequestedByUserId { get; set; }
        public string? RequestedByUserName { get; set; }

        // Status: Pending / Approved / Rejected
        public string Status { get; set; } = "Pending";

        // Who acted on it
        public string? ActionedByUserId { get; set; }
        public string? ActionedByUserName { get; set; }
        public DateTime? ActionedAt { get; set; }

        public string? RejectionReason { get; set; }
    }
}
