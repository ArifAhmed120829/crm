using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace CRM.Core.Models
{
    public class Variable : BaseMix
    {
        public string? Type { get; set; }
        
        public string? Value { get; set; }
    }
}


