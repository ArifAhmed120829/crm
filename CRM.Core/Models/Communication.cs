using System;

namespace CRM.Core.Models
{
    public class Communication : BaseMix
    {
        public string Name { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
