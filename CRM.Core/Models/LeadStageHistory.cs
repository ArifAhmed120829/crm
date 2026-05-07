using System;

namespace CRM.Core.Models
{
    public class LeadStageHistory
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid LeadId { get; set; }
        public Guid CompanyId { get; set; }

        public int FromStage { get; set; }
        public int ToStage { get; set; }
        public string? FromStageName { get; set; }
        public string? ToStageName { get; set; }

        public string? ChangedByUserId { get; set; }
        public string? ChangedByUserName { get; set; }

        public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

        // Navigation
        public Lead? Lead { get; set; }
    }
}
