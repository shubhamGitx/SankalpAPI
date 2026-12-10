USE [NotificationDB];
GO

-- Preserve the officer-shaped result expected by existing administration procedures.
-- officer_id now represents mst_EmployeeList.emp_id.
CREATE OR ALTER VIEW dbo.v_employee_officer
AS
    SELECT e.emp_id AS officer_id,
           e.emp_code AS employee_code,
           e.emp_Name AS officer_name,
           d.DesignationName AS designation,
           e.Designationid AS designation_id,
           e.Dist_code AS district_code,
           e.place_of_posting,
           e.Mobilenumber AS mobile_no,
           e.Email_id AS email_address,
           e.is_active AS isActive,
           u.User_Type_Name AS [type]
    FROM dbo.mst_EmployeeList e
    LEFT JOIN dbo.mst_Designation d ON d.DesignationId = e.Designationid
    LEFT JOIN dbo.UserType u ON u.Portal_ID = e.portal_id AND u.User_Type_ID = e.userType_id;
GO
