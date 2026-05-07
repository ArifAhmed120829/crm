using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    public class Campaign : BaseMix
    {
        public Guid ProductId { get; set; }
        public string? PlatformCampaignId { get; set; }
        public string? CampaignName { get; set; }
        public string? PlatformName { get; set; }
        
        public string? TotalLeads { get; set; } 
        public string? TotalCost { get; set; }
        public string? PerLeadCost { get; set; }
        
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
    
        public string? PosterImg { get; set; }
         // JSON string for dynamic columns
        public string? Description { get; set; }

        // Assign: Single user responsible for this campaign
        public Guid? AssignedToUserId { get; set; }
        
        [ForeignKey("AssignedToUserId")]
        public virtual User? AssignedToUser { get; set; }

        public virtual Product? Product { get; set; } 
        
        // All raw data comes here first
        public ICollection<PreScanLead> PreScanLeads { get; set; }

        // Only converted, actual leads go here
        public ICollection<Lead> Leads { get; set; }
    }
}


