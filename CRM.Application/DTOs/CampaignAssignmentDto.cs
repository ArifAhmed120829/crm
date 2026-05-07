namespace CRM.Application.DTOs
{
    public class CampaignAssignmentDto
    {
        public Guid CampaignId { get; set; }
        public List<Guid> AssignedToUserIds { get; set; } = new List<Guid>();
        public string? DateRange { get; set; }
        // public string? Department { get; set; }
    }
}
