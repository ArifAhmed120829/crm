namespace CRM.Application.DTOs
{
    public class UpdateStageDto
    {
        public Guid LeadId { get; set; }
        public int Stage { get; set; }
    }
}
