# Implementation Plan: Activity Forms Modal Conversion

## Overview

This implementation plan converts four activity forms (Location, NewTask, Email, Meeting) from Bootstrap offcanvas sidebars to Bootstrap modal dialogs. The conversion includes implementing daterangepicker for date/time selection, Select2 for employee assignment, and a unified black-themed design system.

Three forms (Location, NewTask, Email) are already partially updated with modal-ready HTML. This plan focuses on completing Meeting.cshtml, updating Pipeline.cshtml with modal infrastructure, implementing the modal loader function, and ensuring all forms work correctly in the modal context.

## Tasks

- [x] 1. Update Meeting.cshtml with modal-ready structure
  - [x] 1.1 Convert Meeting.cshtml to modal-ready HTML structure
    - Remove all offcanvas-specific classes and attributes
    - Add activity-modal-content wrapper with consistent styling
    - Update form structure to match Location/NewTask patterns
    - Add CDN links for daterangepicker CSS, Moment.js, daterangepicker JS, Select2 CSS, and Select2 JS
    - _Requirements: 5.1, 5.2, 11.1, 11.2, 11.3, 11.4, 11.5_
  
  - [x] 1.2 Implement daterangepicker for Meeting form
    - Replace datetime-local input with daterangepicker input field
    - Add calendar-event icon (bi-calendar-event) to the input group
    - Add hidden fields for StartDate and EndDate in ISO format
    - Initialize daterangepicker with 24-hour format, 15-minute increments, and black theme
    - Implement callback to store selected dates in hidden fields
    - _Requirements: 3.3, 3.4, 3.5, 3.6, 3.7, 3.8, 3.9, 3.10, 7.4, 8.7_
  
  - [x] 1.3 Implement Select2 employee assignment for Meeting form
    - Add Employee Assignment section with people-fill icon (bi-people-fill)
    - Add Select2 multi-select dropdown for employee selection
    - Add hidden field for AssignedEmployees (comma-separated IDs)
    - Fetch users from /User/GetAllUsers endpoint
    - Initialize Select2 with placeholder, search, and dropdownParent set to modal-content
    - Implement change handler to update hidden field with comma-separated employee IDs
    - _Requirements: 4.2, 4.4, 4.5, 4.7, 4.8, 4.9, 4.10, 4.11, 5.4, 7.5, 8.8_
  
  - [x] 1.4 Apply black-themed design system to Meeting form
    - Update submit button with black (#000) background and white (#fff) text
    - Add hover state (#1a1a1a) to submit button
    - Apply consistent input styling with #d1d5db borders and black focus borders
    - Add location input field with geo-alt icon (bi-geo-alt)
    - Apply consistent padding (24px), spacing, typography (Inter font, 18px headers, 13px labels, 14px inputs)
    - Apply consistent border-radius (6px to 12px) to all elements
    - _Requirements: 5.5, 5.6, 5.7, 6.1, 6.2, 6.3, 6.4, 6.5, 6.6, 6.7, 6.8, 6.9, 6.10, 6.11, 7.1, 7.3, 7.7, 7.8, 7.9_
  
  - [ ]* 1.5 Write property test for Meeting form structure
    - **Property 3: Form Security and Required Fields**
    - **Validates: Requirements 8.5, 8.6**
    - **Property 4: Date-Time Form Required Fields**
    - **Validates: Requirements 8.7**
    - **Property 5: Assignment Field Presence**
    - **Validates: Requirements 8.8**

- [x] 2. Update Pipeline.cshtml with modal infrastructure
  - [x] 2.1 Add Bootstrap modal container to Pipeline.cshtml
    - Add modal HTML structure with id="activityModal"
    - Add modal-dialog with modal-dialog-centered class
    - Add modal-content with modal-header, modal-title, close button, and modal-body
    - Set modal-body id to "activityModalBody" for dynamic content injection
    - Ensure modal supports backdrop click and ESC key to close
    - _Requirements: 1.1, 1.2, 1.5, 1.6, 1.7_
  
  - [x] 2.2 Update activity type buttons to use modal loader
    - Update onclick handlers for Location, NewTask, Email, and Meeting buttons
    - Change from offcanvas API calls to loadActivityForm() function calls
    - Pass correct activity type parameter to loadActivityForm()
    - _Requirements: 2.2_
  
  - [ ]* 2.3 Write property test for modal structure
    - **Property 3: Form Security and Required Fields**
    - **Validates: Requirements 8.5, 8.6**

- [x] 3. Implement loadActivityForm() function
  - [x] 3.1 Create loadActivityForm() function in Pipeline.cshtml
    - Accept activityType parameter (Location, NewTask, Email, Meeting)
    - Construct URL: /Lead/{activityType}?leadId={leadId}
    - Use fetch API to load form HTML via AJAX
    - Inject HTML into modal body (#activityModalBody)
    - Initialize Bootstrap modal instance
    - Call modal.show() to display the modal
    - _Requirements: 2.1, 2.2, 2.3, 2.4_
  
  - [x] 3.2 Add error handling to loadActivityForm()
    - Catch network errors and server errors in fetch promise chain
    - Log errors to console for debugging
    - Display user-friendly alert: "Error loading form. Please try again."
    - Prevent modal from showing if error occurs
    - _Requirements: 2.5_
  
  - [ ]* 3.3 Write unit tests for loadActivityForm()
    - Test correct URL construction with leadId parameter
    - Test modal initialization and show() call
    - Test HTML injection into modal body
    - Test error handling for network failures
    - Test error handling for server errors (4xx, 5xx)

- [x] 4. Implement modal cleanup logic
  - [x] 4.1 Add modal close event handler
    - Listen for Bootstrap modal 'hidden.bs.modal' event
    - Clear modal body content (innerHTML = '')
    - Remove any lingering backdrop elements from DOM
    - Restore body scroll behavior if needed
    - _Requirements: 2.6, 9.1, 9.5, 9.6_
  
  - [x] 4.2 Implement third-party library cleanup
    - Destroy Select2 instances before clearing modal body
    - Destroy daterangepicker instances before clearing modal body
    - Remove event listeners attached to form elements
    - Prevent memory leaks from library instances
    - _Requirements: 9.2, 9.3, 9.4_
  
  - [x] 4.3 Prevent multiple modals from opening
    - Check if modal is currently visible before loading new form
    - If modal is open, close it first, then load new form after transition
    - Add 300ms delay to wait for modal close transition
    - _Requirements: 9.7_
  
  - [ ]* 4.4 Write property test for modal cleanup
    - **Property 6: Modal Cleanup on Close**
    - **Validates: Requirements 9.1, 9.5, 9.6**
    - **Property 7: Third-Party Library Cleanup**
    - **Validates: Requirements 9.3, 9.4**

- [x] 5. Verify and update Location.cshtml
  - [x] 5.1 Verify Location.cshtml has all required dependencies
    - Verify daterangepicker CSS is loaded from CDN
    - Verify Select2 CSS is loaded from CDN
    - Verify Moment.js is loaded before daterangepicker
    - Verify daterangepicker JS is loaded from CDN
    - Verify Select2 JS is loaded from CDN
    - Add error logging for CDN resource failures
    - _Requirements: 11.1, 11.2, 11.3, 11.4, 11.5, 11.6, 11.7, 11.8_
  
  - [x] 5.2 Verify Location.cshtml daterangepicker implementation
    - Verify daterangepicker callback stores dates in ISO format (YYYY-MM-DDTHH:mm)
    - Verify daterangepicker uses 24-hour format and 15-minute increments
    - Verify daterangepicker displays format "MMM DD, YYYY hh:mm A"
    - Verify daterangepicker defaults to current time and +1 hour
    - Verify daterangepicker active dates use black (#000) background
    - _Requirements: 3.1, 3.4, 3.5, 3.6, 3.7, 3.8, 3.9, 3.10_
  
  - [x] 5.3 Verify Location.cshtml Select2 implementation
    - Verify Select2 fetches users from /User/GetAllUsers
    - Verify Select2 displays only full names (not email addresses)
    - Verify Select2 has placeholder "Select employees to assign"
    - Verify Select2 dropdownParent is set to modal-content
    - Verify Select2 change handler updates hidden field with comma-separated IDs
    - _Requirements: 4.1, 4.4, 4.5, 4.7, 4.8, 4.9, 4.10, 4.11_
  
  - [ ]* 5.4 Write property tests for Location form
    - **Property 1: Date Selection Storage Format**
    - **Validates: Requirements 3.9**
    - **Property 2: Employee Selection Storage Format**
    - **Validates: Requirements 4.10**
    - **Property 8: Daterangepicker Dependency Loading**
    - **Validates: Requirements 11.1, 11.3, 11.4**
    - **Property 9: Select2 Dependency Loading**
    - **Validates: Requirements 11.2, 11.5**

- [x] 6. Verify and update NewTask.cshtml
  - [x] 6.1 Verify NewTask.cshtml has all required dependencies
    - Verify daterangepicker CSS is loaded from CDN
    - Verify Select2 CSS is loaded from CDN
    - Verify Moment.js is loaded before daterangepicker
    - Verify daterangepicker JS is loaded from CDN
    - Verify Select2 JS is loaded from CDN
    - Add error logging for CDN resource failures
    - _Requirements: 11.1, 11.2, 11.3, 11.4, 11.5, 11.6, 11.7, 11.8_
  
  - [x] 6.2 Verify NewTask.cshtml daterangepicker implementation
    - Verify daterangepicker callback stores dates in ISO format (YYYY-MM-DDTHH:mm)
    - Verify daterangepicker uses 24-hour format and 15-minute increments
    - Verify daterangepicker displays format "MMM DD, YYYY hh:mm A"
    - Verify daterangepicker defaults to current time and +1 hour
    - Verify daterangepicker active dates use black (#000) background
    - _Requirements: 3.2, 3.4, 3.5, 3.6, 3.7, 3.8, 3.9, 3.10_
  
  - [x] 6.3 Verify NewTask.cshtml Select2 implementation
    - Verify Select2 fetches users from /User/GetAllUsers
    - Verify Select2 displays only full names (not email addresses)
    - Verify Select2 has placeholder "Select employees to assign"
    - Verify Select2 dropdownParent is set to modal-content
    - Verify Select2 change handler updates hidden field with comma-separated IDs
    - _Requirements: 4.2, 4.4, 4.5, 4.7, 4.8, 4.9, 4.10, 4.11_
  
  - [ ]* 6.4 Write property tests for NewTask form
    - **Property 1: Date Selection Storage Format**
    - **Validates: Requirements 3.9**
    - **Property 2: Employee Selection Storage Format**
    - **Validates: Requirements 4.10**
    - **Property 8: Daterangepicker Dependency Loading**
    - **Validates: Requirements 11.1, 11.3, 11.4**
    - **Property 9: Select2 Dependency Loading**
    - **Validates: Requirements 11.2, 11.5**

- [x] 7. Verify and update Email.cshtml
  - [x] 7.1 Verify Email.cshtml has all required dependencies
    - Verify Select2 CSS is loaded from CDN
    - Verify Select2 JS is loaded from CDN
    - Add error logging for CDN resource failures
    - _Requirements: 11.2, 11.5, 11.6, 11.8_
  
  - [x] 7.2 Verify Email.cshtml Select2 implementation
    - Verify Select2 fetches users from /User/GetAllUsers
    - Verify Select2 displays full names AND email addresses in format "Name (email)"
    - Verify Select2 has placeholder "Select recipients"
    - Verify Select2 dropdownParent is set to modal-content
    - Verify Select2 change handler updates hidden field with comma-separated email addresses
    - _Requirements: 4.3, 4.4, 4.6, 4.7, 4.8, 4.9, 4.10, 4.11_
  
  - [x] 7.3 Verify Email.cshtml rich text editor implementation
    - Verify contenteditable div exists with id for rich text editing
    - Verify formatting toolbar has bold, italic, underline, and bullet list buttons
    - Verify formatting buttons use document.execCommand API
    - Verify submitEmail function captures HTML content from editor
    - Verify HTML content is stored in hidden field named BodyHtml
    - Verify editor has minimum height of 250px
    - Verify editor has border and rounded corners matching design system
    - _Requirements: 12.1, 12.2, 12.3, 12.4, 12.5, 12.6, 12.7_
  
  - [ ]* 7.4 Write property tests for Email form
    - **Property 9: Select2 Dependency Loading**
    - **Validates: Requirements 11.2, 11.5**
    - **Property 10: Email Content Capture**
    - **Validates: Requirements 12.4, 12.5**

- [x] 8. Implement responsive design for all forms
  - [x] 8.1 Add responsive CSS for modal width
    - Add media query for viewports < 768px to set modal width to 95%
    - Verify modal remains centered on all screen sizes
    - Verify modal doesn't exceed viewport height
    - Add scrollable behavior if content overflows
    - _Requirements: 10.1, 10.2, 10.5_
  
  - [x] 8.2 Verify daterangepicker responsive behavior
    - Verify daterangepicker stacks calendars vertically on small screens
    - Test daterangepicker on touch devices for proper interaction
    - _Requirements: 10.3, 10.4_
  
  - [ ]* 8.3 Write unit tests for responsive design
    - Test modal width at different viewport sizes
    - Test modal scrollability when content overflows
    - Test daterangepicker calendar stacking on mobile

- [x] 9. Verify form submission functionality
  - [x] 9.1 Verify all form endpoints and methods
    - Verify Location form submits to POST /Lead/SaveLocation
    - Verify NewTask form submits to POST /Lead/SaveNewTask
    - Verify Email form submits to POST /Lead/SaveEmail
    - Verify Meeting form submits to POST /Lead/SaveMeeting
    - Verify all forms include anti-forgery token
    - Verify all forms include LeadId hidden field
    - _Requirements: 8.1, 8.2, 8.3, 8.4, 8.5, 8.6_
  
  - [x] 9.2 Test form submission success and error handling
    - Test that modal closes on successful form submission
    - Test that modal remains open on form submission error
    - Test that error messages are displayed to user on failure
    - _Requirements: 8.9, 8.10_
  
  - [ ]* 9.3 Write integration tests for form submission
    - Test end-to-end form submission for all four forms
    - Test form data is correctly formatted and sent to server
    - Test modal close behavior on success
    - Test error handling on failure

- [x] 10. Checkpoint - Ensure all tests pass
  - Ensure all tests pass, ask the user if questions arise.

- [x] 11. Final integration and cleanup
  - [x] 11.1 Remove old offcanvas code from Pipeline.cshtml
    - Remove offcanvas HTML structure if still present
    - Remove offcanvas JavaScript initialization code
    - Remove offcanvas-related CSS if any
    - _Requirements: 1.1_
  
  - [x] 11.2 Verify modal width for different form types
    - Verify Location, NewTask, Meeting modals have 600px max-width
    - Verify Email modal has 700px max-width
    - Add CSS to control modal width based on form type if needed
    - _Requirements: 1.3, 1.4_
  
  - [x] 11.3 Test all forms in different browsers
    - Test in Chrome 90+ for full functionality
    - Test in Firefox 88+ for full functionality
    - Test in Safari 14+ for full functionality
    - Test in Edge 90+ for full functionality
    - Document any browser-specific issues
  
  - [x] 11.4 Verify accessibility features
    - Verify modal has aria-labelledby pointing to modal title
    - Verify modal has aria-hidden="true" when closed
    - Verify close button has aria-label="Close"
    - Verify focus is trapped within modal when open
    - Verify focus returns to trigger button when modal closes
    - Verify tab key navigates through form fields correctly
    - Verify ESC key closes modal
    - Verify Enter key submits form when focus is on submit button

- [x] 12. Final checkpoint - Ensure all tests pass
  - Ensure all tests pass, ask the user if questions arise.

## Notes

- Tasks marked with `*` are optional and can be skipped for faster MVP
- Each task references specific requirements for traceability
- Checkpoints ensure incremental validation
- Property tests validate universal correctness properties from the design document
- Unit tests validate specific examples and edge cases
- Three forms (Location, NewTask, Email) are already partially updated, so tasks focus on verification and completion
- Meeting.cshtml requires full conversion from offcanvas to modal structure
- Pipeline.cshtml needs modal container and updated loadActivityForm() function
- All forms use C# Razor views with inline JavaScript for library initialization
- CDN resources are used for daterangepicker, Select2, and Moment.js
