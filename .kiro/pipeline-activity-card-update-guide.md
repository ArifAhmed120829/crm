# Pipeline.cshtml Activity Card Update Guide

## Overview
This guide provides the complete code to update activity cards in Pipeline.cshtml to match the improved card-based layout used in the dashboard views.

## Location
File: `CRM.Application/Views/Lead/Pipeline.cshtml`
Starting around line 1330 (where activities are rendered in the timeline)

## Complete Replacement Code

Replace the entire activity rendering section (from `<div class="timeline-item">` to the closing `</div>` of that item) with the following:

```razor
<div class="timeline-item" style="background:#fff; border:1px solid #e5e7eb; border-radius:10px; padding:16px; margin-bottom:16px; box-shadow:0 1px 3px rgba(0,0,0,0.05); transition:all 0.2s;" onmouseover="this.style.boxShadow='0 2px 8px rgba(0,0,0,0.08)'" onmouseout="this.style.boxShadow='0 1px 3px rgba(0,0,0,0.05)'">
@{
    var dhakaZoneForTime = TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka");
    var actDateUtc = DateTime.SpecifyKind((DateTime)activity.Date, DateTimeKind.Utc);
    var actDateDhaka = TimeZoneInfo.ConvertTimeFromUtc(actDateUtc, dhakaZoneForTime);
    
    // Get activity icon
    string activityIcon = activity.Type switch {
        "Meeting" => "bi-calendar-event",
        "Call" => "bi-telephone",
        "Task" => "bi-check-square",
        "Location" => "bi-geo-alt",
        "Email" => "bi-envelope",
        _ => "bi-circle"
    };
}

<div id="activity-@activityId">
    <!-- Header Row: Type + Tags + Action Buttons -->
    <div style="display:flex; align-items:center; justify-content:space-between; margin-bottom:12px; padding-bottom:10px; border-bottom:1px solid #f3f4f6;">
        <div style="display:flex; align-items:center; gap:8px; flex-wrap:wrap;">
            <span style="display:inline-flex; align-items:center; gap:6px; font-size:13px; font-weight:600; color:#111827;">
                <i class="bi @activityIcon" style="font-size:14px;"></i>
                @activity.Type
            </span>
            @{
                string stageName = null;
                IEnumerable<CRM.Core.Models.Tag> headerTags = null;
                if (activity.Type == "Meeting") { var m = (CRM.Core.Models.Meeting)activity.Data; stageName = m.StageName; headerTags = m.Tags; }
                else if (activity.Type == "Call") { var c = (CRM.Core.Models.Call)activity.Data; stageName = c.StageName; headerTags = c.Tags; }
                else if (activity.Type == "Task") { var t = (CRM.Core.Models.NewTask)activity.Data; stageName = t.StageName; headerTags = t.Tags; }
                else if (activity.Type == "Location") { var l = (CRM.Core.Models.Location)activity.Data; stageName = l.StageName; headerTags = l.Tags; }
                else if (activity.Type == "Email") { var e = (CRM.Core.Models.EmailActivity)activity.Data; stageName = e.StageName; }
            }
            @if (headerTags != null)
            {
                @foreach (var tag in headerTags)
                {
                    <span style="display:inline-flex; align-items:center; padding:3px 10px; border-radius:12px; font-size:11px; font-weight:500; background:#f0f9ff; color:#0369a1; border:1px solid #bae6fd;">@tag.Name</span>
                }
            }
            @if (!string.IsNullOrEmpty(stageName))
            {
                <span style="font-size:11px; color:#059669; font-weight:600; background-color:#d1fae5; padding:3px 10px; border-radius:12px; border:1px solid #6ee7b7;">@stageName</span>
            }
        </div>
        <!-- Action Buttons -->
        <div style="display:flex; align-items:center; gap:4px; flex-shrink:0;">
            <button class="btn-activity-complete" title="@(activity.Status == "Done" ? "Mark as Open" : "Mark as Complete")"
                onclick="markActivityComplete('@activityId', '@activity.Type', this); event.stopPropagation();"
                id="done-@activityId"
                data-done="@(activity.Status == "Done" ? "1" : "0")"
                style="border:none; background:#f9fafb; cursor:pointer; padding:6px 10px; border-radius:6px; font-size:13px; display:inline-flex; align-items:center; gap:3px; transition:all 0.15s; border:1px solid #e5e7eb; color:@(activity.Status == "Done" ? "#16a34a" : "#94a3b8");"
                onmouseover="this.style.background='#f1f5f9'; this.style.borderColor='#cbd5e1';"
                onmouseout="this.style.background='#f9fafb'; this.style.borderColor='#e5e7eb';">
                <i class="bi @(activity.Status == "Done" ? "bi-check-circle-fill" : "bi-check-circle")"></i>
            </button>

            @if (!isViewOnly)
            {
            <button class="btn-activity-edit" title="Edit activity"
                onclick="openEditActivityModal('@activityId', '@activity.Type'); event.stopPropagation();"
                style="border:none; background:#f9fafb; cursor:pointer; padding:6px 10px; border-radius:6px; color:#64748b; font-size:13px; transition:all 0.15s; border:1px solid #e5e7eb;"
                onmouseover="this.style.background='#f1f5f9'; this.style.borderColor='#cbd5e1';"
                onmouseout="this.style.background='#f9fafb'; this.style.borderColor='#e5e7eb';">
                <i class="bi bi-pencil-square"></i>
            </button>
            <button class="btn-activity-copy" title="Copy activity"
                onclick="copyActivity('@activityId', '@activity.Type'); event.stopPropagation();"
                style="border:none; background:#f9fafb; cursor:pointer; padding:6px 10px; border-radius:6px; color:#64748b; font-size:13px; transition:all 0.15s; border:1px solid #e5e7eb;"
                onmouseover="this.style.background='#f1f5f9'; this.style.borderColor='#cbd5e1';"
                onmouseout="this.style.background='#f9fafb'; this.style.borderColor='#e5e7eb';">
                <i class="bi bi-files"></i>
            </button>
            }
            @if (canHandleConvo)
            {
                <button class="btn-activity-comment" title="View / add comments"
                    onclick="toggleCommentThread('@activityId', '@activity.Type'); event.stopPropagation();"
                    style="border:none; background:#f9fafb; cursor:pointer; padding:6px 10px; border-radius:6px; color:#64748b; font-size:13px; display:inline-flex; align-items:center; gap:4px; transition:all 0.15s; border:1px solid #e5e7eb;"
                    onmouseover="this.style.background='#f1f5f9'; this.style.borderColor='#cbd5e1';"
                    onmouseout="this.style.background='#f9fafb'; this.style.borderColor='#e5e7eb';">
                    <i class="bi bi-chat-dots"></i>
                    <span id="ccount-@activityId" style="font-size:11px; font-weight:600;">@(cCount > 0 ? cCount.ToString() : "")</span>
                </button>
            }
        </div>
    </div>

    <!-- Activity Content -->
    <div style="position:relative;">
        @if (activity.Type == "Meeting")
        {
            var meeting = activity.Data as CRM.Core.Models.Meeting;
            <!-- Activity Title -->
            <div style="font-size:15px; font-weight:600; color:#111827; margin-bottom:8px; line-height:1.4;">
                @if (!string.IsNullOrEmpty(meeting.ContactPersonName))
                {
                    <text>@meeting.Subject with <span style="color:#0891b2;">@meeting.ContactPersonName</span></text>
                }
                else
                {
                    <text>@meeting.Subject</text>
                }
            </div>
            
            <!-- Description -->
            @if (!string.IsNullOrEmpty(meeting.Comments))
            {
                <div style="font-size:13px; color:#6b7280; margin-bottom:12px; line-height:1.5;">@meeting.Comments</div>
            }
            
            <!-- Metadata Section -->
            <div style="display:flex; flex-direction:column; gap:6px; padding:12px; background:#f9fafb; border-radius:8px; margin-top:12px;">
                @{
                    var activityParticipantsLookup = ViewBag.ActivityParticipants as Dictionary<Guid, List<string>> ?? new Dictionary<Guid, List<string>>();
                    var participants = activityParticipantsLookup.ContainsKey(meeting.Id) ? activityParticipantsLookup[meeting.Id] : new List<string>();
                }
                @if (participants != null && participants.Count > 0)
                {
                    <div style="display:flex; align-items:center; gap:6px;">
                        <i class="bi bi-person" style="font-size:12px; color:#6b7280;"></i>
                        <span style="font-size:12px; color:#374151;">Assigned to: <strong>@string.Join(", ", participants)</strong></span>
                    </div>
                }
                <div style="display:flex; align-items:center; gap:6px;">
                    <i class="bi bi-calendar3" style="font-size:12px; color:#6b7280;"></i>
                    <span style="font-size:12px; color:#374151;">Due: <strong>@meeting.MeetingDate.ToString("dd MMM yyyy")</strong></span>
                </div>
                @if (meeting.IsReminderSet && meeting.ReminderTime.HasValue)
                {
                    <div style="display:flex; align-items:center; gap:6px;">
                        <i class="bi bi-alarm" style="font-size:12px; color:#f59e0b;"></i>
                        <span style="font-size:12px; color:#374151;">Reminder: <strong>@meeting.ReminderTime.Value.ToString("dd MMM yyyy, h:mm tt")</strong></span>
                    </div>
                }
                @if (!string.IsNullOrEmpty(updatedByName))
                {
                    <div style="font-size:11px; color:#9ca3af; margin-top:4px;">
                        <i class="bi bi-pencil" style="font-size:10px;"></i> Last updated by @updatedByName
                    </div>
                }
            </div>
        }
        else if (activity.Type == "Call")
        {
            var call = activity.Data as CRM.Core.Models.Call;
            <!-- Activity Title -->
            <div style="font-size:15px; font-weight:600; color:#111827; margin-bottom:8px; line-height:1.4;">
                @if (!string.IsNullOrEmpty(call.ContactPersonName))
                {
                    <text>@call.Subject with <span style="color:#0891b2;">@call.ContactPersonName</span></text>
                }
                else
                {
                    <text>@call.Subject</text>
                }
            </div>
            
            <!-- Description -->
            @if (!string.IsNullOrEmpty(call.Comments))
            {
                <div style="font-size:13px; color:#6b7280; margin-bottom:12px; line-height:1.5;">@call.Comments</div>
            }
            
            <!-- Metadata Section -->
            <div style="display:flex; flex-direction:column; gap:6px; padding:12px; background:#f9fafb; border-radius:8px; margin-top:12px;">
                @{
                    var activityParticipantsLookup = ViewBag.ActivityParticipants as Dictionary<Guid, List<string>> ?? new Dictionary<Guid, List<string>>();
                    var participants = activityParticipantsLookup.ContainsKey(call.Id) ? activityParticipantsLookup[call.Id] : new List<string>();
                }
                @if (participants != null && participants.Count > 0)
                {
                    <div style="display:flex; align-items:center; gap:6px;">
                        <i class="bi bi-person" style="font-size:12px; color:#6b7280;"></i>
                        <span style="font-size:12px; color:#374151;">Assigned to: <strong>@string.Join(", ", participants)</strong></span>
                    </div>
                }
                <div style="display:flex; align-items:center; gap:6px;">
                    <i class="bi bi-calendar3" style="font-size:12px; color:#6b7280;"></i>
                    <span style="font-size:12px; color:#374151;">Due: <strong>@call.CallDate.ToString("dd MMM yyyy")</strong></span>
                </div>
                @if (call.IsReminderSet && call.ReminderTime.HasValue)
                {
                    <div style="display:flex; align-items:center; gap:6px;">
                        <i class="bi bi-alarm" style="font-size:12px; color:#f59e0b;"></i>
                        <span style="font-size:12px; color:#374151;">Reminder: <strong>@call.ReminderTime.Value.ToString("dd MMM yyyy, h:mm tt")</strong></span>
                    </div>
                }
                @if (!string.IsNullOrEmpty(updatedByName))
                {
                    <div style="font-size:11px; color:#9ca3af; margin-top:4px;">
                        <i class="bi bi-pencil" style="font-size:10px;"></i> Last updated by @updatedByName
                    </div>
                }
            </div>
        }
        else if (activity.Type == "Task")
        {
            var task = activity.Data as CRM.Core.Models.NewTask;
            <!-- Activity Title -->
            <div style="font-size:15px; font-weight:600; color:#111827; margin-bottom:8px; line-height:1.4;">
                @if (!string.IsNullOrEmpty(task.ContactPersonName))
                {
                    <text>@(task.TaskName ?? task.Subject ?? "Task") with <span style="color:#0891b2;">@task.ContactPersonName</span></text>
                }
                else
                {
                    <text>@(task.TaskName ?? task.Subject ?? "Task")</text>
                }
            </div>
            
            <!-- Description -->
            @if (!string.IsNullOrEmpty(task.Description))
            {
                <div style="font-size:13px; color:#6b7280; margin-bottom:12px; line-height:1.5;">@task.Description</div>
            }
            
            <!-- Metadata Section -->
            <div style="display:flex; flex-direction:column; gap:6px; padding:12px; background:#f9fafb; border-radius:8px; margin-top:12px;">
                @{
                    var activityParticipantsLookup = ViewBag.ActivityParticipants as Dictionary<Guid, List<string>> ?? new Dictionary<Guid, List<string>>();
                    var participants = activityParticipantsLookup.ContainsKey(task.Id) ? activityParticipantsLookup[task.Id] : new List<string>();
                }
                @if (participants != null && participants.Count > 0)
                {
                    <div style="display:flex; align-items:center; gap:6px;">
                        <i class="bi bi-person" style="font-size:12px; color:#6b7280;"></i>
                        <span style="font-size:12px; color:#374151;">Assigned to: <strong>@string.Join(", ", participants)</strong></span>
                    </div>
                }
                @if (task.StartDate.HasValue || task.EndDate.HasValue)
                {
                    <div style="display:flex; align-items:center; gap:6px;">
                        <i class="bi bi-calendar3" style="font-size:12px; color:#6b7280;"></i>
                        <span style="font-size:12px; color:#374151;">Due: <strong>@((task.EndDate ?? task.StartDate)?.ToString("dd MMM yyyy") ?? "Not set")</strong></span>
                    </div>
                }
                @if (task.IsReminderSet && task.ReminderTime.HasValue)
                {
                    <div style="display:flex; align-items:center; gap:6px;">
                        <i class="bi bi-alarm" style="font-size:12px; color:#f59e0b;"></i>
                        <span style="font-size:12px; color:#374151;">Reminder: <strong>@task.ReminderTime.Value.ToString("dd MMM yyyy, h:mm tt")</strong></span>
                    </div>
                }
                @if (!string.IsNullOrEmpty(updatedByName))
                {
                    <div style="font-size:11px; color:#9ca3af; margin-top:4px;">
                        <i class="bi bi-pencil" style="font-size:10px;"></i> Last updated by @updatedByName
                    </div>
                }
            </div>
        }
        else if (activity.Type == "Location")
        {
            var location = activity.Data as CRM.Core.Models.Location;
            <!-- Activity Title -->
            <div style="font-size:15px; font-weight:600; color:#111827; margin-bottom:8px; line-height:1.4;">
                @if (!string.IsNullOrEmpty(location.ContactPersonName))
                {
                    <text>@location.LocationName with <span style="color:#0891b2;">@location.ContactPersonName</span></text>
                }
                else
                {
                    <text>@location.LocationName</text>
                }
            </div>
            
            <!-- Description -->
            @if (!string.IsNullOrEmpty(location.Description))
            {
                <div style="font-size:13px; color:#6b7280; margin-bottom:12px; line-height:1.5;">@location.Description</div>
            }
            
            <!-- Metadata Section -->
            <div style="display:flex; flex-direction:column; gap:6px; padding:12px; background:#f9fafb; border-radius:8px; margin-top:12px;">
                @{
                    var activityParticipantsLookup = ViewBag.ActivityParticipants as Dictionary<Guid, List<string>> ?? new Dictionary<Guid, List<string>>();
                    var participants = activityParticipantsLookup.ContainsKey(location.Id) ? activityParticipantsLookup[location.Id] : new List<string>();
                }
                @if (participants != null && participants.Count > 0)
                {
                    <div style="display:flex; align-items:center; gap:6px;">
                        <i class="bi bi-person" style="font-size:12px; color:#6b7280;"></i>
                        <span style="font-size:12px; color:#374151;">Assigned to: <strong>@string.Join(", ", participants)</strong></span>
                    </div>
                }
                @if (location.StartDate.HasValue || location.EndDate.HasValue)
                {
                    <div style="display:flex; align-items:center; gap:6px;">
                        <i class="bi bi-calendar3" style="font-size:12px; color:#6b7280;"></i>
                        <span style="font-size:12px; color:#374151;">Visit: <strong>@((location.EndDate ?? location.StartDate)?.ToString("dd MMM yyyy") ?? "Not set")</strong></span>
                    </div>
                }
                @if (location.IsReminderSet && location.ReminderTime.HasValue)
                {
                    <div style="display:flex; align-items:center; gap:6px;">
                        <i class="bi bi-alarm" style="font-size:12px; color:#f59e0b;"></i>
                        <span style="font-size:12px; color:#374151;">Reminder: <strong>@location.ReminderTime.Value.ToString("dd MMM yyyy, h:mm tt")</strong></span>
                    </div>
                }
                @if (!string.IsNullOrEmpty(updatedByName))
                {
                    <div style="font-size:11px; color:#9ca3af; margin-top:4px;">
                        <i class="bi bi-pencil" style="font-size:10px;"></i> Last updated by @updatedByName
                    </div>
                }
            </div>
        }
        else if (activity.Type == "Email")
        {
            var email = activity.Data as CRM.Core.Models.EmailActivity;
            <!-- Activity Title -->
            <div style="font-size:15px; font-weight:600; color:#111827; margin-bottom:8px; line-height:1.4;">
                Email to @email.Recipients
            </div>
            
            <!-- Subject -->
            <div style="font-size:13px; color:#6b7280; margin-bottom:8px; line-height:1.5;">
                <strong>Subject:</strong> @email.Subject
            </div>
            
            <!-- Body -->
            @if (!string.IsNullOrEmpty(email.BodyHtml))
            {
                <div style="font-size:13px; color:#6b7280; margin-bottom:12px; line-height:1.5; max-height:200px; overflow-y:auto;">
                    @Html.Raw(email.BodyHtml)
                </div>
            }
            
            <!-- Metadata Section -->
            <div style="display:flex; flex-direction:column; gap:6px; padding:12px; background:#f9fafb; border-radius:8px; margin-top:12px;">
                @if (email.DateAdded.HasValue)
                {
                    <div style="display:flex; align-items:center; gap:6px;">
                        <i class="bi bi-calendar3" style="font-size:12px; color:#6b7280;"></i>
                        <span style="font-size:12px; color:#374151;">Sent: <strong>@email.DateAdded.Value.ToString("dd MMM yyyy, h:mm tt")</strong></span>
                    </div>
                }
                @if (!string.IsNullOrEmpty(updatedByName))
                {
                    <div style="font-size:11px; color:#9ca3af; margin-top:4px;">
                        <i class="bi bi-pencil" style="font-size:10px;"></i> Last updated by @updatedByName
                    </div>
                }
            </div>
        }

        @if (canHandleConvo)
        {
            <!-- Inline Comment Thread (collapsed by default) -->
            <div id="thread-@activityId" class="activity-comment-thread" style="display: none; margin: 12px 0 0 0; border-top: 1px solid #e5e7eb; padding-top: 12px;">
                <div id="thread-messages-@activityId" style="max-height: 240px; overflow-y: auto; display: flex; flex-direction: column; gap: 8px; margin-bottom: 10px;">
                    <div class="thread-loading" style="text-align: center; color: #94a3b8; font-size: 12px; padding: 12px 0;">
                        <i class="bi bi-arrow-repeat"></i> Loading...
                    </div>
                </div>
                <div style="display: flex; flex-direction: column; gap: 8px;">
                    <!-- Next Action and Date Row -->
                    <div style="display: flex; gap: 8px;">
                        <div style="flex: 1;">
                            <label style="font-size: 10px; color: #6b7280; font-weight: 600; display: block; margin-bottom: 3px;">
                                Next Action @Html.Raw(User.IsInRole("SDR") ? "<span style='color:#ef4444;'>*</span>" : "")
                            </label>
                            <select id="next-action-@activityId" 
                                style="width: 100%; font-size: 12px; border: 1px solid #d1d5db; border-radius: 6px; padding: 6px 8px; outline: none; background: #f9fafb; color: #111827;"
                                onfocus="this.style.borderColor='#6366f1'; this.style.background='#ffffff';"
                                onblur="this.style.borderColor='#d1d5db'; this.style.background='#f9fafb';">
                                <option value="">Select action...</option>
                                <option value="Task">Task</option>
                                <option value="Meeting">Meeting</option>
                                <option value="Site Visit">Site Visit</option>
                                <option value="Email">Email</option>
                                <option value="Call">Call</option>
                                <option value="Follow-up">Follow-up</option>
                            </select>
                        </div>
                        <div style="flex: 1;">
                            <label style="font-size: 10px; color: #6b7280; font-weight: 600; display: block; margin-bottom: 3px;">
                                Date @Html.Raw(User.IsInRole("SDR") ? "<span style='color:#ef4444;'>*</span>" : "")
                            </label>
                            <input type="text" id="next-action-date-@activityId" readonly
                                placeholder="Select date"
                                style="width: 100%; font-size: 12px; border: 1px solid #d1d5db; border-radius: 6px; padding: 6px 8px; outline: none; background: #f9fafb; color: #111827; cursor: pointer;"
                                onfocus="this.style.borderColor='#6366f1'; this.style.background='#ffffff';"
                                onblur="this.style.borderColor='#d1d5db'; this.style.background='#f9fafb';" />
                        </div>
                    </div>
                    <!-- Message Input Row -->
                    <div style="display: flex; gap: 8px; align-items: flex-end;">
                        <textarea id="thread-input-@activityId" rows="2"
                            placeholder="Type an update or reply..."
                            style="flex: 1; font-size: 12px; border: 1px solid #d1d5db; border-radius: 8px; padding: 7px 10px; resize: none; outline: none; background: #f9fafb; color: #111827; line-height: 1.4;"
                            onfocus="this.style.borderColor='#6366f1'; this.style.background='#ffffff';"
                            onblur="this.style.borderColor='#d1d5db'; this.style.background='#f9fafb';"
                        ></textarea>
                        <button onclick="sendActivityComment('@activityId', '@activity.Type')"
                            style="background: #111827; color: #fff; border: none; border-radius: 8px; padding: 8px 14px; font-size: 12px; font-weight: 600; cursor: pointer; white-space: nowrap; transition: background 0.15s;"
                            onmouseover="this.style.background='#1e293b';" onmouseout="this.style.background='#111827';">
                            Send <i class="bi bi-send-fill" style="font-size: 11px;"></i>
                        </button>
                    </div>
                </div>
            </div>
        }
    </div>
</div>
</div>
```

## Key Changes Summary

1. **Card wrapper**: Added white background, border, rounded corners, padding, and hover shadow effect
2. **Activity icons**: Added icons for each activity type (calendar, phone, checkmark, location, envelope)
3. **Tag colors**: Updated to blue for tags, green for stage badges
4. **Action buttons**: Added background color and borders for better visibility
5. **Contact person**: Highlighted in teal color (#0891b2) in activity titles
6. **Metadata section**: Organized with icons and labels in a gray background box
7. **Removed collapsible**: Content is now always visible (no chevron toggle)
8. **Visual hierarchy**: Clear separation between title (large/bold), description (medium), and metadata (small/gray)

## Testing

After making these changes:
1. Navigate to a lead's pipeline view
2. Verify activity cards have the new card-based layout
3. Check that contact person names appear in teal color
4. Confirm all metadata (assigned to, due date, reminder) displays correctly
5. Test action buttons (complete, edit, copy, comment)
