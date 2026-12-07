USE [NotificationDB];
GO

/*
  Fix login failures when user_login.islock is stored as a numeric/bit value.
  Converting it to text before comparing supports both legacy Y/N values and
  numeric 0/1 values without SQL Server trying to convert 'Y' to INT.
*/
CREATE OR ALTER PROCEDURE dbo.sp_admin_scopes @userid VARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT a.admin_role, a.portal_id, a.user_type_row_id
    FROM dbo.admin_scope_assignment a
    JOIN dbo.user_login l ON l.id = a.user_login_id
    LEFT JOIN dbo.mst_portal p ON p.portal_id = a.portal_id
    LEFT JOIN dbo.UserType u ON u.ID = a.user_type_row_id AND u.Portal_ID = a.portal_id
    WHERE l.userid = @userid
      AND a.is_active = 1
      AND (a.portal_id IS NULL OR p.is_active = 'Y')
      AND (a.user_type_row_id IS NULL OR u.IsActive = 'Y')
      AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), l.islock)))), 'N') NOT IN ('Y', '1');
END;
GO
