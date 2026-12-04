USE [NotificationDB];
GO

-- Run only after AdminHierarchySchema.sql, after verifying the account below.
-- The existing administrator identified in the supplied user_login screenshot.
DECLARE @super_admin_userid VARCHAR(15) = 'Admin';

IF NULLIF(LTRIM(RTRIM(@super_admin_userid)), '') IS NULL
    THROW 50110, 'Set @super_admin_userid to the verified existing administrator account.', 1;
IF (SELECT COUNT(*) FROM dbo.user_login WHERE userid = @super_admin_userid) <> 1
    THROW 50111, 'The selected login must identify exactly one user_login account.', 1;

DECLARE @login_id INT;
SELECT @login_id = id FROM dbo.user_login
WHERE userid = @super_admin_userid AND UPPER(LTRIM(RTRIM(userrole))) = 'ADM';
IF @login_id IS NULL
    THROW 50112, 'The selected account is not an existing ADM account.', 1;

SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM dbo.admin_scope_assignment WITH (UPDLOCK, HOLDLOCK)
               WHERE user_login_id = @login_id AND admin_role = 'SUPER_ADMIN' AND is_active = 1)
BEGIN
    INSERT INTO dbo.admin_scope_assignment (user_login_id, admin_role, created_by)
    VALUES (@login_id, 'SUPER_ADMIN', @login_id);
    INSERT INTO dbo.admin_audit (actor_user_login_id, target_user_login_id, action)
    VALUES (@login_id, @login_id, 'BOOTSTRAP_SUPER_ADMIN');
END;
COMMIT TRANSACTION;
GO
