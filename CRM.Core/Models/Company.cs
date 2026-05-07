using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    public class Company
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string? CompanyName { get; set; }

        public string? CompanyShortName { get; set; }

        public BusinessType? BusinessType { get; set; }

        public string? WebsiteUrl { get; set; }

        public string? Country { get; set; }

        public string? CompanyLogoPath { get; set; }

        public string? CompanyHeaderLogoPath { get; set; }

        public string? CompanySignPath { get; set; }

        public Guid? BaseCompanyId { get; set; }
        [ForeignKey("BaseCompanyId")]
        public virtual Company? BaseCompany { get; set; }

        public string? PrimaryPhone { get; set; }

        public string? SecondaryPhone { get; set; }

        public string? Email { get; set; }

        public string? ContactPersonName { get; set; }

        public string? ContactPersonDesignation { get; set; }

        public string? PrimaryAddress { get; set; }

        public string? SecondaryAddress { get; set; }

        public string? CreatedByUserId { get; set; }

        public string? UpdatedByUserId { get; set; }

        public bool IsDeleted { get; set; } = false;

        public DateTime? DateAdded { get; set; } = DateTime.UtcNow;

        public DateTime? DateDeleted { get; set; }

        public DateTime? DateUpdated { get; set; } = DateTime.UtcNow;

        public bool IsActive { get; set; } = true;

        // Navigation properties
        public virtual ICollection<Product>? Products { get; set; }
        public virtual ICollection<Document>? Documents { get; set; }
        public virtual ICollection<Pipeline>? Pipelines { get; set; }
        public virtual ICollection<User>? Users { get; set; }
    }
}
