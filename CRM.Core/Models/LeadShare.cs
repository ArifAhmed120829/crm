using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM.Core.Models
{

    public class LeadShare : BaseMix
    {
        
        public Guid LeadId { get; set; }
        
        [ForeignKey("LeadId")]
        public Lead? Lead { get; set; }
        
       
        public Guid SharedByUserId { get; set; }
        
     
        public Guid SharedWithUserId { get; set; }
        
       
        public string? SharedByUserName { get; set; }
        
      
        public string? SharedWithUserName { get; set; }
        
     
        public DateTime SharedDate { get; set; }
        
  
        public string? Note { get; set; }
    }
}
