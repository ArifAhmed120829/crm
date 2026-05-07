using System;
using System.ComponentModel.DataAnnotations;

namespace CRM.Core.Models
{
    public class ProductBantTemplate : BaseMix
    {
        [Required]
        public Guid ProductId { get; set; }
        
        [Required]
        [MaxLength(200)]
        public string Category { get; set; } = string.Empty; // e.g., "Budget", "Authority"
        
        [Required]
        [MaxLength(200)]
        public string SubCategory { get; set; } = string.Empty; // e.g., "B1", "B2"
        
        public int SortOrder { get; set; }
        
        public virtual Product? Product { get; set; }
    }
}
