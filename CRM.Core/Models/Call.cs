using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace CRM.Core.Models
{
    public class Call : BaseMix
    {
        public Guid LeadId { get; set; }
        
        public DateTime CallDate { get; set; }
        
        public string? Subject { get; set; }
        
        public string? Comments { get; set; }
        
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
