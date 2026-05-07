namespace CRM.Application.DTOs
{
    public class MarkActivityCompleteDto
    {
        public Guid ActivityId { get; set; }
        public string ActivityType { get; set; } = string.Empty;
    }
}
