using System;
using System.ComponentModel.DataAnnotations;

namespace CRM.Core.Models
{
    public class ProductMeddicTemplate : BaseMix
    {
        [Required]
        public Guid ProductId { get; set; }
        
        [Required]
        [MaxLength(200)]
        public string Category { get; set; } = string.Empty; // e.g., "Metrics", "Economic Buyer"
        
        [Required]
        [MaxLength(200)]
        public string SubCategory { get; set; } = string.Empty; // e.g., "M1", "M2"
        
        public int SortOrder { get; set; }
        
        public virtual Product? Product { get; set; }
    }
}
