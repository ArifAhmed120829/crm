namespace CRM.Application.DTOs
{
    public class UpdateActivityDto
    {
        public Guid Id { get; set; }
        public string Type { get; set; } = string.Empty;
        public string? Subject { get; set; }
        public string? Description { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public List<Guid>? TagIds { get; set; }
        public bool IsReminderSet { get; set; }
        public DateTime? ReminderTime { get; set; }
        public string? RecurrenceRule { get; set; }
        /// <summary>
        /// Replaces all existing participants for this activity when provided.
        /// Leave null to leave participants unchanged.
        /// </summary>
        public List<Guid>? ParticipantIds { get; set; }
        
        // Contact Person from Client Company
        public Guid? ContactPersonId { get; set; }
        public string? ContactPersonName { get; set; }
    }
}
