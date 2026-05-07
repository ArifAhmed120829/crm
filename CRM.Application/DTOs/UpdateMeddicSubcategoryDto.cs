using System;

namespace CRM.Application.DTOs
{
    public class UpdateMeddicSubcategoryDto
    {
        public Guid Id { get; set; }
        public string? NewSubCategory { get; set; }
    }
}
