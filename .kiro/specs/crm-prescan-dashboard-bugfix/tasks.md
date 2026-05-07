# Implementation Plan

## Bug 1: PreScan Lead Assignment Company Filter

- [x] 1. Fix PreScan Lead Assignment Company Filter in GetShareFormData
  - File: `CRM.Application/Controllers/PreScanLeadController.cs`
  - Method: `GetShareFormData` (around line 369)
  - Retrieve current user's CompanyId from database after getting currentUserId
  - Add null check for currentUser and return empty employee list if not found
  - Add `&& u.CompanyId == currentUserCompanyId` filter to LINQ query
  - Update query: `.Where(u => !u.IsDeleted && u.IsActive && u.Id != currentUserId && u.CompanyId == currentUserCompanyId)`
  - _Expected_Behavior: GetShareFormData SHALL return only employees where CompanyId == currentUser.CompanyId AND Id != currentUserId_
  - _Preservation: Assignment creation process, current user exclusion, employee data structure, modal UI must remain unchanged_
  - _Requirements: 2.1, 2.2, 3.1, 3.2_

## Bug 2: SDR Dashboard Activity Display

- [x] 2. Fix SDR Dashboard Activity Display in renderActivities function
  - File: `CRM.Application/Views/Dashboard/SDR.cshtml`
  - Function: `renderActivities` (around line 717)
  - Add updated information section after activity description showing updatedByName and dateUpdated
  - Format dateUpdated using toLocaleString with 'en-GB' format (day, month, year, hour, minute)
  - Add comment count badge to activity header with icon and count
  - Handle null values gracefully for optional fields (updatedByName, dateUpdated, commentCount)
  - Integrate new elements into activity card HTML template
  - _Expected_Behavior: renderActivities SHALL display updatedByName, dateUpdated, and commentCount fields when available, with graceful null handling_
  - _Preservation: Activity filtering, existing field display, navigation, ordering, and pagination must remain unchanged_
  - _Requirements: 2.3, 2.4, 3.3, 3.4, 3.5_
