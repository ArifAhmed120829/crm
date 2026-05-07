using System;
using System.ComponentModel.DataAnnotations;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    public class ContactPerson
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        
        // Entity ownership fields - defines which entity owns this contact
        [Required]
        public EntityType EntityType { get; set; }
        
        [Required]
        public Guid EntityId { get; set; }
        
        [Required]
        public string? Name { get; set; }
        
        public string? Designation { get; set; }
        
        public string? Email { get; set; }
        
        public string? Phone { get; set; }
        
        public bool IsActive { get; set; } = true;
        
        public bool IsDeleted { get; set; } = false;
        
        public DateTime? DateAdded { get; set; } = DateTime.UtcNow;
        
        public DateTime? DateDeleted { get; set; }
    }
}