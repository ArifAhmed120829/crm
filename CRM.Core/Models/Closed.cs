using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace CRM.Core.Models
{
    public class Closed : BaseMix
    {

        public string? Subject{ get; set; }

        public string? Description { get; set; }

        public bool IsWin { get; set; }
        
        public Guid? LeadId { get; set; }
    }
}