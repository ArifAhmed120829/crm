using System;
using System.Collections.Generic;

namespace CRM.Application.DTOs
{
    public class CreateActivityTemplateDto
    {
        public string TemplateName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public Guid ProductId { get; set; }
        public Guid CompanyId { get; set; }
        public List<CreateActivityTemplateItemDto> Items { get; set; } = new();
    }

    public class CreateActivityTemplateItemDto
    {
        public string ItemName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int? Serial { get; set; }
        public List<CreateActivityTemplateTagDto> Tags { get; set; } = new();
    }

    public class CreateActivityTemplateTagDto
    {
        public string TagName { get; set; } = string.Empty;
        public string? Color { get; set; }
        public int? Serial { get; set; }
    }
}
