using System.ComponentModel.DataAnnotations;

namespace CRM.Application.DTOs
{
    public class CreateAccountDto
    {
        [Required]
        public string? CompanyName { get; set; }
        
        public Guid? ProductId { get; set; }
        
        public string? ProductName { get; set; }
        
        public string? ProductCode { get; set; }
        
        public string? PhoneNumber { get; set; }
        
        public string? Email { get; set; }
        
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        
        // Contact person arrays for multiple contacts
        public List<string>? ContactPersons { get; set; }
        public List<string>? ContactDesignations { get; set; }
        public List<string>? ContactEmails { get; set; }
        public List<string>? ContactPhones { get; set; }
    }
}
