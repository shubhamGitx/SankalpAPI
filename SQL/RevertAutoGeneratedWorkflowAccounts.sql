USE [NotificationDB];
GO

/* Remove the account-creation routines introduced for per-scope reviewers. */
IF OBJECT_ID(N'dbo.sp_message_workflow_create_user', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_message_workflow_create_user;
GO
IF OBJECT_ID(N'dbo.sp_admin_create_account_with_reviewers', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_admin_create_account_with_reviewers;
GO

/* Disable only reviewer accounts recorded by the old auto-generation feature.
   Keep the login rows for audit/history; this does not delete user data. */
IF OBJECT_ID(N'dbo.message_workflow_login', N'U') IS NOT NULL
BEGIN
    UPDATE w
       SET w.is_active = 0,
           w.updated_at = SYSUTCDATETIME()
    FROM dbo.message_workflow_assignment AS w
    INNER JOIN dbo.message_workflow_login AS generated
        ON generated.user_login_id = w.user_login_id
    WHERE w.workflow_role IN ('CKR', 'APR')
      AND w.is_active = 1;

    UPDATE l
       SET l.islock = 'Y'
    FROM dbo.user_login AS l
    INNER JOIN dbo.message_workflow_login AS generated
        ON generated.user_login_id = l.id
    WHERE UPPER(LTRIM(RTRIM(l.userrole))) IN ('CKR', 'APR');
END;
GO

/* Only scope administrators use the managed-admin login path now. */
CREATE OR ALTER PROCEDURE dbo.sp_admin_login_info @userid VARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT l.userid, l.username, l.userrole, l.contactno, l.[password], l.islock
    FROM dbo.user_login AS l
    WHERE l.userid = @userid
      AND l.userrole IN ('GADM', 'SADM');
END;
GO
