using System;
using System.Text.Json.Serialization;

namespace CRM.Application.DTOs
{
    public class CopyActivityDto
    {
        [JsonPropertyName("activityId")]
        public Guid ActivityId { get; set; }
        
        [JsonPropertyName("activityType")]
        public string ActivityType { get; set; } = string.Empty;
    }
}
