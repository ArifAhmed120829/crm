using System;

namespace CRM.Core.Models
{
    public class ActivityTemplateTag : BaseMix
    {
        public Guid ActivityTemplateItemId { get; set; }
        public virtual ActivityTemplateItem? ActivityTemplateItem { get; set; }
        
        public string TagName { get; set; } = string.Empty; // Low Budget, Productivity Increase, etc.
        public string? Color { get; set; } // For UI styling
        public int? Serial { get; set; }
    }
}
