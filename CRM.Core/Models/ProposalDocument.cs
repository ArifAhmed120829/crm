using System;
using System.ComponentModel.DataAnnotations;

namespace CRM.Core.Models
{
    public class ProposalDocument : BaseMix
    {
        [Required]
        public Guid LeadId { get; set; }
        
        public string? DocumentId { get; set; }  // User-entered ID/Reference for the document
        
        public string? DocumentPath { get; set; }
        
        public string? OriginalFileName { get; set; }
        
        public DateTime? UploadedDate { get; set; }
        
        // Navigation property
        public virtual Lead? Lead { get; set; }
    }
}
