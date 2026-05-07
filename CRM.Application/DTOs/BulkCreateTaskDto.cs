namespace CRM.Application.DTOs
{
    public class BulkCreateTaskDto
    {
        public List<Guid> LeadIds { get; set; } = new();
        public string? TaskName { get; set; }
        public string? Description { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public List<Guid>? ParticipantIds { get; set; }
        public List<Guid>? TagIds { get; set; }
    }
}
