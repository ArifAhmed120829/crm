using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    public class ClientCompany : BaseMix
    {
        public string? CompName { get; set; }

        public string? LogoPath { get; set; }

        public string? OwnerName { get; set; }

        public string? AccountName { get; set; }

        public string? PhoneNumber { get; set; }

        public string? Email { get; set; }

        public string? Website { get; set; }

        public string? Website_Url { get; set; }

        public string? Http_Status { get; set; }
        public string? Url_Selection_Reason { get; set; }

        public short? FoundedYear { get; set; }

        public string? OrganizationSize { get; set; }

        public string? Location { get; set; }

        public string? Zone { get; set; }

        public string? Area { get; set; }

        public string? HowCompWorks { get; set; }

        public string? MissionVision { get; set; }

        [Column(TypeName = "jsonb")]
        public string? CoreValues { get; set; }

        [Column(TypeName = "jsonb")]
        public string? SocialLinks { get; set; }

        [Column(TypeName = "jsonb")]
        public string? CompType { get; set; }

        // Navigation properties
        public virtual ICollection<Persona>? Personas { get; set; }

    }
}
