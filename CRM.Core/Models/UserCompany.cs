using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    /// <summary>
    /// Junction table for many-to-many relationship between Users and Companies
    /// Allows a user to belong to multiple companies with different roles
    /// </summary>
    public class UserCompany
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public Guid UserId { get; set; }

        [Required]
        public Guid CompanyId { get; set; }

        /// <summary>
        /// Role of the user in this specific company
        /// </summary>
        [Required]
        public UserRole Role { get; set; }

        /// <summary>
        /// Indicates if this is the user's default company for login
        /// </summary>
        public bool IsDefault { get; set; } = false;

        public DateTime DateAdded { get; set; } = DateTime.UtcNow;

        public DateTime? DateUpdated { get; set; }

        public bool IsActive { get; set; } = true;

        // Navigation properties
        [ForeignKey("UserId")]
        public virtual User User { get; set; } = null!;

        [ForeignKey("CompanyId")]
        public virtual Company Company { get; set; } = null!;
    }
}
