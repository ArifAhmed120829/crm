using System;

namespace CRM.Application.DTOs
{
    public class AssignCampaignDto
    {
        public Guid CampaignId { get; set; }
        public Guid AssignedToUserId { get; set; }
    }
}
