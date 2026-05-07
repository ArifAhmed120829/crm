using CRM.Core.Enums;

namespace CRM.Application.DTOs
{
    public class UpdateLeadDto
    {
        public Guid Id { get; set; }
        public string? CompanyName { get; set; }
        public string? Employee { get; set; }
        public string? OwnerName { get; set; }
        public string? Designation { get; set; }
        public string? ProductName { get; set; }
        public Guid? ProductId { get; set; }
        public string? ProductCode { get; set; }
        public string? LeadSource { get; set; }
        public string? Demonstration { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string? CampaignName { get; set; }
        public List<string>? ContactPersons { get; set; }
        public List<string>? ContactDesignations { get; set; }
        public List<string>? ContactEmails { get; set; }
        public List<string>? ContactPhones { get; set; }
        public string? Zone { get; set; }
        public Guid? ZoneId { get; set; }
        public string? Area { get; set; }
        public Guid? AreaId { get; set; }
        public string? TopPriority { get; set; }
        public string? ProposalSubmitted { get; set; }
        public string? LeadAssigned { get; set; }
        public LeadType? LeadType { get; set; }
        public LeadStatus? LeadStatus { get; set; }
        public bool? FollowUp { get; set; }
        public string? Query { get; set; }
        public string? SchemeAttendee { get; set; }
        public decimal? Amount { get; set; }
        public string? DateRange { get; set; }
        public Guid? PipelineId { get; set; }
        public IFormFile? ProductLogoFile { get; set; }
        public IFormFile? DocumentFile { get; set; }
        public string? KeepExistingDocument { get; set; }
        public List<IFormFile>? ProposalDocuments { get; set; }
        public List<string>? ProposalDocumentIds { get; set; }
        public List<Guid>? DeletedProposalDocumentIds { get; set; }
        public string? SiteVisit { get; set; }
        public List<IFormFile>? BOQFiles { get; set; }
        public List<IFormFile>? ArchitecturalLayoutPlanFiles { get; set; }
        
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
    }
}
