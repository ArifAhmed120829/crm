using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace CRM.Core.Models
{
    public class Deal : BaseMix
    {
        public string? DealNumber { get; set; }
        
        public string? Stage { get; set; }

        // Product information
        public Guid? ProductId { get; set; }
        public string? ProductName { get; set; }
        public string? ProductCode { get; set; }
        
        public double? Probality { get; set; }

        public string? CampaignName { get; set; }
        public string? LeadSource { get; set; }

        public string? CompName { get; set; }

        public string? OwnerName { get; set; }

        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }

        // Proceed to Account flag - indicates if deal should proceed to account creation
        public bool? ProceedToAccount { get; set; }
        
        // AccountName can be set later when account is actually created
        public string? AccountName { get; set; }

        // Keep for backward compatibility, but ContactPersons collection is preferred
        public string? ContactPersonName { get; set; }
        
        public double? Amount { get; set; }

        public DateTime? DateRange { get; set; }

        public DateTime? ExpireryDate { get; set; }

        public double? ExpectedRevenue { get; set; }

        // Foreign keys
        public Guid? LeadId { get; set; }

        // Navigation properties
        public Pipeline? Pipelines { get; set; }
        public Product? Product { get; set; }
        public Lead? Lead { get; set; }
        public ClientCompany? ClientCompany { get; set; }
        public Account? Account { get; set; }

        public ICollection<ContactPerson> ContactPersons { get; set; } = new List<ContactPerson>();
    }
}
