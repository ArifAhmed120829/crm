using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CRM.Core.Enums;

namespace CRM.Core.Models
{
    public class CampaignQuestions : BaseMix
    {
        public Guid CampaignId { get; set; }

        public string Question { get; set; }
    }
}


