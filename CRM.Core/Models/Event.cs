using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace CRM.Core.Models
{
    public class Event : BaseMix
    {
        public string? EventName { get; set; }
        public Guid LeadId { get; set; }

        public string? Description { get; set; }
        public string? Subject { get; set; }

        public string? Type { get; set; }

        public DateTime? StartDate { get; set; }
        //end date
        public DateTime? EndDate { get; set; }
    }
}


