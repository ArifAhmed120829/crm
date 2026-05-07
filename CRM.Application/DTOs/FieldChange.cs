namespace CRM.Application.DTOs
{
    /// <summary>
    /// Represents a single field change detected during activity update
    /// </summary>
    public class FieldChange
    {
        public string FieldName { get; set; } = string.Empty;
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
    }
}
