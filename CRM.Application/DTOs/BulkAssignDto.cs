namespace CRM.Application.DTOs
{
    public class BulkAssignDto
    {
        public List<Guid> LeadIds { get; set; }
        public string AssignedToUserId { get; set; }
        public string AssignedToUserName { get; set; }
        public string? Note { get; set; }
    }
}
