using System;
using System.Collections.Generic;

namespace CRM.Core.Models
{
    public class ActivityTemplateItem : BaseMix
    {
        public Guid ActivityTemplateId { get; set; }
        public virtual ActivityTemplate? ActivityTemplate { get; set; }
        
        public string ItemName { get; set; } = string.Empty; // M1, M2, Budget, When, etc.
        public string? Description { get; set; }
        public int? Serial { get; set; }
        
        public virtual ICollection<ActivityTemplateTag> Tags { get; set; } = new List<ActivityTemplateTag>();
    }
}
