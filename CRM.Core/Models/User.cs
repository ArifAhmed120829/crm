using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    public class User : BaseMix
    {
        public string? FullName { get; set; }

        public UserRole? Role { get; set; }

        public Guid? ZoneId { get; set; }

        public Guid? AreaId { get; set; }

        // Legacy string fields - kept for backward compatibility
        public string? Zone { get; set; }

        public string? Area { get; set; }

        public string? Designation { get; set; }

        public string? Department { get; set; }

        public string? ContactPhone { get; set; }

        public string? ContactEmail { get; set; }

        public string? Status { get; set; }

        public string? UserProfilePath { get; set; }

        // Authentication fields
        public string? PasswordHash { get; set; }
        
        public DateTime? LastLoginDate { get; set; }

        // Navigation properties
        public Zone? ZoneNavigation { get; set; }
        public Area? AreaNavigation { get; set; }
    }
}
