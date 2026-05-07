using System.ComponentModel.DataAnnotations;

namespace CRM.Application.DTOs
{
    // What the Tabulator Grid sees
    public class CampaignGridDto
    {
        public Guid? Id { get; set; }
        public string? No { get; set; }
        
        // Display the Name, not the ID
        public string ProductName { get; set; }= string.Empty;
        
        public string CampaignId { get; set; } // Maps to PlatformCampaignId
        public string? CampaignName { get; set; }
        public string? PlatformName { get; set; }
        
        // format the Date object into a string for the grid
        public string? Date { get; set; } 
        
        public string? TotalLeads { get; set; }
        public string? TotalCost { get; set; }
        public string? CostPerLead { get; set; }
        public string? Remarks { get; set; }
        
        // Assign functionality
        public Guid? AssignedToUserId { get; set; }
        public string? AssignedToUserName { get; set; }
    }

    // What the Form sends
    public class SaveCampaignDto
    {
        public Guid? Id { get; set; }

        
        public Guid ProductId { get; set; }

        public string? CampaignId { get; set; }
        public string? CampaignName { get; set; }
        public string? PlatformName { get; set; }

        
        public string? Date { get; set; } 

        public string? TotalLeads { get; set; }
        public string? TotalCost { get; set; }
        public string? CostPerLead { get; set; }
        public string? Remarks { get; set; }
    }
}