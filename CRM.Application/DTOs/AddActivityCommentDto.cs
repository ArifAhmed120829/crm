namespace CRM.Application.DTOs
{
    public class AddActivityCommentDto
    {
        public Guid ActivityId { get; set; }
        public string ActivityType { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? NextAction { get; set; }
        public DateTime? NextActionDate { get; set; }
    }
}
