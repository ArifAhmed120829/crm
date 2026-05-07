using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class ProductScoringCriteria : BaseMix
    {
        [Required]
        public Guid ProductId { get; set; }
        
        [ForeignKey("ProductId")]
        public virtual Product? Product { get; set; }
        
        [Required]
        [StringLength(200)]
        public string CriteriaName { get; set; } = string.Empty;
        
        [Required]
        public int Score { get; set; }
        
        public int SortOrder { get; set; }
    }
}
