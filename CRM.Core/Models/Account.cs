using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class Account : BaseMix
    {
        public string? AccountNumber { get; set; }
        
        public Guid? ProductId { get; set; }
        public string? ProductName { get; set; }
        public string? ProductCode { get; set; }

        public Guid? ClientCompanyId { get; set; }
        
        public Guid? DealId { get; set; }
        
        public Guid? LeadId { get; set; }

        public string? AccountName { get; set; }

        public string? Email { get; set; }

        public string? PhoneNumber { get; set; }

        public string? Status { get; set; }

        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }

        public virtual Product? Product { get; set; }
        public virtual ClientCompany? ClientCompany { get; set; }
        public virtual Deal? Deal { get; set; }

        public Lead? Lead { get; set; }
    }
}
