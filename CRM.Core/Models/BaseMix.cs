
using CRM.Core.Models;


namespace CRM.Core.Models
{
        public abstract class BaseMix
        {
            public Guid Id { get; set; } = Guid.NewGuid();


            public Guid CompanyId { get; set; }
            public Company Company { get; set; }
            public int? Serial { get; set; }

            public string? CreatedByUserId { get; set; }

            public string? UpdatedByUserId { get; set; }

            public bool IsDeleted { get; set; } = false;

            public DateTime? DateAdded { get; set; } = DateTime.UtcNow;
            public DateTime? DateDeleted { get; set; }


            public DateTime? DateUpdated { get; set; } = DateTime.UtcNow;

            public bool IsActive { get; set; } = true;

            // Approval workflow: "0" = normal/approved, "PendingApproval" = awaiting admin review, "Rejected" = admin rejected
            public string? ApprovalStatus { get; set; } = "0";

        }
    }