using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class FrustrationItem : BaseMix
    {
        public Guid? FrustrationGroupId { get; set; }

        public string? ItemDetails { get; set; }

        // Navigation property
        public virtual FrustrationGroup? FrustrationGroup { get; set; }
    }
}
