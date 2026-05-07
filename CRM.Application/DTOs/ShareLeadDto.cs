namespace CRM.Application.DTOs
{
    public class ShareLeadDto
    {
        public Guid LeadId { get; set; }
        public Guid AssignedToUserId { get; set; }
        public string AssignedToUserName { get; set; }
        public string? Note { get; set; }
    }
}
