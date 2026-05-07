namespace CRM.Application.DTOs
{
    public class PersonaDto
    {
        public Guid Id { get; set; }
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
        public string? Goals { get; set; }
        public string? ToolsUses { get; set; }
        public string? Frustrations { get; set; }
        public string? Industry { get; set; }
        
        // Lead Scoring Fields
        public bool HasDecisionMakerRole { get; set; }
        public bool HasExecutiveRole { get; set; }
        public bool HasManagerRole { get; set; }
        public bool IsLargeCompany { get; set; }
        public bool IsMediumCompany { get; set; }
        public bool IsSmallCompany { get; set; }
        public int IndustryFitScore { get; set; }
        public int GeographyScore { get; set; }
        public bool HasBudgetConfirmed { get; set; }
        public bool HasProductPageVisit { get; set; }
        public bool HasPricingPageVisit { get; set; }
        public bool HasEmailReply { get; set; }
        public bool HasEmailEngagement { get; set; }
        public bool HasDemoAttended { get; set; }
        public bool HasIntentSignal { get; set; }
        public int FirmographicScore { get; set; }
        public int BehavioralScore { get; set; }
        public int TotalScore { get; set; }
        public string Band { get; set; } = "COLD";
        public DateTime? LastScoreCalculatedAt { get; set; }
    }
}
