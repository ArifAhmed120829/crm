using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class Pipeline : BaseMix
    {
        public Guid? ProductId { get; set; }

        public string? Name { get; set; }

        public string? Stage { get; set; }

        // Stage duration in days before notification (default: 15 days)
        public int StageDurationDays { get; set; } = 15;

        // JSON: maps stage name → array of required field IDs (e.g. {"Contracted":["req_zone","req_area"]})
        public string? StageConditions { get; set; }

        // Navigation property
        public virtual Product? Product { get; set; }
    }
}
