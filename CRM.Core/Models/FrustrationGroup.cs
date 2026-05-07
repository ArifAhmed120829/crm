using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class FrustrationGroup : BaseMix
    {
        public Guid? PersonaId { get; set; }

        public string? Title { get; set; }

        public string? Subtitle { get; set; }

        // Navigation properties
        public virtual Persona? Persona { get; set; }
        public virtual ICollection<FrustrationItem>? FrustrationItems { get; set; }
    }
}
