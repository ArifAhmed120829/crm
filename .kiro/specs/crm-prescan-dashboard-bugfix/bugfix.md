# Bugfix Requirements Document

## Introduction

This document addresses two related bugs in the CRM application affecting user assignment and dashboard functionality:

1. **PreScan Lead Assignment Company Filter Bug**: When assigning prescan leads to users, the system displays all employees from all companies instead of filtering by the current user's company, creating a security and data isolation issue.

2. **SDR Dashboard Recent Activity Display Bug**: After updating activity fields in Pipeline.cshtml (adding stage, updated time, and user name fields), the SDR dashboard's recent activities section fails to display activities properly due to potential field mismatches or null value handling issues.

Both bugs impact user experience and data integrity in the CRM system.

## Bug Analysis

### Current Behavior (Defect)

1.1 WHEN a user opens the PreScan Lead assignment modal THEN the system displays all employees from all companies in the assignment dropdown

1.2 WHEN a user with CompanyId A attempts to assign a prescan lead THEN the system shows employees from CompanyId B, C, and all other companies

1.3 WHEN the SDR dashboard loads recent activities THEN the activities section may display "No recent activities" even when activities exist

1.4 WHEN activity data includes null values for updatedByName or other new fields THEN the SDR dashboard may fail to render activities correctly

### Expected Behavior (Correct)

2.1 WHEN a user opens the PreScan Lead assignment modal THEN the system SHALL display only employees from the same company as the current user

2.2 WHEN a user with CompanyId A attempts to assign a prescan lead THEN the system SHALL show only employees who have CompanyId A

2.3 WHEN the SDR dashboard loads recent activities THEN the activities section SHALL display all activities assigned to the SDR user with proper field mapping

2.4 WHEN activity data includes null values for optional fields like updatedByName THEN the SDR dashboard SHALL gracefully handle these null values and still render the activity

### Unchanged Behavior (Regression Prevention)

3.1 WHEN a user assigns a prescan lead to a valid employee from their company THEN the system SHALL CONTINUE TO create the assignment successfully

3.2 WHEN the assignment modal loads THEN the system SHALL CONTINUE TO exclude the current user from the assignable users list

3.3 WHEN the SDR dashboard displays activities THEN the system SHALL CONTINUE TO show activity type, date range, reminder time, and next actions correctly

3.4 WHEN activities have all fields populated THEN the system SHALL CONTINUE TO display them with full information including updated time and user name

3.5 WHEN the Pipeline.cshtml view displays activities THEN the system SHALL CONTINUE TO show the new fields (stage, updated time, user name) correctly
