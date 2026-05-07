using System;
using System.ComponentModel.DataAnnotations.Schema;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    public class PreScanLead : BaseMix
    {
        
        public Guid CampaignId { get; set; }
        
       
        public Campaign Campaign { get; set; }

        
        public string? CompanyName { get; set; }
        public string? ProductLogo { get; set; }
        public int? Employee { get; set; }         
        public string? OwnerName { get; set; }    
        public string? ProductName { get; set; }            
        public string? ProductCode { get; set; }
        public string? ExtraData { get; set; } 
        
      
        public string? ContactPerson { get; set; } 
        public string? Designation { get; set; }   
        public string? Email { get; set; }         
        public string? Phone { get; set; }         

    
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }

        public string? LeadSource { get; set; }
        public string? Medium { get; set; }       
        public string? Zone { get; set; }
        public string? Area{get; set;}
        public string? Query {get; set;}
        public string? LeadAssigned { get; set; }  
        public Guid? AssignedToUserId { get; set; }
        
        public LeadType? LeadType { get; set; }    
        public string? Demonstration { get; set; }

      
        public string? Document { get; set; }
        public string? DocumentOriginalName { get; set; }

        
        public PreScanLeadStatus Status { get; set; } = PreScanLeadStatus.New;

        public DateTime? LastContactedAt { get; set; }
        public DateTime? NextFollowUpAt { get; set; }
        public int FollowUpCount { get; set; } = 0;
        public string? Remarks { get; set; }

        
        public bool IsConverted { get; set; } = false;
        public Guid? ConvertedLeadId { get; set; }
        
       
        public virtual Lead? ConvertedLead { get; set; }
        public virtual User? AssignedUser { get; set; }
    }
}