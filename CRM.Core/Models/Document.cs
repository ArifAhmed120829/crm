using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{
    public class Document : BaseMix
    {
        public Guid? ProductId { get; set; }

        public string? DocumentCode { get; set; }

        public string? Title { get; set; }

        public string? Link { get; set; }

        // Navigation property
        public virtual Product? Product { get; set; }
    }
}
