using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace CRM.Core.Models
{
    

public class UserTableFilter
    {
   
        public Guid Id { get; set; }

     
        public Guid UserId { get; set; }
        public virtual User User { get; set; }

        public string TableIdentifier { get; set; }

        public string FilterSettings { get; set; }

        public DateTime DateAdded { get; set; }
        public DateTime DateUpdated { get; set; }
    }
}