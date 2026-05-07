using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace CRM.Core.Models
{
    public class Location : BaseMix
    {
        public Guid LeadId { get; set; }

        public string? LocationName { get; set; }
        // public string? Address { get; set; }

        public string? Type { get; set; }

        public string? Description { get; set; }

        //start date
        public DateTime? StartDate { get; set; }
        //end date
        public DateTime? EndDate { get; set; }

        public Lead? Lead { get; set;}
        public ICollection<Tag>? Tags { get; set; }

        public string? RecurrenceRule { get; set; }
        public string? StageName{get;set;}

        public bool IsReminderSet { get; set; }
        public DateTime? ReminderTime { get; set; }
        
        // Contact Person from Client Company
        public Guid? ContactPersonId { get; set; }
        public string? ContactPersonName { get; set; }
    }
}


