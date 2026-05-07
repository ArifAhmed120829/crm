using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace CRM.Core.Models
{
    public class NewTask : BaseMix
    {
        public string? TaskName { get; set; }
        public string? Subject { get; set; }
        public string? Description { get; set; }

        public string? Type { get; set; }
        public Guid LeadId { get; set; }
        public string? Location { get; set; }

        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public ICollection<Tag>? Tags { get; set; }
        public string? RecurrenceRule { get; set; }
        public Lead? Lead { get; set; }

        public string? StageName{get;set;}

        public bool IsReminderSet { get; set; }
        public DateTime? ReminderTime { get; set; }
        
        // Contact Person from Client Company
        public Guid? ContactPersonId { get; set; }
        public string? ContactPersonName { get; set; }
    }
}