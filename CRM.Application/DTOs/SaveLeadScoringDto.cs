using System;

namespace CRM.Application.DTOs
{
    public class SaveLeadScoringDto
    {
        public Guid LeadId { get; set; }
        public int ScoringTotal { get; set; }
        public string? ScoringCriteriaIds { get; set; }
    }
}
