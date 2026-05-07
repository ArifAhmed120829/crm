namespace CRM.Application.DTOs
{
    public class CommunicationDto
    {
        public Guid Id { get; set; }
        public Guid CompanyId { get; set; }
        public string Name { get; set; }
        public bool IsActive { get; set; }
        public DateTime? DateAdded { get; set; }
    }
}
