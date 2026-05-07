using System;

namespace CRM.Application.DTOs
{
    /// <summary>
    /// Generic DTO for saving qualification framework answers (Meddic, Bant, Anum, WhyQuestion, SpinSelling)
    /// </summary>
    public class SaveQualificationAnswerDto
    {
        public Guid LeadId { get; set; }
        public string Category { get; set; }
        public string SubCategory { get; set; }
        public string Question { get; set; }
        public string Answer { get; set; }
        public int SortOrder { get; set; }
    }
}
