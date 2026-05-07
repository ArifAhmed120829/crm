using CRM.Application.DTOs;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace CRM.Application.Services
{
    /// <summary>
    /// Service for tracking and managing activity edit history
    /// </summary>
    public class ActivityHistoryService : IActivityHistoryService
    {
        private readonly AppDbContext _context;
        private static readonly TimeZoneInfo DhakaTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka");

        public ActivityHistoryService(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Detects changes between current activity state and incoming DTO
        /// </summary>
        public async Task<List<FieldChange>> DetectChangesAsync<T>(T current, UpdateActivityDto dto, string activityType) where T : BaseMix
        {
            var changes = new List<FieldChange>();

            switch (activityType.ToLower())
            {
                case "meeting":
                    if (current is Meeting meeting)
                    {
                        await DetectMeetingChanges(meeting, dto, changes);
                    }
                    break;

                case "task":
                    if (current is NewTask task)
                    {
                        await DetectTaskChanges(task, dto, changes);
                    }
                    break;

                case "location":
                    if (current is Location location)
                    {
                        await DetectLocationChanges(location, dto, changes);
                    }
                    break;

                case "call":
                    if (current is Call call)
                    {
                        await DetectCallChanges(call, dto, changes);
                    }
                    break;

                case "email":
                    if (current is EmailActivity email)
                    {
                        DetectEmailChanges(email, dto, changes);
                    }
                    break;
            }

            return changes;
        }

        private async Task DetectMeetingChanges(Meeting meeting, UpdateActivityDto dto, List<FieldChange> changes)
        {
            // Subject (mapped from Comments field)
            if (dto.Subject != null && meeting.Subject != dto.Subject)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "Subject",
                    OldValue = SerializeValue(meeting.Subject, "Subject"),
                    NewValue = SerializeValue(dto.Subject, "Subject")
                });
            }

            // Description (mapped from Comments field)
            if (dto.Description != null && meeting.Comments != dto.Description)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "Description",
                    OldValue = SerializeValue(meeting.Comments, "Description"),
                    NewValue = SerializeValue(dto.Description, "Description")
                });
            }

            // StartDate (mapped from MeetingDate)
            if (dto.StartDate.HasValue && meeting.MeetingDate != dto.StartDate.Value)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "StartDate",
                    OldValue = SerializeValue(meeting.MeetingDate, "StartDate"),
                    NewValue = SerializeValue(dto.StartDate.Value, "StartDate")
                });
            }

            // Tags
            if (dto.TagIds != null)
            {
                var currentTags = meeting.Tags?.Select(t => t.Id).OrderBy(id => id).ToList() ?? new List<Guid>();
                var newTags = dto.TagIds.OrderBy(id => id).ToList();
                
                if (!currentTags.SequenceEqual(newTags))
                {
                    var currentTagNames = meeting.Tags?.Select(t => t.Name).ToList() ?? new List<string>();
                    var newTagNames = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).Select(t => t.Name).ToListAsync();
                    
                    changes.Add(new FieldChange
                    {
                        FieldName = "Tags",
                        OldValue = SerializeValue(currentTagNames, "Tags"),
                        NewValue = SerializeValue(newTagNames, "Tags")
                    });
                }
            }

            // IsReminderSet
            if (meeting.IsReminderSet != dto.IsReminderSet)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "IsReminderSet",
                    OldValue = SerializeValue(meeting.IsReminderSet, "IsReminderSet"),
                    NewValue = SerializeValue(dto.IsReminderSet, "IsReminderSet")
                });
            }

            // ReminderTime
            if (dto.ReminderTime != meeting.ReminderTime)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "ReminderTime",
                    OldValue = SerializeValue(meeting.ReminderTime, "ReminderTime"),
                    NewValue = SerializeValue(dto.ReminderTime, "ReminderTime")
                });
            }

            // RecurrenceRule
            if (dto.RecurrenceRule != null && meeting.RecurrenceRule != dto.RecurrenceRule)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "RecurrenceRule",
                    OldValue = SerializeValue(meeting.RecurrenceRule, "RecurrenceRule"),
                    NewValue = SerializeValue(dto.RecurrenceRule, "RecurrenceRule")
                });
            }
        }

        private async Task DetectTaskChanges(NewTask task, UpdateActivityDto dto, List<FieldChange> changes)
        {
            // Subject
            if (dto.Subject != null && task.Subject != dto.Subject)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "Subject",
                    OldValue = SerializeValue(task.Subject, "Subject"),
                    NewValue = SerializeValue(dto.Subject, "Subject")
                });
            }

            // Description
            if (dto.Description != null && task.Description != dto.Description)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "Description",
                    OldValue = SerializeValue(task.Description, "Description"),
                    NewValue = SerializeValue(dto.Description, "Description")
                });
            }

            // StartDate
            if (dto.StartDate.HasValue && task.StartDate != dto.StartDate.Value)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "StartDate",
                    OldValue = SerializeValue(task.StartDate, "StartDate"),
                    NewValue = SerializeValue(dto.StartDate.Value, "StartDate")
                });
            }

            // EndDate
            if (dto.EndDate.HasValue && task.EndDate != dto.EndDate.Value)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "EndDate",
                    OldValue = SerializeValue(task.EndDate, "EndDate"),
                    NewValue = SerializeValue(dto.EndDate.Value, "EndDate")
                });
            }

            // Tags
            if (dto.TagIds != null)
            {
                var currentTags = task.Tags?.Select(t => t.Id).OrderBy(id => id).ToList() ?? new List<Guid>();
                var newTags = dto.TagIds.OrderBy(id => id).ToList();
                
                if (!currentTags.SequenceEqual(newTags))
                {
                    var currentTagNames = task.Tags?.Select(t => t.Name).ToList() ?? new List<string>();
                    var newTagNames = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).Select(t => t.Name).ToListAsync();
                    
                    changes.Add(new FieldChange
                    {
                        FieldName = "Tags",
                        OldValue = SerializeValue(currentTagNames, "Tags"),
                        NewValue = SerializeValue(newTagNames, "Tags")
                    });
                }
            }

            // IsReminderSet
            if (task.IsReminderSet != dto.IsReminderSet)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "IsReminderSet",
                    OldValue = SerializeValue(task.IsReminderSet, "IsReminderSet"),
                    NewValue = SerializeValue(dto.IsReminderSet, "IsReminderSet")
                });
            }

            // ReminderTime
            if (dto.ReminderTime != task.ReminderTime)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "ReminderTime",
                    OldValue = SerializeValue(task.ReminderTime, "ReminderTime"),
                    NewValue = SerializeValue(dto.ReminderTime, "ReminderTime")
                });
            }

            // RecurrenceRule
            if (dto.RecurrenceRule != null && task.RecurrenceRule != dto.RecurrenceRule)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "RecurrenceRule",
                    OldValue = SerializeValue(task.RecurrenceRule, "RecurrenceRule"),
                    NewValue = SerializeValue(dto.RecurrenceRule, "RecurrenceRule")
                });
            }
        }

        private async Task DetectLocationChanges(Location location, UpdateActivityDto dto, List<FieldChange> changes)
        {
            // Subject (mapped from LocationName)
            if (dto.Subject != null && location.LocationName != dto.Subject)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "Subject",
                    OldValue = SerializeValue(location.LocationName, "Subject"),
                    NewValue = SerializeValue(dto.Subject, "Subject")
                });
            }

            // Description
            if (dto.Description != null && location.Description != dto.Description)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "Description",
                    OldValue = SerializeValue(location.Description, "Description"),
                    NewValue = SerializeValue(dto.Description, "Description")
                });
            }

            // StartDate
            if (dto.StartDate.HasValue && location.StartDate != dto.StartDate.Value)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "StartDate",
                    OldValue = SerializeValue(location.StartDate, "StartDate"),
                    NewValue = SerializeValue(dto.StartDate.Value, "StartDate")
                });
            }

            // EndDate
            if (dto.EndDate.HasValue && location.EndDate != dto.EndDate.Value)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "EndDate",
                    OldValue = SerializeValue(location.EndDate, "EndDate"),
                    NewValue = SerializeValue(dto.EndDate.Value, "EndDate")
                });
            }

            // Tags
            if (dto.TagIds != null)
            {
                var currentTags = location.Tags?.Select(t => t.Id).OrderBy(id => id).ToList() ?? new List<Guid>();
                var newTags = dto.TagIds.OrderBy(id => id).ToList();
                
                if (!currentTags.SequenceEqual(newTags))
                {
                    var currentTagNames = location.Tags?.Select(t => t.Name).ToList() ?? new List<string>();
                    var newTagNames = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).Select(t => t.Name).ToListAsync();
                    
                    changes.Add(new FieldChange
                    {
                        FieldName = "Tags",
                        OldValue = SerializeValue(currentTagNames, "Tags"),
                        NewValue = SerializeValue(newTagNames, "Tags")
                    });
                }
            }

            // IsReminderSet
            if (location.IsReminderSet != dto.IsReminderSet)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "IsReminderSet",
                    OldValue = SerializeValue(location.IsReminderSet, "IsReminderSet"),
                    NewValue = SerializeValue(dto.IsReminderSet, "IsReminderSet")
                });
            }

            // ReminderTime
            if (dto.ReminderTime != location.ReminderTime)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "ReminderTime",
                    OldValue = SerializeValue(location.ReminderTime, "ReminderTime"),
                    NewValue = SerializeValue(dto.ReminderTime, "ReminderTime")
                });
            }

            // RecurrenceRule (Location doesn't have RecurrenceRule based on the model)
            if (dto.RecurrenceRule != null && location.RecurrenceRule != dto.RecurrenceRule)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "RecurrenceRule",
                    OldValue = SerializeValue(location.RecurrenceRule, "RecurrenceRule"),
                    NewValue = SerializeValue(dto.RecurrenceRule, "RecurrenceRule")
                });
            }
        }

        private async Task DetectCallChanges(Call call, UpdateActivityDto dto, List<FieldChange> changes)
        {
            // Subject
            if (dto.Subject != null && call.Subject != dto.Subject)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "Subject",
                    OldValue = SerializeValue(call.Subject, "Subject"),
                    NewValue = SerializeValue(dto.Subject, "Subject")
                });
            }

            // Description (mapped from Comments field)
            if (dto.Description != null && call.Comments != dto.Description)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "Description",
                    OldValue = SerializeValue(call.Comments, "Description"),
                    NewValue = SerializeValue(dto.Description, "Description")
                });
            }

            // StartDate (mapped from CallDate)
            if (dto.StartDate.HasValue && call.CallDate != dto.StartDate.Value)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "StartDate",
                    OldValue = SerializeValue(call.CallDate, "StartDate"),
                    NewValue = SerializeValue(dto.StartDate.Value, "StartDate")
                });
            }

            // Tags
            if (dto.TagIds != null)
            {
                var currentTags = call.Tags?.Select(t => t.Id).OrderBy(id => id).ToList() ?? new List<Guid>();
                var newTags = dto.TagIds.OrderBy(id => id).ToList();
                
                if (!currentTags.SequenceEqual(newTags))
                {
                    var currentTagNames = call.Tags?.Select(t => t.Name).ToList() ?? new List<string>();
                    var newTagNames = await _context.Tags.Where(t => dto.TagIds.Contains(t.Id)).Select(t => t.Name).ToListAsync();
                    
                    changes.Add(new FieldChange
                    {
                        FieldName = "Tags",
                        OldValue = SerializeValue(currentTagNames, "Tags"),
                        NewValue = SerializeValue(newTagNames, "Tags")
                    });
                }
            }

            // IsReminderSet
            if (call.IsReminderSet != dto.IsReminderSet)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "IsReminderSet",
                    OldValue = SerializeValue(call.IsReminderSet, "IsReminderSet"),
                    NewValue = SerializeValue(dto.IsReminderSet, "IsReminderSet")
                });
            }

            // ReminderTime
            if (dto.ReminderTime != call.ReminderTime)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "ReminderTime",
                    OldValue = SerializeValue(call.ReminderTime, "ReminderTime"),
                    NewValue = SerializeValue(dto.ReminderTime, "ReminderTime")
                });
            }
        }

        private void DetectEmailChanges(EmailActivity email, UpdateActivityDto dto, List<FieldChange> changes)
        {
            // Subject
            if (dto.Subject != null && email.Subject != dto.Subject)
            {
                changes.Add(new FieldChange
                {
                    FieldName = "Subject",
                    OldValue = SerializeValue(email.Subject, "Subject"),
                    NewValue = SerializeValue(dto.Subject, "Subject")
                });
            }
        }

        /// <summary>
        /// Serializes a value to comparable string format
        /// </summary>
        public string SerializeValue(object? value, string fieldName)
        {
            if (value == null)
                return string.Empty;

            // Handle different field types
            if (fieldName == "Tags" && value is List<string> tags)
            {
                return JsonSerializer.Serialize(tags);
            }

            if (value is DateTime dateTime)
            {
                return dateTime.ToUniversalTime().ToString("o"); // ISO 8601 format
            }

            if (value is bool boolValue)
            {
                return boolValue.ToString().ToLower();
            }

            return value.ToString() ?? string.Empty;
        }

        /// <summary>
        /// Records history entries for detected changes
        /// </summary>
        public async Task RecordHistoryAsync(Guid activityId, string activityType, List<FieldChange> changes, Guid userId)
        {
            if (!changes.Any())
                return;

            var now = DateTime.UtcNow;

            var historyEntries = changes.Select(change => new ActivityHistory
            {
                ActivityId = activityId,
                ActivityType = activityType,
                FieldName = change.FieldName,
                OldValue = change.OldValue,
                NewValue = change.NewValue,
                ChangedByUserId = userId,
                ChangedAt = now
            }).ToList();

            await _context.ActivityHistories.AddRangeAsync(historyEntries);
            await _context.SaveChangesAsync();
        }

        /// <summary>
        /// Retrieves activity history with formatted values
        /// </summary>
        public async Task<List<ActivityHistoryDto>> GetActivityHistoryAsync(Guid activityId, string activityType)
        {
            // Make the query case-insensitive by comparing lowercase versions
            var history = await _context.ActivityHistories
                .Include(h => h.ChangedByUser)
                .Where(h => h.ActivityId == activityId && h.ActivityType.ToLower() == activityType.ToLower())
                .OrderByDescending(h => h.ChangedAt)
                .ToListAsync();

            return history.Select(h => new ActivityHistoryDto
            {
                Id = h.Id,
                FieldName = h.FieldName,
                OldValue = FormatValueForDisplay(h.OldValue, h.FieldName),
                NewValue = FormatValueForDisplay(h.NewValue, h.FieldName),
                ChangedByUserName = h.ChangedByUser?.FullName ?? "Unknown User",
                ChangedAt = h.ChangedAt,
                FormattedChangedAt = FormatDateTimeForDisplay(h.ChangedAt)
            }).ToList();
        }

        /// <summary>
        /// Formats a value for display based on field type
        /// </summary>
        public string FormatValueForDisplay(string? value, string fieldName)
        {
            if (string.IsNullOrEmpty(value))
                return "(empty)";

            // Handle Tags (JSON array)
            if (fieldName == "Tags")
            {
                try
                {
                    var tags = JsonSerializer.Deserialize<List<string>>(value);
                    return tags != null && tags.Any() ? string.Join(", ", tags) : "(empty)";
                }
                catch
                {
                    return value;
                }
            }

            // Handle DateTime fields
            if (fieldName is "StartDate" or "EndDate" or "ReminderTime")
            {
                if (DateTime.TryParse(value, out var dateTime))
                {
                    return FormatDateTimeForDisplay(dateTime);
                }
            }

            // Handle Boolean fields
            if (fieldName == "IsReminderSet")
            {
                if (bool.TryParse(value, out var boolValue))
                {
                    return boolValue ? "Yes" : "No";
                }
            }

            return value;
        }

        private string FormatDateTimeForDisplay(DateTime dateTime)
        {
            // Ensure the DateTime is treated as UTC
            var utcDateTime = dateTime.Kind == DateTimeKind.Utc 
                ? dateTime 
                : DateTime.SpecifyKind(dateTime, DateTimeKind.Utc);
            
            var dhakaTime = TimeZoneInfo.ConvertTimeFromUtc(utcDateTime, DhakaTimeZone);
            return dhakaTime.ToString("MMM dd, yyyy hh:mm tt");
        }
    }
}
