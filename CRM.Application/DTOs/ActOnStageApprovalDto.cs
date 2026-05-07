namespace CRM.Application.DTOs
{
    public class ActOnStageApprovalDto
    {
        public Guid RequestId { get; set; }
        public bool Approve { get; set; }
        public string? Reason { get; set; }
    }
}
