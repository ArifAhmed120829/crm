# Requirements Document

## Introduction

This document specifies the requirements for converting four activity forms (Location, NewTask, Email, Meeting) from Bootstrap offcanvas sidebars to Bootstrap modal dialogs. The conversion includes implementing consistent date/time selection using daterangepicker, employee assignment using Select2, and a unified black-themed design system across all forms.

## Glossary

- **Activity_Form**: A user interface component for creating or editing activities (Location, NewTask, Email, or Meeting)
- **Modal_Dialog**: A Bootstrap modal component that displays content in a centered overlay window
- **Offcanvas_Sidebar**: A Bootstrap offcanvas component that slides in from the side of the screen
- **Daterangepicker**: A JavaScript library that provides a date and time range picker with dual calendar display
- **Select2**: A jQuery-based replacement for select boxes with search and multi-select capabilities
- **Pipeline_View**: The main view (Pipeline.cshtml) that contains the activity management interface
- **Activity_Loader**: The JavaScript function (loadActivityForm) responsible for loading activity forms
- **Employee_Assignment**: The feature allowing users to assign one or more employees to an activity
- **Black_Theme**: The design system using black (#000) as the primary color for buttons and active states

## Requirements

### Requirement 1: Convert Offcanvas to Modal Structure

**User Story:** As a user, I want activity forms to open in centered modal dialogs instead of side panels, so that I have a more focused and prominent view of the form content.

#### Acceptance Criteria

1. THE Pipeline_View SHALL replace the offcanvas HTML structure with a Bootstrap modal structure
2. THE Modal_Dialog SHALL be centered on the screen with a semi-transparent backdrop
3. THE Modal_Dialog SHALL have a maximum width of 600px for Location, NewTask, and Meeting forms
4. THE Modal_Dialog SHALL have a maximum width of 700px for the Email form
5. WHEN a user clicks outside the Modal_Dialog, THE Modal_Dialog SHALL close
6. WHEN a user presses the Escape key, THE Modal_Dialog SHALL close
7. THE Modal_Dialog SHALL include a close button (×) in the header

### Requirement 2: Update Activity Loader Function

**User Story:** As a developer, I want the loadActivityForm function to open modals instead of offcanvas, so that the forms display correctly in the new modal structure.

#### Acceptance Criteria

1. THE Activity_Loader SHALL initialize a Bootstrap modal instead of an offcanvas component
2. WHEN an activity type button is clicked, THE Activity_Loader SHALL fetch the form content via AJAX
3. WHEN the form content is loaded, THE Activity_Loader SHALL inject it into the modal body
4. WHEN the form content is loaded, THE Activity_Loader SHALL display the Modal_Dialog using Bootstrap's modal API
5. IF the AJAX request fails, THEN THE Activity_Loader SHALL display an error message to the user
6. THE Activity_Loader SHALL clean up modal state when the modal is closed

### Requirement 3: Implement Daterangepicker for Date/Time Selection

**User Story:** As a user, I want to select start and end dates/times using a single field with dual calendars, so that I can efficiently specify activity time ranges.

#### Acceptance Criteria

1. THE Location_Form SHALL include a daterangepicker input field for date and time selection
2. THE NewTask_Form SHALL include a daterangepicker input field for date and time selection
3. THE Meeting_Form SHALL include a daterangepicker input field for date and time selection
4. WHEN a user clicks the daterangepicker field, THE System SHALL display two side-by-side calendars
5. THE Daterangepicker SHALL support time selection with 24-hour format
6. THE Daterangepicker SHALL use 15-minute increments for time selection
7. THE Daterangepicker SHALL display dates in the format "MMM DD, YYYY hh:mm A"
8. THE Daterangepicker SHALL default to the current time as start date and one hour later as end date
9. WHEN a user selects dates, THE System SHALL store the values in hidden fields in ISO format (YYYY-MM-DDTHH:mm)
10. THE Daterangepicker active dates SHALL use black (#000) background color to match the Black_Theme

### Requirement 4: Implement Employee Multi-Select

**User Story:** As a user, I want to assign multiple employees to activities using a searchable dropdown, so that I can efficiently manage team assignments.

#### Acceptance Criteria

1. THE Location_Form SHALL include a Select2 multi-select dropdown for Employee_Assignment
2. THE NewTask_Form SHALL include a Select2 multi-select dropdown for Employee_Assignment
3. THE Email_Form SHALL include a Select2 multi-select dropdown for recipient selection
4. WHEN the form loads, THE System SHALL fetch the list of users from the /User/GetAllUsers endpoint
5. THE Select2_Dropdown SHALL display user full names for Location and NewTask forms
6. THE Select2_Dropdown SHALL display user full names and email addresses for the Email form
7. THE Select2_Dropdown SHALL allow users to search and filter employees by name
8. THE Select2_Dropdown SHALL allow users to select multiple employees
9. THE Select2_Dropdown SHALL display a placeholder text "Select employees to assign" or "Select recipients"
10. WHEN the form is submitted, THE System SHALL store selected employee IDs as a comma-separated string in a hidden field
11. THE Select2_Dropdown SHALL be properly attached to the modal to prevent z-index issues

### Requirement 5: Update Meeting Form Structure

**User Story:** As a user, I want the Meeting form to have the same modern design and functionality as other activity forms, so that I have a consistent experience across all activity types.

#### Acceptance Criteria

1. THE Meeting_Form SHALL remove all offcanvas-specific references and styling
2. THE Meeting_Form SHALL use the same modal-ready HTML structure as Location and NewTask forms
3. THE Meeting_Form SHALL replace the datetime-local input with a daterangepicker component
4. THE Meeting_Form SHALL include an Employee_Assignment section with Select2 multi-select
5. THE Meeting_Form SHALL include a location input field with a location icon
6. THE Meeting_Form SHALL use the Black_Theme for buttons and styling
7. THE Meeting_Form SHALL have consistent padding, spacing, and typography with other forms

### Requirement 6: Implement Consistent Design System

**User Story:** As a user, I want all activity forms to have a consistent, modern appearance with black-themed buttons, so that the interface feels cohesive and professional.

#### Acceptance Criteria

1. THE Activity_Form SHALL use Inter font family as the primary typeface
2. THE Activity_Form submit buttons SHALL have black (#000) background color
3. THE Activity_Form submit buttons SHALL have white (#fff) text color
4. THE Activity_Form submit buttons SHALL change to #1a1a1a on hover
5. THE Activity_Form input fields SHALL have a border color of #d1d5db
6. WHEN an input field is focused, THE System SHALL change the border color to black (#000)
7. THE Activity_Form SHALL use consistent padding of 24px for the form body
8. THE Activity_Form headers SHALL use 18px font size with 600 font weight
9. THE Activity_Form labels SHALL use 13px font size with 500 font weight
10. THE Activity_Form input fields SHALL use 14px font size
11. THE Activity_Form SHALL use rounded corners (border-radius: 6px to 12px) consistently

### Requirement 7: Implement Icon Integration

**User Story:** As a user, I want to see relevant icons next to form fields, so that I can quickly identify the purpose of each field.

#### Acceptance Criteria

1. THE Location_Form location field SHALL display a geo-alt icon (bi-geo-alt)
2. THE NewTask_Form location field SHALL display a geo-alt icon (bi-geo-alt)
3. THE Meeting_Form location field SHALL display a geo-alt icon (bi-geo-alt)
4. THE Daterangepicker fields SHALL display a calendar-event icon (bi-calendar-event)
5. THE Employee_Assignment sections SHALL display a people-fill icon (bi-people-fill)
6. THE Email_Form recipients section SHALL display a people-fill icon (bi-people-fill)
7. THE Icons SHALL use Bootstrap Icons library
8. THE Icons SHALL have a color of #6b7280 (gray)
9. THE Icons SHALL have a font size of 18px

### Requirement 8: Maintain Form Functionality

**User Story:** As a user, I want all existing form submission functionality to continue working after the modal conversion, so that I can create activities without disruption.

#### Acceptance Criteria

1. THE Location_Form SHALL submit to /Lead/SaveLocation endpoint with POST method
2. THE NewTask_Form SHALL submit to /Lead/SaveNewTask endpoint with POST method
3. THE Email_Form SHALL submit to /Lead/SaveEmail endpoint with POST method
4. THE Meeting_Form SHALL submit to /Lead/SaveMeeting endpoint with POST method
5. THE Activity_Form SHALL include anti-forgery token for security
6. THE Activity_Form SHALL include LeadId as a hidden field
7. THE Activity_Form SHALL include StartDate and EndDate as hidden fields (except Email form)
8. THE Activity_Form SHALL include AssignedEmployees or Recipients as a hidden field
9. WHEN a form is submitted successfully, THE Modal_Dialog SHALL close
10. WHEN a form submission fails, THE System SHALL display an error message without closing the modal

### Requirement 9: Handle Modal State Management

**User Story:** As a developer, I want proper cleanup of modal state and event listeners, so that the application doesn't have memory leaks or duplicate event handlers.

#### Acceptance Criteria

1. WHEN a Modal_Dialog is closed, THE System SHALL clear the modal body content
2. WHEN a Modal_Dialog is closed, THE System SHALL remove any event listeners attached to form elements
3. WHEN a Modal_Dialog is closed, THE System SHALL destroy Select2 instances
4. WHEN a Modal_Dialog is closed, THE System SHALL destroy daterangepicker instances
5. WHEN a Modal_Dialog is closed, THE System SHALL remove any backdrop elements
6. WHEN a Modal_Dialog is closed, THE System SHALL restore body scroll behavior
7. THE System SHALL prevent multiple modals from opening simultaneously

### Requirement 10: Ensure Responsive Design

**User Story:** As a user, I want activity forms to display properly on different screen sizes, so that I can create activities on any device.

#### Acceptance Criteria

1. WHEN the viewport width is less than 768px, THE Modal_Dialog SHALL adjust to 95% of screen width
2. THE Modal_Dialog SHALL maintain proper spacing and readability on mobile devices
3. THE Daterangepicker SHALL stack calendars vertically on small screens
4. THE Form fields SHALL remain fully accessible and usable on touch devices
5. THE Modal_Dialog SHALL not exceed the viewport height and SHALL be scrollable if content overflows

### Requirement 11: Load External Dependencies

**User Story:** As a developer, I want all required CSS and JavaScript libraries to be loaded correctly, so that the forms function properly with all features.

#### Acceptance Criteria

1. THE Activity_Form SHALL load daterangepicker CSS from CDN
2. THE Activity_Form SHALL load Select2 CSS from CDN
3. THE Activity_Form SHALL load Moment.js library before daterangepicker
4. THE Activity_Form SHALL load daterangepicker JavaScript from CDN
5. THE Activity_Form SHALL load Select2 JavaScript from CDN
6. THE System SHALL ensure jQuery is available before initializing Select2
7. THE System SHALL ensure Moment.js is available before initializing daterangepicker
8. IF a CDN resource fails to load, THEN THE System SHALL log an error to the console

### Requirement 12: Preserve Email Form Rich Text Editor

**User Story:** As a user, I want to format email content with bold, italic, underline, and lists, so that I can create professional-looking emails.

#### Acceptance Criteria

1. THE Email_Form SHALL include a contenteditable div for rich text editing
2. THE Email_Form SHALL include a formatting toolbar with bold, italic, underline, and bullet list buttons
3. WHEN a user clicks a formatting button, THE System SHALL apply the formatting to selected text
4. WHEN the email form is submitted, THE System SHALL capture the HTML content from the editor
5. THE System SHALL store the HTML content in a hidden field named BodyHtml
6. THE Rich_Text_Editor SHALL have a minimum height of 250px
7. THE Rich_Text_Editor SHALL have a border and rounded corners matching the design system
