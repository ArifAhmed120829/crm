using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class Product : BaseMix
    {
        public string? ProductCode { get; set; }
        
        public string? ProductName { get; set; }
        
        public string? Description { get; set; }
        
        public ProductCategory Category { get; set; } = ProductCategory.Software;
        
        public decimal? Price { get; set; }

        // Company foreign key
        public Guid? CompanyId { get; set; }
        [ForeignKey("CompanyId")]
        public virtual Company? Company { get; set; }

        // Navigation properties
        public virtual ICollection<Document>? Documents { get; set; }
        public virtual ICollection<Pipeline>? Pipelines { get; set; }
        
        // SubModules navigation property
        public virtual ICollection<ProductSubModule>? SubModules { get; set; }
    }
}