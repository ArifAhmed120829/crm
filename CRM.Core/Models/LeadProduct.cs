using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class LeadProduct
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        
        public Guid LeadId { get; set; }
        [ForeignKey("LeadId")]
        public virtual Lead? Lead { get; set; }
        
        public Guid ProductId { get; set; }
        [ForeignKey("ProductId")]
        public virtual Product? Product { get; set; }
        
        public string? ProductName { get; set; }
        public string? ProductCode { get; set; }
        
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
