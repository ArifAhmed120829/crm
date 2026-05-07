namespace CRM.Application.DTOs
{
    public class LeadDto
    {
        public Guid Id { get; set; }
        public string? No { get; set; }
        public string? Company { get; set; }
        public string? OwnerName { get; set; }
        public string? Date { get; set; }
        public string? ProductCode { get; set; }
        public string? Document { get; set; }
        public string? DocumentOriginalName { get; set; }
        public string? LeadSource { get; set; }
        public string? ProductName { get; set; }
        public string? CampaignName { get; set; }
        public string? Demonstration { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string? LeadType { get; set; }
        public string? LeadStatus { get; set; }
        public string? TemplateName { get; set; }
        public string? PlatformName { get; set; }
        public string? Employee { get; set; }
        public string? ContactPerson { get; set; }
        public string? ContactPersonsData { get; set; } 
        public string? ContactName { get; set; } // Semicolon-separated names for export
        public string? ContactDesignation { get; set; } // Semicolon-separated designations for export
        public string? ContactEmail { get; set; } // Semicolon-separated emails for export
        public string? ContactPhone { get; set; } // Semicolon-separated phones for export
        public string? Location { get; set; }
        public string? Area { get; set; }
        public string? ProposalDocuments { get; set; } // Semicolon-separated document IDs
        public string? ProposalDocumentsData { get; set; } // JSON string for all proposal documents
        public string? TopPriority { get; set; }
        public string? ProposalSubmitted { get; set; }
        public string? LeadAssigned { get; set; }
        public string? CreatedByUserId { get; set; }
        public string? FollowUp { get; set; }
        public string? Query { get; set; }
        public string? SchemeAttendee { get; set; }
        public decimal? Amount { get; set; }
        public bool HasAccount { get; set; } 
        public string? Action { get; set; }
        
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
        public int TotalLeadScore { get; set; }
        public string LeadScoreBand { get; set; } = "COLD";
        public DateTime? LastScoreCalculatedAt { get; set; }
        public int TotalTasks { get; set; }
        public int DaysInStage { get; set; }
        public string? NextAction { get; set; }
        public string? ProductCategory { get; set; }
    }
}
