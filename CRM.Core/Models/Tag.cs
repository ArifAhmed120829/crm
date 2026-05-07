using System;
using System.ComponentModel.DataAnnotations;

namespace CRM.Core.Models
{
    public class Tag : BaseMix
    {
        [Required]
        [StringLength(100)]
        public string Name { get; set; }
    }
}
