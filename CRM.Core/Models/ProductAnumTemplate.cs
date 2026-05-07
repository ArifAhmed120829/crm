using System;
using System.ComponentModel.DataAnnotations;

namespace CRM.Core.Models
{
    public class ProductAnumTemplate : BaseMix
    {
        [Required]
        public Guid ProductId { get; set; }
        
        [Required]
        [MaxLength(200)]
        public string Category { get; set; } = string.Empty; // e.g., "Authority", "Need"
        
        [Required]
        [MaxLength(200)]
        public string SubCategory { get; set; } = string.Empty; // e.g., "A1", "A2"
        
        public int SortOrder { get; set; }
        
        public virtual Product? Product { get; set; }
    }
}
