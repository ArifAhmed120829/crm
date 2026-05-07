using System;
using System.Collections.Generic;

namespace CRM.Core.Models
{
    public class ActivityTemplate : BaseMix
    {
        public string TemplateName { get; set; } = string.Empty; // Meddic, Why Question, Bant, etc.
        public string? Description { get; set; }
        public Guid ProductId { get; set; }
        public virtual Product? Product { get; set; }
        public Guid CompanyId { get; set; }
        public virtual Company? Company { get; set; }
        public int? Serial { get; set; }
        public bool IsPinned { get; set; }
        
        public virtual ICollection<ActivityTemplateItem> Items { get; set; } = new List<ActivityTemplateItem>();
    }
}
