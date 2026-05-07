# CRM PreScan Lead Assignment & SDR Dashboard Bugfix Design

## Overview

This design addresses two distinct bugs in the CRM application:

1. **PreScan Lead Assignment Company Filter Bug**: The `GetShareFormData` method in `PreScanLeadController.cs` returns all active employees across all companies instead of filtering by the current user's company, creating a data isolation and security issue.

2. **SDR Dashboard Activity Display Bug**: After adding new fields (`updatedByName`, `dateUpdated`, `commentCount`) to activity objects in the `GetSDRActivities` endpoint, the SDR dashboard view (`SDR.cshtml`) does not utilize or display these fields, and may encounter issues if the view expects different field structures.

Both bugs are straightforward to fix with targeted changes to existing code.

## Glossary

- **Bug_Condition (C)**: The condition that triggers each bug
  - Bug 1: When a user opens the PreScan Lead assignment modal
  - Bug 2: When the SDR dashboard loads recent activities with new fields
- **Property (P)**: The desired correct behavior
  - Bug 1: Only employees from the current user's company should be returned
  - Bug 2: Activities should display correctly with new fields handled gracefully
- **Preservation**: Existing functionality that must remain unchanged
  - Assignment creation process must continue to work
  - Activity filtering and display for existing fields must remain unchanged
- **GetShareFormData**: The method in `PreScanLeadController.cs` (line 369) that returns employee data for the assignment dropdown
- **GetSDRActivities**: The method in `DashboardController.cs` (line 114) that returns activity data for the SDR dashboard
- **CompanyId**: The property in `BaseMix` that identifies which company an entity belongs to
- **renderActivities**: The JavaScript function in `SDR.cshtml` that renders activity cards in the UI

## Bug Details

### Bug 1: PreScan Lead Assignment Company Filter

#### Fault Condition

The bug manifests when a user opens the PreScan Lead assignment modal. The `GetShareFormData` method queries all active, non-deleted users except the current user, but does not filter by `CompanyId`, resulting in employees from all companies being displayed in the assignment dropdown.

**Formal Specification:**
```
FUNCTION isBugCondition1(input)
  INPUT: input of type HttpRequest (user opening assignment modal)
  OUTPUT: boolean
  
  RETURN user.IsAuthenticated
         AND user.HasCompanyId
         AND GetShareFormData() is called
         AND employeeList contains users WHERE CompanyId != user.CompanyId
END FUNCTION
```

#### Examples

- User A (CompanyId: `abc-123`) opens PreScan Lead assignment modal → sees employees from CompanyId `xyz-789`, `def-456`, etc.
- User B (CompanyId: `xyz-789`) opens PreScan Lead assignment modal → sees employees from CompanyId `abc-123`, `def-456`, etc.
- System returns 50 employees when only 10 belong to the current user's company
- Security issue: User can see employee names from competitor companies in multi-tenant system

### Bug 2: SDR Dashboard Activity Display

#### Fault Condition

The bug manifests when the SDR dashboard loads recent activities. The `GetSDRActivities` endpoint now returns additional fields (`updatedByName`, `dateUpdated`, `commentCount`) that were added to support Pipeline.cshtml updates, but the `renderActivities` function in `SDR.cshtml` does not reference or display these fields. While the current implementation may work, it's incomplete and doesn't leverage the new data.

**Formal Specification:**
```
FUNCTION isBugCondition2(input)
  INPUT: input of type ActivityData[]
  OUTPUT: boolean
  
  RETURN activity.updatedByName EXISTS
         AND activity.dateUpdated EXISTS
         AND activity.commentCount EXISTS
         AND renderActivities() does NOT display these fields
         AND user expects to see updated information
END FUNCTION
```

#### Examples

- SDR dashboard loads activities → `updatedByName` field is fetched but never displayed
- Activity was updated by "John Doe" 2 hours ago → this information is not shown to the user
- Activity has 3 comments → comment count is not displayed
- Pipeline.cshtml shows updated time and user name, but SDR dashboard does not (inconsistent UX)

## Expected Behavior

### Bug 1: PreScan Lead Assignment Company Filter

**Correct Behavior:**
When a user opens the PreScan Lead assignment modal, the system SHALL return only employees who:
- Are not deleted (`!u.IsDeleted`)
- Are active (`u.IsActive`)
- Are not the current user (`u.Id != currentUserId`)
- **Belong to the same company as the current user** (`u.CompanyId == currentUserCompanyId`)

### Bug 2: SDR Dashboard Activity Display

**Correct Behavior:**
When the SDR dashboard renders activities, the system SHALL:
- Display the `updatedByName` field if available (showing who last updated the activity)
- Display the `dateUpdated` field if available (showing when the activity was last updated)
- Display the `commentCount` field if available (showing how many comments exist)
- Gracefully handle null values for these optional fields

### Preservation Requirements

**Unchanged Behaviors:**

**Bug 1:**
- Assignment creation process must continue to work exactly as before
- Current user must still be excluded from the assignable users list
- Employee data structure (id, name) must remain unchanged
- Modal UI and interaction must remain unchanged

**Bug 2:**
- Activity filtering by type and date must continue to work
- Existing activity fields (type, date range, reminder time, next actions) must display correctly
- Activity card click navigation to Pipeline view must continue to work
- Activity ordering and pagination must remain unchanged

**Scope:**
All inputs that do NOT involve the specific bug conditions should be completely unaffected by these fixes. This includes:
- Other assignment workflows (regular lead assignment, campaign assignment)
- Other dashboard views (main dashboard, admin dashboard)
- Activity creation and editing functionality

## Hypothesized Root Cause

### Bug 1: PreScan Lead Assignment Company Filter

Based on the code analysis, the root cause is clear:

1. **Missing CompanyId Filter**: The LINQ query in `GetShareFormData` (line 379-382) does not include a `CompanyId` filter:
   ```csharp
   var employees = await _context.Users
       .Where(u => !u.IsDeleted && u.IsActive && u.Id != currentUserId)
       .Select(u => new { id = u.Id, name = u.FullName })
       .ToListAsync();
   ```
   The query should include `&& u.CompanyId == currentUserCompanyId`.

2. **Missing Current User CompanyId Retrieval**: The method retrieves the current user's ID but does not retrieve their `CompanyId` from the database or claims.

### Bug 2: SDR Dashboard Activity Display

Based on the code analysis, the root cause is:

1. **Incomplete View Implementation**: The `renderActivities` function in `SDR.cshtml` (line 717-800) was not updated when new fields were added to the activity objects returned by `GetSDRActivities`.

2. **Field Mismatch**: The backend now returns `updatedByName`, `dateUpdated`, and `commentCount` for all activity types (Meeting, Task, Location, Email), but the frontend does not consume these fields.

3. **Inconsistent UX**: Pipeline.cshtml displays updated information, but SDR dashboard does not, creating an inconsistent user experience.

## Correctness Properties

Property 1: Fault Condition - Company-Filtered Employee List

_For any_ user request to `GetShareFormData` where the user has a valid `CompanyId`, the fixed function SHALL return only employees who belong to the same company as the current user, excluding the current user themselves, ensuring proper data isolation in the multi-tenant system.

**Validates: Requirements 2.1, 2.2**

Property 2: Fault Condition - Activity Field Display

_For any_ activity data returned by `GetSDRActivities` that includes `updatedByName`, `dateUpdated`, or `commentCount` fields, the fixed `renderActivities` function SHALL display these fields in the activity card UI, providing users with complete activity information.

**Validates: Requirements 2.3, 2.4**

Property 3: Preservation - Assignment Creation

_For any_ valid assignment request where an employee from the correct company is selected, the fixed code SHALL create the assignment successfully, preserving the existing assignment creation workflow and data structure.

**Validates: Requirements 3.1, 3.2**

Property 4: Preservation - Activity Display for Existing Fields

_For any_ activity data with existing fields (type, date range, reminder time, next actions), the fixed code SHALL display these fields exactly as before, preserving the current activity card layout and functionality.

**Validates: Requirements 3.3, 3.4, 3.5**

## Fix Implementation

### Bug 1: PreScan Lead Assignment Company Filter

**File**: `CRM.Application/Controllers/PreScanLeadController.cs`

**Method**: `GetShareFormData` (Line 369)

**Specific Changes**:

1. **Retrieve Current User's CompanyId**: After retrieving the current user's ID, query the database to get their `CompanyId`:
   ```csharp
   var currentUser = await _context.Users.FindAsync(currentUserId);
   if (currentUser == null)
   {
       return Json(new { employees = new List<object>() });
   }
   var currentUserCompanyId = currentUser.CompanyId;
   ```

2. **Add CompanyId Filter to Query**: Update the LINQ query to include the `CompanyId` filter:
   ```csharp
   var employees = await _context.Users
       .Where(u => !u.IsDeleted && u.IsActive && u.Id != currentUserId && u.CompanyId == currentUserCompanyId)
       .Select(u => new { id = u.Id, name = u.FullName })
       .ToListAsync();
   ```

### Bug 2: SDR Dashboard Activity Display

**File**: `CRM.Application/Views/Dashboard/SDR.cshtml`

**Function**: `renderActivities` (Line 717)

**Specific Changes**:

1. **Add Updated Information Section**: After the activity description, add a new section to display updated information:
   ```javascript
   // Add after activity description, before activity footer
   let updatedInfoHTML = '';
   if (activity.updatedByName || activity.dateUpdated) {
       const updatedTime = activity.dateUpdated 
           ? new Date(activity.dateUpdated).toLocaleString('en-GB', { 
               day: '2-digit', month: 'short', year: 'numeric', 
               hour: '2-digit', minute: '2-digit' 
             })
           : '';
       const updatedBy = activity.updatedByName || '';
       
       if (updatedBy && updatedTime) {
           updatedInfoHTML = `
               <div class="activity-updated-info" style="font-size: 11px; color: #6b7280; margin-top: 8px; padding-top: 8px; border-top: 1px solid #e5e7eb;">
                   Updated by ${updatedBy} on ${updatedTime}
               </div>
           `;
       } else if (updatedTime) {
           updatedInfoHTML = `
               <div class="activity-updated-info" style="font-size: 11px; color: #6b7280; margin-top: 8px; padding-top: 8px; border-top: 1px solid #e5e7eb;">
                   Updated on ${updatedTime}
               </div>
           `;
       }
   }
   ```

2. **Add Comment Count Badge**: Add a comment count indicator to the activity header:
   ```javascript
   // Add to activity header section
   const commentBadge = activity.commentCount > 0 
       ? `<span style="background: #f3f4f6; color: #6b7280; padding: 2px 8px; border-radius: 12px; font-size: 11px; margin-left: 8px;">
            <i class="bi bi-chat-dots"></i> ${activity.commentCount}
          </span>`
       : '';
   ```

3. **Update Activity Card HTML**: Integrate the new elements into the activity card template:
   ```javascript
   return `
       <div class="activity-card">
           <div class="activity-header">
               <div>
                   <div class="activity-action-label">Next Action ${commentBadge}</div>
                   <div class="activity-action-buttons">
                       ${actionsHTML}
                   </div>
               </div>
           </div>
           
           <div class="activity-info">
               <div class="activity-info-item">
                   <div class="activity-info-label">Date:</div>
                   <div class="activity-info-value">${dateRange}</div>
               </div>
               <div class="activity-info-item">
                   <div class="activity-info-label">Reminder Time:</div>
                   <div class="activity-info-value">${reminderTime}</div>
               </div>
           </div>
           
           <div class="activity-description">${activity.description || ''}</div>
           
           ${updatedInfoHTML}
           
           <div class="activity-footer">
               <button class="go-btn" onclick="window.location.href='@Url.Action("Pipeline", "Lead")/${activity.leadId}'">Go</button>
           </div>
       </div>
   `;
   ```

## Testing Strategy

### Validation Approach

The testing strategy follows a two-phase approach: first, surface counterexamples that demonstrate the bugs on unfixed code, then verify the fixes work correctly and preserve existing behavior.

### Exploratory Fault Condition Checking

**Goal**: Surface counterexamples that demonstrate the bugs BEFORE implementing the fixes. Confirm the root cause analysis.

#### Bug 1: PreScan Lead Assignment Company Filter

**Test Plan**: Create test users in different companies, authenticate as each user, call `GetShareFormData`, and verify that employees from other companies are returned (demonstrating the bug).

**Test Cases**:
1. **Multi-Company Employee List Test**: Create users in Company A and Company B, authenticate as Company A user, call endpoint → should fail by returning Company B employees (on unfixed code)
2. **Current User Exclusion Test**: Verify current user is excluded but other company employees are included → demonstrates partial filtering (on unfixed code)
3. **Empty Company Test**: User with no CompanyId calls endpoint → may return all employees or fail (edge case on unfixed code)

**Expected Counterexamples**:
- Endpoint returns employees with `CompanyId != currentUser.CompanyId`
- Security violation: User can see employee names from other companies

#### Bug 2: SDR Dashboard Activity Display

**Test Plan**: Create activities with `updatedByName`, `dateUpdated`, and `commentCount` values, load SDR dashboard, inspect rendered HTML to verify these fields are not displayed.

**Test Cases**:
1. **Updated Field Display Test**: Create activity updated by "John Doe" 2 hours ago → verify updated info is not shown in UI (on unfixed code)
2. **Comment Count Display Test**: Create activity with 3 comments → verify comment count is not shown in UI (on unfixed code)
3. **Null Field Handling Test**: Create activity with null `updatedByName` → verify no errors occur but field is not displayed (on unfixed code)

**Expected Counterexamples**:
- Activity cards do not display `updatedByName`, `dateUpdated`, or `commentCount`
- Inconsistent UX compared to Pipeline.cshtml

### Fix Checking

**Goal**: Verify that for all inputs where the bug conditions hold, the fixed functions produce the expected behavior.

#### Bug 1: Company Filter Fix Checking

**Pseudocode:**
```
FOR ALL user WHERE user.HasCompanyId DO
  employees := GetShareFormData_fixed(user)
  ASSERT ALL employee IN employees HAVE employee.CompanyId == user.CompanyId
  ASSERT user.Id NOT IN employees.Select(e => e.id)
END FOR
```

**Test Cases**:
1. User from Company A calls endpoint → only Company A employees returned
2. User from Company B calls endpoint → only Company B employees returned
3. User with 10 employees in their company → exactly 9 employees returned (excluding self)

#### Bug 2: Activity Display Fix Checking

**Pseudocode:**
```
FOR ALL activity WHERE activity.updatedByName IS NOT NULL OR activity.dateUpdated IS NOT NULL DO
  html := renderActivities_fixed([activity])
  ASSERT html CONTAINS activity.updatedByName OR html CONTAINS formatDate(activity.dateUpdated)
END FOR

FOR ALL activity WHERE activity.commentCount > 0 DO
  html := renderActivities_fixed([activity])
  ASSERT html CONTAINS activity.commentCount.toString()
END FOR
```

**Test Cases**:
1. Activity with `updatedByName = "John Doe"` → HTML contains "John Doe"
2. Activity with `dateUpdated = "2024-01-15T10:30:00"` → HTML contains formatted date
3. Activity with `commentCount = 5` → HTML contains "5" in comment badge

### Preservation Checking

**Goal**: Verify that for all inputs where the bug conditions do NOT hold, the fixed functions produce the same results as the original functions.

#### Bug 1: Assignment Creation Preservation

**Pseudocode:**
```
FOR ALL assignment WHERE assignment.assigneeId IN validEmployeeIds DO
  ASSERT createAssignment_original(assignment) == createAssignment_fixed(assignment)
END FOR
```

**Testing Approach**: Property-based testing is recommended because it can generate many assignment scenarios and verify that the assignment creation logic is unchanged.

**Test Cases**:
1. **Valid Assignment Test**: Assign prescan lead to valid employee from same company → assignment created successfully
2. **Assignment Data Structure Test**: Verify assignment record has same fields and values as before fix
3. **Modal UI Test**: Verify assignment modal displays correctly with filtered employee list

#### Bug 2: Existing Activity Display Preservation

**Pseudocode:**
```
FOR ALL activity WHERE activity has standard fields (type, date, reminder, nextActions) DO
  html_original := renderActivities_original([activity])
  html_fixed := renderActivities_fixed([activity])
  ASSERT html_original.contains(activity.type) == html_fixed.contains(activity.type)
  ASSERT html_original.contains(activity.dateRange) == html_fixed.contains(activity.dateRange)
  ASSERT html_original.contains(activity.reminderTime) == html_fixed.contains(activity.reminderTime)
END FOR
```

**Testing Approach**: Property-based testing with random activity data to ensure existing fields display correctly.

**Test Cases**:
1. **Activity Type Display Test**: Verify Meeting, Task, Location, Email types display correctly
2. **Date Range Display Test**: Verify date formatting remains unchanged
3. **Reminder Time Display Test**: Verify reminder time formatting remains unchanged
4. **Next Actions Display Test**: Verify next action buttons render correctly
5. **Activity Navigation Test**: Verify clicking "Go" button navigates to correct Pipeline view

### Unit Tests

**Bug 1:**
- Test `GetShareFormData` with users from different companies
- Test current user exclusion logic
- Test with null/invalid CompanyId
- Test with empty employee list for a company

**Bug 2:**
- Test `renderActivities` with activities containing new fields
- Test with null values for optional fields
- Test with various comment counts (0, 1, 10, 100)
- Test date formatting for different timezones

### Property-Based Tests

**Bug 1:**
- Generate random users with different CompanyIds and verify filtering
- Generate random CompanyId values and verify only matching employees returned
- Test with large numbers of users across many companies

**Bug 2:**
- Generate random activity data with various field combinations
- Verify all activities render without errors
- Verify new fields display when present and are omitted when null

### Integration Tests

**Bug 1:**
- Test full PreScan Lead assignment flow from modal open to assignment creation
- Test with multiple concurrent users from different companies
- Test assignment modal in different browser contexts

**Bug 2:**
- Test full SDR dashboard load with real activity data
- Test activity filtering and display across different date ranges
- Test navigation from activity card to Pipeline view
- Test activity display consistency between SDR dashboard and Pipeline view
