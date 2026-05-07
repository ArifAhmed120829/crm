using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class SystemIssue : BaseMix
    {
        public string Description { get; set; }
        
        public string? ScreenshotPath { get; set; }
        
        public Guid SubmitterId { get; set; }
        
        [ForeignKey("SubmitterId")]
        public virtual User Submitter { get; set; }
        
        public bool IsFixed { get; set; } = false;
        
        public Guid? FixedByUserId { get; set; }
        
        [ForeignKey("FixedByUserId")]
        public virtual User FixedByUser { get; set; }
        
        public DateTime? FixedAt { get; set; }
    }
}
