using System;
using System.ComponentModel.DataAnnotations;

namespace CRM.Application.DTOs
{
    public class UpdatePipelineDto
    {
        public Guid Id { get; set; }

        [Required(ErrorMessage = "Product is required")]
        public Guid? ProductId { get; set; }

        [Required(ErrorMessage = "Pipeline name is required")]
        [StringLength(100, ErrorMessage = "Pipeline name cannot exceed 100 characters")]
        public string? Name { get; set; }

        public string? Stage { get; set; }
    }
}
