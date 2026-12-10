USE [NotificationDB];
GO

IF OBJECT_ID(N'dbo.admin_scope_assignment', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.admin_scope_assignment', N'coordinator_officer_id') IS NULL
    ALTER TABLE dbo.admin_scope_assignment ADD coordinator_officer_id BIGINT NULL;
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
      AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), l.islock)))), 'N') NOT IN ('Y', '1');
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

CREATE OR ALTER PROCEDURE dbo.sp_admin_coordinators_for_portal
    @portal_id BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT DISTINCT
           CONVERT(BIGINT, o.officer_id) AS officer_id,
           COALESCE(CONVERT(VARCHAR(50), o.employee_code), '') AS ec,
           o.officer_name,
           o.designation,
           o.place_of_posting,
           CONVERT(VARCHAR(30), o.mobile_no) AS mobile_no,
           o.email_address
    FROM dbo.officer_group_assignment AS a
    INNER JOIN dbo.v_employee_officer AS o ON o.officer_id = a.officer_id
    WHERE a.portal_id = @portal_id
      AND UPPER(LTRIM(RTRIM(ISNULL(a.is_active, 'Y')))) IN ('Y', '1')
      AND UPPER(LTRIM(RTRIM(ISNULL(o.isActive, 'Y')))) = 'Y'
      AND o.district_code = 230
      AND UPPER(LTRIM(RTRIM(o.[type]))) = 'NICBSU'
      AND o.designation_id NOT IN (9, 5, 7, 25)
    ORDER BY officer_name, officer_id;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_admin_create_account
    @actor VARCHAR(100), @userid VARCHAR(20), @username VARCHAR(50),
    @password_hash NVARCHAR(500), @admin_role VARCHAR(20),
    @portal_id BIGINT, @coordinator_officer_id BIGINT, @user_type_row_id BIGINT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @actor_id INT;
    SELECT @actor_id = id FROM dbo.user_login WHERE userid = @actor
      AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), islock)))), 'N') NOT IN ('Y', '1');
    IF @actor_id IS NULL THROW 50200, 'Not authorized.', 1;
    IF @admin_role NOT IN ('GROUP_ADMIN', 'SUBGROUP_ADMIN') THROW 50201, 'Invalid admin role.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.mst_portal WHERE portal_id = @portal_id AND is_active = 'Y')
        THROW 50202, 'Active group not found.', 1;
    IF @admin_role = 'SUBGROUP_ADMIN' AND @coordinator_officer_id IS NULL
        THROW 50206, 'A coordinator is required when creating a subgroup administrator.', 1;
    IF @coordinator_officer_id IS NOT NULL AND NOT EXISTS
       (SELECT 1 FROM dbo.officer_group_assignment a
        JOIN dbo.v_employee_officer o ON o.officer_id = a.officer_id
        WHERE a.portal_id = @portal_id AND a.officer_id = @coordinator_officer_id
          AND UPPER(LTRIM(RTRIM(ISNULL(a.is_active, 'Y')))) IN ('Y', '1')
          AND UPPER(LTRIM(RTRIM(ISNULL(o.isActive, 'Y')))) = 'Y')
        THROW 50206, 'Select an active coordinator assigned to the selected group.', 1;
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
    INSERT INTO dbo.user_login(userid, username, [password], userrole, contactno, islock, ischangepassword, created_date, createdby)
    VALUES (@userid, @username, @password_hash,
            CASE WHEN @admin_role = 'GROUP_ADMIN' THEN 'GADM' ELSE 'SADM' END,
            (SELECT mobile_no FROM dbo.v_employee_officer WHERE officer_id = @coordinator_officer_id),
            'N', 'N', GETUTCDATE(), @actor);
    DECLARE @new_id INT = SCOPE_IDENTITY();
    INSERT INTO dbo.admin_scope_assignment(user_login_id, admin_role, portal_id, user_type_row_id, coordinator_officer_id, created_by)
    VALUES (@new_id, @admin_role, @portal_id, @user_type_row_id, @coordinator_officer_id, @actor_id);
    DECLARE @admin_assignment_id BIGINT = SCOPE_IDENTITY();
    -- The group/subgroup admin account is the Approver for its own scope.
    INSERT INTO dbo.message_workflow_assignment
        (admin_assignment_id, user_login_id, workflow_role, created_by)
    VALUES (@admin_assignment_id, @new_id, 'APR', @actor_id);
    INSERT INTO dbo.admin_audit(actor_user_login_id, target_user_login_id, action, portal_id, user_type_row_id)
    VALUES (@actor_id, @new_id, 'CREATE_ADMIN', @portal_id, @user_type_row_id);
    COMMIT TRANSACTION;
END;
GO
