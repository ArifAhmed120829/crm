using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class ProductSubModule : BaseMix
    {
        [Required]
        public Guid ProductId { get; set; }
        
        [Required]
        [MaxLength(500)]
        public string SubModuleName { get; set; }
        
        [MaxLength(1000)]
        public string? Description { get; set; }
        
        public int? DisplayOrder { get; set; }
        
        public bool IsActive { get; set; } = true;

        // Navigation property
        [ForeignKey("ProductId")]
        public virtual Product Product { get; set; }
    }
}