using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    public class WhyQuestions : BaseMix
    {
        public Guid? LeadId { get; set; }
        
        public string? Category { get; set; }
        
        public string? SubCategory { get; set; }
        
        public string? Question { get; set; }
        
        public string? Answer { get; set; }
        
        public int? SortOrder { get; set; }
        
        public Lead? Lead { get; set; }
    }
}


