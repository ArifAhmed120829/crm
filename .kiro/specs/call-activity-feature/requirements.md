# Requirements Document

## Introduction

This document specifies the requirements for adding a Call activity type to the CRM system. The Call activity will function similarly to the existing Meeting activity, allowing users to track phone call interactions with leads. Call activities will support scheduling, participant assignment, tagging, reminders, recurrence, and commenting capabilities, and will be displayed in the Pipeline timeline view alongside other activity types.

## Glossary

- **Call_Activity**: A record representing a phone call interaction with a lead, including subject, date/time, description, participants, tags, reminders, and recurrence settings
- **Activity_Timeline**: The chronological display of all activities (Meetings, Tasks, Locations, Emails, Calls) in the Pipeline view
- **Pipeline_View**: The main lead management interface (Pipeline.cshtml) that displays lead details and associated activities
- **Call_View**: The modal form (Call.cshtml) for creating and editing Call activities
- **Communications_View**: The interface (Communications.cshtml) that lists all communication types available for selection
- **Activity_Operations**: Standard operations available for activities including Create, Edit, Delete, Copy, Mark Complete, and Add Comments
- **BaseMix**: The abstract base class that all activity models inherit from, providing common properties like Id, CompanyId, Serial, timestamps, and soft delete functionality
- **CRM_System**: The ASP.NET Core MVC application with Entity Framework for customer relationship management

## Requirements

### Requirement 1: Call Activity Data Model

**User Story:** As a developer, I want a Call activity data model, so that call information can be stored in the database with the same structure as Meeting activities.

#### Acceptance Criteria

1. THE Call_Activity model SHALL inherit from BaseMix
2. THE Call_Activity model SHALL include a LeadId property of type Guid
3. THE Call_Activity model SHALL include a CallDate property of type DateTime
4. THE Call_Activity model SHALL include a Subject property of type string (nullable)
5. THE Call_Activity model SHALL include a Comments property of type string (nullable)
6. THE Call_Activity model SHALL include a Tags property as ICollection<Tag> (nullable)
7. THE Call_Activity model SHALL include a RecurrenceRule property of type string (nullable)
8. THE Call_Activity model SHALL include a StageName property of type string (nullable)
9. THE Call_Activity model SHALL include an IsReminderSet property of type bool
10. THE Call_Activity model SHALL include a ReminderTime property of type DateTime (nullable)

### Requirement 2: Call Activity View Creation

**User Story:** As a user, I want a dedicated view for creating and editing call activities, so that I can record phone call interactions with leads.

#### Acceptance Criteria

1. THE CRM_System SHALL provide a Call.cshtml view in the Views/Lead directory
2. THE Call_View SHALL display a form with fields for Subject, Comments, Assign To (participants), With (tags), Call Date, Reminder, and Recurrence
3. THE Call_View SHALL use the same visual design and styling as Meeting.cshtml
4. THE Call_View SHALL display "Call" as the activity type label with a phone icon
5. THE Call_View SHALL include Save, Save & New, and Cancel buttons
6. THE Call_View SHALL include minimize and close controls in the header
7. THE Call_View SHALL include a view edit history button that calls showActivityHistory with activity type 'Call'

### Requirement 3: Call Activity Controller Endpoints

**User Story:** As a developer, I want controller endpoints for Call activities, so that the frontend can create, read, update, and delete call records.

#### Acceptance Criteria

1. THE LeadController SHALL provide a Call action method that returns the Call.cshtml partial view
2. THE LeadController SHALL provide a SaveCall action method that accepts POST requests with call data
3. WHEN SaveCall receives valid call data, THE LeadController SHALL persist the Call_Activity to the database
4. WHEN SaveCall receives a SaveAndNew parameter set to true, THE LeadController SHALL return the Call.cshtml view after saving
5. WHEN SaveCall receives a SaveAndNew parameter set to false, THE LeadController SHALL redirect to the Pipeline view after saving
6. THE LeadController SHALL provide an EditCall action method that retrieves an existing Call_Activity by Id
7. THE LeadController SHALL provide a DeleteCall action method that soft-deletes a Call_Activity by setting IsDeleted to true
8. THE Call action method SHALL be decorated with RoleAuthorize attribute for roles: Admin, CMO, CSO, SDR

### Requirement 4: Database Integration

**User Story:** As a developer, I want Call activities integrated into the database schema, so that call data persists correctly with Entity Framework.

#### Acceptance Criteria

1. THE AppDbContext SHALL include a DbSet<Call> property named Calls
2. WHEN a Call_Activity is created, THE CRM_System SHALL generate a new Guid for the Id property
3. WHEN a Call_Activity is created, THE CRM_System SHALL set DateAdded to the current UTC timestamp
4. WHEN a Call_Activity is updated, THE CRM_System SHALL set DateUpdated to the current UTC timestamp
5. WHEN a Call_Activity is deleted, THE CRM_System SHALL set IsDeleted to true and DateDeleted to the current UTC timestamp
6. THE CRM_System SHALL support querying Call activities by LeadId
7. THE CRM_System SHALL support eager loading of Tags navigation property for Call activities

### Requirement 5: Communications View Integration

**User Story:** As a user, I want Call to appear as a communication type option, so that I can select it when creating new communications.

#### Acceptance Criteria

1. THE Communications_View SHALL display Call as a selectable communication type option
2. WHEN the Call option is clicked in Communications_View, THE CRM_System SHALL open the Call_View modal
3. THE Call option SHALL display a phone icon consistent with the visual design of other communication types
4. THE Call option SHALL be positioned alongside other communication types (Meeting, Email, Task, Location)

### Requirement 6: Pipeline Timeline Display

**User Story:** As a user, I want Call activities displayed in the Pipeline timeline, so that I can see all phone call interactions with a lead in chronological order.

#### Acceptance Criteria

1. THE Pipeline_View SHALL display Call activities in the Activity_Timeline
2. THE Pipeline_View SHALL display Call activities with a phone icon to distinguish them from other activity types
3. THE Pipeline_View SHALL display Call activities with the same visual styling as Meeting activities
4. THE Pipeline_View SHALL display Call activities in chronological order based on CallDate
5. THE Pipeline_View SHALL display the Call subject, date/time, comments, tags, and participants in the timeline entry
6. WHEN a Call activity has a reminder set, THE Pipeline_View SHALL display a reminder indicator icon
7. WHEN a Call activity has recurrence, THE Pipeline_View SHALL display a recurrence indicator icon

### Requirement 7: Call Activity Operations

**User Story:** As a user, I want to perform standard operations on Call activities, so that I can manage call records effectively.

#### Acceptance Criteria

1. WHEN a user clicks Edit on a Call activity in the Pipeline_View, THE CRM_System SHALL open the Call_View with the existing call data pre-populated
2. WHEN a user clicks Delete on a Call activity, THE CRM_System SHALL prompt for confirmation then soft-delete the record
3. WHEN a user clicks Copy on a Call activity, THE CRM_System SHALL create a new Call_Activity with the same data except Id and timestamps
4. WHEN a user clicks Mark Complete on a Call activity, THE CRM_System SHALL update the activity status to completed
5. WHEN a user clicks Add Comment on a Call activity, THE CRM_System SHALL allow adding a comment to the activity
6. THE CRM_System SHALL support all Activity_Operations for Call activities that are currently supported for Meeting activities

### Requirement 8: Call Activity Participants

**User Story:** As a user, I want to assign participants to Call activities, so that I can track who was involved in the phone call.

#### Acceptance Criteria

1. THE Call_View SHALL provide a multi-select participant picker that displays company employees
2. WHEN a user searches for participants, THE CRM_System SHALL filter the employee list based on the search term
3. WHEN a user selects a participant, THE CRM_System SHALL display the participant as a pill in the Assign To field
4. WHEN a user removes a participant pill, THE CRM_System SHALL remove that participant from the call
5. WHEN a Call_Activity is saved, THE CRM_System SHALL persist the participant associations to the database
6. THE Pipeline_View SHALL display participant names for Call activities in the timeline

### Requirement 9: Call Activity Tags

**User Story:** As a user, I want to add tags to Call activities, so that I can categorize and filter calls by topic or context.

#### Acceptance Criteria

1. THE Call_View SHALL provide a tag picker that displays available tags for the company
2. WHEN a user searches for tags, THE CRM_System SHALL filter the tag list based on the search term
3. WHEN a user selects a tag, THE CRM_System SHALL display the tag as a colored pill in the With field
4. WHEN a user removes a tag pill, THE CRM_System SHALL remove that tag from the call
5. WHEN a Call_Activity is saved, THE CRM_System SHALL persist the tag associations to the database
6. THE Pipeline_View SHALL display tags for Call activities in the timeline with appropriate color coding

### Requirement 10: Call Activity Reminders

**User Story:** As a user, I want to set reminders for Call activities, so that I receive notifications before scheduled calls.

#### Acceptance Criteria

1. THE Call_View SHALL provide a reminder toggle switch
2. WHEN the reminder toggle is enabled, THE Call_View SHALL display a date/time picker for selecting the reminder time
3. WHEN the reminder toggle is disabled, THE Call_View SHALL hide the reminder time picker
4. WHEN a Call_Activity is saved with a reminder, THE CRM_System SHALL store IsReminderSet as true and ReminderTime with the selected timestamp
5. THE CRM_System SHALL trigger reminder notifications at the specified ReminderTime for Call activities
6. THE reminder time picker SHALL use flatpickr with date and time selection enabled

### Requirement 11: Call Activity Recurrence

**User Story:** As a user, I want to set recurrence patterns for Call activities, so that I can schedule recurring phone calls automatically.

#### Acceptance Criteria

1. THE Call_View SHALL provide a recurrence icon button that opens a recurrence configuration modal
2. WHEN a user configures recurrence, THE CRM_System SHALL store the recurrence pattern in the RecurrenceRule property
3. THE CRM_System SHALL support daily, weekly, monthly, and custom recurrence patterns for Call activities
4. WHEN a recurring Call_Activity is saved, THE CRM_System SHALL generate future call instances based on the recurrence rule
5. THE Pipeline_View SHALL display a recurrence indicator icon for Call activities with recurrence configured

### Requirement 12: Call Activity Date/Time Selection

**User Story:** As a user, I want to select the date and time for Call activities, so that I can schedule calls accurately.

#### Acceptance Criteria

1. THE Call_View SHALL provide a date picker for selecting the call date
2. THE date picker SHALL use flatpickr with date format 'Y-m-d' and display format 'd M Y'
3. THE date picker SHALL default to the current date
4. THE date picker SHALL prevent selection of dates before today
5. WHEN a date is selected, THE CRM_System SHALL store the value in the CallDate property in UTC format
6. THE date picker SHALL display a calendar icon on the right side of the input field

### Requirement 13: Call Activity History Tracking

**User Story:** As a user, I want to view the edit history of Call activities, so that I can track changes made to call records over time.

#### Acceptance Criteria

1. WHEN a Call_Activity is created, THE CRM_System SHALL record the creation event in the activity history
2. WHEN a Call_Activity is updated, THE CRM_System SHALL record the update event with changed fields in the activity history
3. WHEN a user clicks the history icon in the Call_View, THE CRM_System SHALL display the activity history modal for that Call_Activity
4. THE activity history SHALL display the timestamp, user, and changes for each edit event
5. THE ActivityHistoryService SHALL support Call activities with activity type identifier 'Call'

### Requirement 14: Call Activity Form Validation

**User Story:** As a user, I want form validation on Call activities, so that I cannot save incomplete or invalid call records.

#### Acceptance Criteria

1. THE Call_View SHALL require the Subject field to be non-empty
2. THE Call_View SHALL require the CallDate field to be selected
3. WHEN a user attempts to save with missing required fields, THE CRM_System SHALL display validation error messages
4. WHEN a user attempts to save with invalid data, THE CRM_System SHALL prevent form submission and highlight the invalid fields
5. THE Call_View SHALL validate that ReminderTime is set when IsReminderSet is true

### Requirement 15: Call Activity Authorization

**User Story:** As a system administrator, I want Call activity operations restricted by user role, so that only authorized users can create and manage calls.

#### Acceptance Criteria

1. THE CRM_System SHALL restrict Call activity creation to users with roles: Admin, CMO, CSO, SDR
2. THE CRM_System SHALL restrict Call activity editing to users with roles: Admin, CMO, CSO, SDR
3. THE CRM_System SHALL restrict Call activity deletion to users with roles: Admin, CMO, CSO, SDR
4. WHEN an unauthorized user attempts to access Call activity endpoints, THE CRM_System SHALL return an authorization error
5. THE RoleAuthorize attribute SHALL be applied to all Call activity controller actions
