USE [NotificationDB];
GO

CREATE OR ALTER PROCEDURE dbo.sp_admin_scopes @userid VARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT a.admin_role, a.portal_id, a.user_type_row_id
    FROM dbo.admin_scope_assignment a
    JOIN dbo.user_login l ON l.id = a.user_login_id
    LEFT JOIN dbo.mst_portal p ON p.portal_id = a.portal_id
    LEFT JOIN dbo.UserType u ON u.ID = a.user_type_row_id AND u.Portal_ID = a.portal_id
    WHERE l.userid = @userid AND a.is_active = 1
      AND (a.portal_id IS NULL OR p.is_active = 'Y')
      AND (a.user_type_row_id IS NULL OR u.IsActive = 'Y')
      AND ISNULL(l.islock, 'N') <> 'Y';
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_admin_login_info @userid VARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT l.userid, l.username, l.userrole, l.contactno, l.[password], l.islock
    FROM dbo.user_login l
    WHERE l.userid = @userid AND l.userrole IN ('GADM', 'SADM');
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_admin_create_account
    @actor VARCHAR(100), @userid VARCHAR(20), @username VARCHAR(50),
    @password_hash NVARCHAR(500), @admin_role VARCHAR(20),
    @portal_id BIGINT, @user_type_row_id BIGINT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @actor_id INT;
    SELECT @actor_id = id FROM dbo.user_login WHERE userid = @actor AND ISNULL(islock, 'N') <> 'Y';
    IF @actor_id IS NULL THROW 50200, 'Not authorized.', 1;
    IF @admin_role NOT IN ('GROUP_ADMIN', 'SUBGROUP_ADMIN') THROW 50201, 'Invalid admin role.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.mst_portal WHERE portal_id = @portal_id AND is_active = 'Y')
        THROW 50202, 'Active group not found.', 1;
    IF @admin_role = 'GROUP_ADMIN' AND (@user_type_row_id IS NOT NULL OR NOT EXISTS
       (SELECT 1 FROM dbo.admin_scope_assignment WHERE user_login_id = @actor_id AND admin_role = 'SUPER_ADMIN' AND is_active = 1))
        THROW 50203, 'Only a super admin may create group administrators.', 1;
    IF @admin_role = 'SUBGROUP_ADMIN' AND (@user_type_row_id IS NULL OR NOT EXISTS
       (SELECT 1 FROM dbo.UserType WHERE ID = @user_type_row_id AND Portal_ID = @portal_id AND IsActive = 'Y') OR NOT EXISTS
       (SELECT 1 FROM dbo.admin_scope_assignment WHERE user_login_id = @actor_id AND is_active = 1 AND
        (admin_role = 'SUPER_ADMIN' OR (admin_role = 'GROUP_ADMIN' AND portal_id = @portal_id))))
        THROW 50204, 'Not authorized for this subgroup.', 1;
    BEGIN TRANSACTION;
    IF EXISTS (SELECT 1 FROM dbo.user_login WITH (UPDLOCK, HOLDLOCK) WHERE userid = @userid)
        THROW 50205, 'Login ID already exists.', 1;
    INSERT INTO dbo.user_login(userid, username, [password], userrole, islock, ischangepassword, created_date, createdby)
    VALUES (@userid, @username, @password_hash,
            CASE WHEN @admin_role = 'GROUP_ADMIN' THEN 'GADM' ELSE 'SADM' END,
            'N', 'N', GETUTCDATE(), @actor);
    DECLARE @new_id INT = SCOPE_IDENTITY();
    INSERT INTO dbo.admin_scope_assignment(user_login_id, admin_role, portal_id, user_type_row_id, created_by)
    VALUES (@new_id, @admin_role, @portal_id, @user_type_row_id, @actor_id);
    INSERT INTO dbo.admin_audit(actor_user_login_id, target_user_login_id, action, portal_id, user_type_row_id)
    VALUES (@actor_id, @new_id, 'CREATE_ADMIN', @portal_id, @user_type_row_id);
    COMMIT TRANSACTION;
END;
GO
