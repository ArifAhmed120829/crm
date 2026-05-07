namespace CRM.Application.DTOs
{
    public class AssignPreScanLeadDto
    {
        public Guid PreScanLeadId { get; set; }
        public Guid AssignedToUserId { get; set; }
    }
}