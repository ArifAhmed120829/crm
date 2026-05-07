namespace CRM.Application.DTOs
{
    public class LeadScoreDto
    {
        public Guid Id { get; set; }
        public Guid LeadId { get; set; }
        public string? LeadNumber { get; set; }
        public string? CompanyName { get; set; }
        public int FirmographicScore { get; set; }
        public int RawBehavioralScore { get; set; }
        public decimal DecayedBehavioralScore { get; set; }
        public decimal TotalScore { get; set; }
        public string Band { get; set; } = "COLD";
        public DateTime FirstTouchDate { get; set; }
        public DateTime? LastEngagementDate { get; set; }
        public int WeeksSinceLastEngagement { get; set; }
        public decimal? ScoreVelocity { get; set; }
        public DateTime LastCalculatedAt { get; set; }
        
        // Breakdown details
        public FirmographicBreakdownDto? FirmographicBreakdown { get; set; }
        public BehavioralBreakdownDto? BehavioralBreakdown { get; set; }
    }

    public class FirmographicBreakdownDto
    {
        public int RoleScore { get; set; }
        public string? RoleDecisionPower { get; set; }
        public int CompanySizeScore { get; set; }
        public string? CompanySizeCategory { get; set; }
        public int IndustryFitScore { get; set; }
        public string? IndustryCategory { get; set; }
        public int GeographyScore { get; set; }
        public string? GeographyRegion { get; set; }
        public int BudgetScore { get; set; }
        public bool HasBudgetConfirmed { get; set; }
    }

    public class BehavioralBreakdownDto
    {
        public int ProductPageVisits { get; set; }
        public int PricingPageVisits { get; set; }
        public int EmailReplies { get; set; }
        public int EmailEngagements { get; set; }
        public int DemosAttended { get; set; }
        public int IntentSignals { get; set; }
        public List<RecentSignalDto>? RecentSignals { get; set; }
    }

    public class RecentSignalDto
    {
        public string SignalType { get; set; } = string.Empty;
        public int SignalValue { get; set; }
        public DateTime OccurredAt { get; set; }
        public string? Source { get; set; }
    }
}
