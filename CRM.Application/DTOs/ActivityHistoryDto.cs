namespace CRM.Application.DTOs
{
    /// <summary>
    /// DTO for returning activity history entries to the frontend
    /// </summary>
    public class ActivityHistoryDto
    {
        public Guid Id { get; set; }
        public string FieldName { get; set; } = string.Empty;
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
        public string ChangedByUserName { get; set; } = string.Empty;
        public DateTime ChangedAt { get; set; }
        public string FormattedChangedAt { get; set; } = string.Empty; // Dhaka timezone
    }
}
