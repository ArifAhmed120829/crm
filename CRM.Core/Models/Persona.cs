using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class Persona : BaseMix
    {
        public Guid? ClientCompanyId { get; set; }

        public string? Name { get; set; }

        public string? Designation { get; set; }

        public string? Email { get; set; }

        public string? Phone { get; set; }

        public short? Age { get; set; }

        public string? Location { get; set; }

        public string? FamilyStatus { get; set; }

        public string? Education { get; set; }

        public string? About { get; set; }

        public string? FacebookLink { get; set; }

        public string? TwitterLink { get; set; }

        public string? InstagramLink { get; set; }

        public string? LinkedinLink { get; set; }

        public short? RatingPayment { get; set; }

        public short? RatingBehaviour { get; set; }

        public short? RatingBuyingCapacity { get; set; }

        public short? RatingOpenToIdea { get; set; }

        [Column(TypeName = "jsonb")]
        public string? Goals { get; set; }

        [Column(TypeName = "jsonb")]
        public string? ToolsUses { get; set; }

        [Column(TypeName = "jsonb")]
        public string? Frustrations { get; set; }

        public string? Industry { get; set; }

        // Lead Scoring Fields
        // Firmographic Score (X-axis) - Manual checkboxes
        public bool HasDecisionMakerRole { get; set; } = false; // 20 points
        public bool HasExecutiveRole { get; set; } = false; // 15 points
        public bool HasManagerRole { get; set; } = false; // 5 points
        
        public bool IsLargeCompany { get; set; } = false; // 500+ employees - 15 points
        public bool IsMediumCompany { get; set; } = false; // 51-500 employees - 13 points
        public bool IsSmallCompany { get; set; } = false; // 0-50 employees - 10 points
        
        public int IndustryFitScore { get; set; } = 0; // 0-5 manual input
        public int GeographyScore { get; set; } = 0; // 0-5 manual input
        public bool HasBudgetConfirmed { get; set; } = false; // 5 points
        
        // Behavioral Score (Y-axis) - Manual checkboxes
        public bool HasProductPageVisit { get; set; } = false; // 10 points
        public bool HasPricingPageVisit { get; set; } = false; // 5 points
        public bool HasEmailReply { get; set; } = false; // 7 points
        public bool HasEmailEngagement { get; set; } = false; // 5 points (3+ opens)
        public bool HasDemoAttended { get; set; } = false; // 5 points
        public bool HasIntentSignal { get; set; } = false; // 5 points
        
        // Calculated Scores
        public int FirmographicScore { get; set; } = 0; // Sum of X-axis (max 50)
        public int BehavioralScore { get; set; } = 0; // Sum of Y-axis (max 37)
        public int TotalScore { get; set; } = 0; // FS + BS (max 87)
        
        [StringLength(10)]
        public string Band { get; set; } = "COLD"; // HOT / WARM / COLD
        
        public DateTime? LastScoreCalculatedAt { get; set; }

        // Navigation properties
        public virtual ClientCompany? ClientCompany { get; set; }
        public virtual ICollection<FrustrationGroup>? FrustrationGroups { get; set; }
    }
}
