namespace CRM.Application.DTOs
{
    public class CreateDealDto
    {
        public string? CompName { get; set; }
        public Guid? ProductId { get; set; }
        public string? ProductName { get; set; }
        public string? ProductCode { get; set; }
        public string? CampaignName { get; set; }
        public string? LeadSource { get; set; }
        public double? ExpectedRevenue { get; set; }
        public double? Probality { get; set; }
        public double? Amount { get; set; }
        public bool? ProceedToAccount { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        
        // Contact persons arrays
        public List<string>? ContactPersons { get; set; }
        public List<string>? ContactDesignations { get; set; }
        public List<string>? ContactEmails { get; set; }
        public List<string>? ContactPhones { get; set; }
    }
}
