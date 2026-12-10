USE [NotificationDB];
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @nic_officers_row_id BIGINT = 9;
DECLARE @nic_officers_user_type_id BIGINT;
SELECT @nic_officers_user_type_id = u.User_Type_ID
FROM dbo.UserType AS u
WHERE u.Portal_ID = 5 AND u.ID = @nic_officers_row_id;

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.mst_portal AS p
    INNER JOIN dbo.UserType AS u ON u.Portal_ID = p.portal_id
    WHERE p.portal_id = 5 AND p.portal_name = 'NIC'
      AND u.ID = @nic_officers_row_id AND u.User_Type_Name = 'NIC Officers'
      AND u.IsActive = 'Y'
)
    THROW 50001, 'The active NIC / NIC Officers group and subgroup do not match the expected IDs. No assignments were added.', 1;

BEGIN TRANSACTION;

INSERT INTO dbo.officer_group_assignment
    (officer_id, portal_id, user_type_row_id)
SELECT o.officer_id, 5, @nic_officers_user_type_id
FROM dbo.v_employee_officer AS o
WHERE UPPER(LTRIM(RTRIM(o.[type]))) = 'NICBSU'
  AND UPPER(LTRIM(RTRIM(o.isActive))) = 'Y'
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.officer_group_assignment AS a WITH (UPDLOCK, HOLDLOCK)
      WHERE a.officer_id = o.officer_id
        AND a.portal_id = 5
        AND a.user_type_row_id = @nic_officers_user_type_id
  );

SELECT @@ROWCOUNT AS assignments_added;
COMMIT TRANSACTION;
GO

SELECT a.assignment_id, o.officer_id, o.employee_code, o.officer_name,
       o.[type], p.portal_name, u.User_Type_Name AS subgroup_name, a.is_active
FROM dbo.officer_group_assignment AS a
INNER JOIN dbo.v_employee_officer AS o ON o.officer_id = a.officer_id
INNER JOIN dbo.mst_portal AS p ON p.portal_id = a.portal_id
INNER JOIN dbo.UserType AS u ON u.User_Type_ID = a.user_type_row_id AND u.Portal_ID = a.portal_id
WHERE a.portal_id = 5 AND a.user_type_row_id = @nic_officers_user_type_id
ORDER BY o.officer_name, o.officer_id;
GO
