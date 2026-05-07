using System;

namespace CRM.Application.DTOs
{
    /// <summary>
    /// Generic DTO for updating qualification framework subcategory
    /// </summary>
    public class UpdateQualificationSubcategoryDto
    {
        public Guid Id { get; set; }
        public string NewSubCategory { get; set; }
    }
}
