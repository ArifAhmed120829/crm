using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    public class Lead : BaseMix
    {
        public string? LeadNumber { get; set; }
        public string? LandExpandNumber { get; set; }
        
        public Guid? CampaignId { get; set; }
        
        public Campaign? Campaign { get; set; }
        
        public string? CampaignName { get; set; } 

        public Guid? OriginalPreScanId { get; set; }

        public string? ProductLogo { get; set; }           
        public string? CompanyName { get; set; }            
        public string? Employee { get; set; }                 
        public string? OwnerName { get; set; }             
        public string? Designation { get; set; }            
        public string? ProductName { get; set; }            
        public string? ProductCode { get; set; }           
        public string? LeadSource { get; set; }
        public string? Demonstration { get; set; }
        public DateTime? StartDate { get; set; }         
        public DateTime? EndDate { get; set; }             
        public string? Zone { get; set; }
        public Guid? ZoneId { get; set; }
        public string? Area { get; set; }
        public Guid? AreaId { get; set; }
        public string? TopPriority { get; set; }
        public string? ProposalSubmitted { get; set; }
        public string? LeadAssigned { get; set; }
        public Guid? LeadAssignedUserId { get; set; }
        public LeadType? LeadType { get; set; }             
        public LeadStatus? LeadStatus { get; set; }
        public bool? FollowUp { get; set; }               
        public Guid? PipelineId { get; set; }            
        public string? Document { get; set; }
        public string? DocumentOriginalName { get; set; }        
        public bool? IsClosed { get; set; }
        public string? ClosedStatus { get; set; } 
        public string? ClosedDescription { get; set; }
        public DateTime? ClosedDate { get; set; }
        
        // Current pipeline stage (Prospecting, Qualification, Proposal, Negotiation, Closed)
        public int CurrentStage { get; set; } = 0;

        // Tracks when lead entered Negotiation stage, for 15-day auto-rollback
        public DateTime? NegotiationEnteredAt { get; set; }

        // Tracks when the 7-day warning notification was sent & prevents duplicate notifications
        public DateTime? NegotiationWarningNotifiedAt { get; set; }

        // Tracks when lead entered current stage (for stage duration notifications)
        public DateTime? CurrentStageEnteredAt { get; set; }

        // Tracks when stage duration notification was sent (prevents duplicate notifications)
        public DateTime? StageDurationNotifiedAt { get; set; }
      
        public int? ScoringTotal { get; set; }
        public string? ScoringCriteriaIds { get; set; } 
        public string? Query { get; set; }
        public string? SchemeAttendee { get; set; }
        public decimal? Amount { get; set; }
        public decimal? Discount { get; set; }
        public string? SiteVisit { get; set; }          
        public string? ArchitecturalLayoutPlan { get; set; }  
        public string? BOQ { get; set; }                  
        public string? Demo { get; set; }
        
        // Lead Scoring Fields - Manual Checkboxes
        // Firmographic Score (X-axis)
        public bool HasDecisionMakerRole { get; set; } = false; // 20 points
        public bool HasExecutiveRole { get; set; } = false; // 15 points
        public bool HasManagerRole { get; set; } = false; // 5 points
        
        public bool IsLargeCompany { get; set; } = false; // 500+ employees - 15 points
        public bool IsMediumCompany { get; set; } = false; // 51-500 employees - 13 points
        public bool IsSmallCompany { get; set; } = false; // 0-50 employees - 10 points
        
        public int IndustryFitScore { get; set; } = 0; // 0-5 manual input
        public int GeographyScore { get; set; } = 0; // 0-5 manual input
        public bool HasBudgetConfirmed { get; set; } = false; // 5 points
        
        // Behavioral Score (Y-axis)
        public bool HasProductPageVisit { get; set; } = false; // 10 points
        public bool HasPricingPageVisit { get; set; } = false; // 5 points
        public bool HasEmailReply { get; set; } = false; // 7 points
        public bool HasEmailEngagement { get; set; } = false; // 5 points (3+ opens)
        public bool HasDemoAttended { get; set; } = false; // 5 points
        public bool HasIntentSignal { get; set; } = false; // 5 points
        
        // Calculated Scores
        public int FirmographicScore { get; set; } = 0; // Sum of X-axis (max 50)
        public int BehavioralScore { get; set; } = 0; // Sum of Y-axis (max 37)
        public int TotalLeadScore { get; set; } = 0; // FS + BS (max 87)
        
        [StringLength(10)]
        public string LeadScoreBand { get; set; } = "COLD"; // HOT / WARM / COLD
        
        public DateTime? LastScoreCalculatedAt { get; set; }
        
        // Navigation properties
        public virtual Pipeline? Pipeline { get; set; }
        public virtual ICollection<LeadProduct>? LeadProducts { get; set; }
        public virtual ICollection<Meddic>? MeddicQuestions { get; set; }
        public virtual ICollection<WhyQuestions>? WhyQuestions { get; set; }
        public virtual ICollection<ProposalDocument>? ProposalDocuments { get; set; }
    }
}


