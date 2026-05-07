using System;
using System.ComponentModel.DataAnnotations;

namespace CRM.Core.Models
{
    public class ProductWhyQuestionTemplate : BaseMix
    {
        [Required]
        public Guid ProductId { get; set; }
        
        [Required]
        [MaxLength(200)]
        public string Category { get; set; } = string.Empty; // e.g., "Budget", "When"
        
        [Required]
        [MaxLength(200)]
        public string SubCategory { get; set; } = string.Empty; // e.g., "W1", "W2"
        
        public int SortOrder { get; set; }
        
        public virtual Product? Product { get; set; }
    }
}
