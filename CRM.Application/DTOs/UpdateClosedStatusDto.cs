namespace CRM.Application.DTOs
{
    public class UpdateClosedStatusDto
    {
        public Guid LeadId { get; set; }
        public string Status { get; set; } = string.Empty; // "Win" or "Lose"
        public string? Description { get; set; }
    }
}
