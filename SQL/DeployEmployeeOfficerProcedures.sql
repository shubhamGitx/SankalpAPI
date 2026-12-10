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

CREATE OR ALTER PROCEDURE dbo.sp_get_nic_officers
    @user_id VARCHAR(100),
    @is_admin BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    SET @is_admin = 0;
    IF EXISTS (SELECT 1 FROM dbo.user_login
               WHERE userid = @user_id AND UPPER(LTRIM(RTRIM(userrole))) = 'ADM')
    BEGIN
        SET @is_admin = 1;
        SELECT CONVERT(bigint, officer_id) AS officer_id,
               COALESCE(CONVERT(varchar(50), employee_code), '') AS ec,
               officer_name, designation, place_of_posting,
               CONVERT(varchar(30), mobile_no) AS mobile_no, email_address
        FROM dbo.v_employee_officer
        ORDER BY officer_name, officer_id;
    END
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_admin_scope_member_options
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CONVERT(BIGINT, o.officer_id) AS officer_id,
           COALESCE(CONVERT(VARCHAR(50), o.employee_code), '') AS ec,
           o.officer_name,
           o.designation,
           CONVERT(VARCHAR(30), o.district_code) AS district_code,
           o.place_of_posting,
           CONVERT(VARCHAR(30), o.mobile_no) AS mobile_no,
           o.email_address
    FROM dbo.v_employee_officer o
    WHERE UPPER(LTRIM(RTRIM(ISNULL(CONVERT(VARCHAR(10), o.isActive), 'Y')))) IN ('Y', '1')
    ORDER BY o.officer_name, o.officer_id;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_admin_scope_member_list
    @actor VARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @actor_id INT, @scope_count INT, @portal_id BIGINT,
            @subgroup_row_id BIGINT, @subgroup_user_type_id BIGINT;
    SELECT @actor_id = id
    FROM dbo.user_login
    WHERE userid = @actor AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), islock)))), 'N') NOT IN ('Y', '1');
    IF @actor_id IS NULL THROW 50501, 'Not authorized.', 1;

    SELECT @scope_count = COUNT(*)
    FROM dbo.admin_scope_assignment
    WHERE user_login_id = @actor_id AND is_active = 1
      AND admin_role IN ('GROUP_ADMIN', 'SUBGROUP_ADMIN');
    IF @scope_count <> 1 THROW 50502, 'A single active group or subgroup scope is required.', 1;

    SELECT @portal_id = portal_id, @subgroup_row_id = user_type_row_id
    FROM dbo.admin_scope_assignment
    WHERE user_login_id = @actor_id AND is_active = 1
      AND admin_role IN ('GROUP_ADMIN', 'SUBGROUP_ADMIN');

    IF @subgroup_row_id IS NOT NULL
        SELECT @subgroup_user_type_id = User_Type_ID
        FROM dbo.UserType
        WHERE ID = @subgroup_row_id AND Portal_ID = @portal_id;

    IF @subgroup_row_id IS NOT NULL AND @subgroup_user_type_id IS NULL
        THROW 50506, 'The subgroup User_Type_ID could not be resolved.', 1;

    SELECT a.assignment_id,
           CONVERT(BIGINT, o.officer_id) AS officer_id,
           COALESCE(CONVERT(VARCHAR(50), o.employee_code), '') AS ec,
           o.officer_name,
           o.designation,
           CONVERT(VARCHAR(30), o.district_code) AS district_code,
           o.place_of_posting,
           CONVERT(VARCHAR(30), o.mobile_no) AS mobile_no,
           o.email_address,
           a.created_at
    FROM dbo.officer_group_assignment a
    INNER JOIN dbo.v_employee_officer o ON o.officer_id = a.officer_id
    WHERE a.portal_id = @portal_id
      AND ((@subgroup_user_type_id IS NULL AND a.user_type_row_id IS NULL)
           OR a.user_type_row_id = @subgroup_user_type_id)
      AND UPPER(LTRIM(RTRIM(ISNULL(CONVERT(VARCHAR(10), a.is_active), 'Y')))) IN ('Y', '1')
    ORDER BY o.officer_name, o.officer_id;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_admin_scope_add_member
    @actor VARCHAR(100),
    @officer_id BIGINT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @officer_id <= 0 THROW 50503, 'Select a valid NIC officer.', 1;

    DECLARE @actor_id INT, @scope_count INT, @portal_id BIGINT,
            @subgroup_row_id BIGINT, @subgroup_user_type_id BIGINT, @assignment_id BIGINT;
    SELECT @actor_id = id
    FROM dbo.user_login
    WHERE userid = @actor AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), islock)))), 'N') NOT IN ('Y', '1');
    IF @actor_id IS NULL THROW 50501, 'Not authorized.', 1;

    SELECT @scope_count = COUNT(*)
    FROM dbo.admin_scope_assignment
    WHERE user_login_id = @actor_id AND is_active = 1
      AND admin_role IN ('GROUP_ADMIN', 'SUBGROUP_ADMIN');
    IF @scope_count <> 1 THROW 50502, 'A single active group or subgroup scope is required.', 1;

    SELECT @portal_id = portal_id, @subgroup_row_id = user_type_row_id
    FROM dbo.admin_scope_assignment
    WHERE user_login_id = @actor_id AND is_active = 1
      AND admin_role IN ('GROUP_ADMIN', 'SUBGROUP_ADMIN');

    IF @subgroup_row_id IS NOT NULL
        SELECT @subgroup_user_type_id = User_Type_ID
        FROM dbo.UserType
        WHERE ID = @subgroup_row_id AND Portal_ID = @portal_id;

    IF @subgroup_row_id IS NOT NULL AND @subgroup_user_type_id IS NULL
        THROW 50506, 'The subgroup User_Type_ID could not be resolved.', 1;

    IF NOT EXISTS
    (
        SELECT 1 FROM dbo.v_employee_officer
        WHERE officer_id = @officer_id
          AND UPPER(LTRIM(RTRIM(ISNULL(CONVERT(VARCHAR(10), isActive), 'Y')))) IN ('Y', '1')
    )
        THROW 50504, 'Select an active NIC officer.', 1;

    BEGIN TRANSACTION;

    IF EXISTS
    (
        SELECT 1 FROM dbo.officer_group_assignment WITH (UPDLOCK, HOLDLOCK)
        WHERE officer_id = @officer_id AND portal_id = @portal_id
          AND ((@subgroup_user_type_id IS NULL AND user_type_row_id IS NULL)
               OR user_type_row_id = @subgroup_user_type_id)
          AND UPPER(LTRIM(RTRIM(ISNULL(CONVERT(VARCHAR(10), is_active), 'Y')))) IN ('Y', '1')
    )
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 50505, 'This officer is already a member of your scope.', 1;
    END;

    SELECT TOP (1) @assignment_id = assignment_id
    FROM dbo.officer_group_assignment WITH (UPDLOCK, HOLDLOCK)
    WHERE officer_id = @officer_id AND portal_id = @portal_id
      AND ((@subgroup_user_type_id IS NULL AND user_type_row_id IS NULL)
           OR user_type_row_id = @subgroup_user_type_id)
    ORDER BY assignment_id DESC;

    IF @assignment_id IS NULL
    BEGIN
        INSERT INTO dbo.officer_group_assignment
            (officer_id, portal_id, user_type_row_id, is_active, created_at)
        VALUES (@officer_id, @portal_id, @subgroup_user_type_id, 1, SYSUTCDATETIME());
    END
    ELSE
    BEGIN
        UPDATE dbo.officer_group_assignment
           SET user_type_row_id = @subgroup_user_type_id,
               is_active = 1,
               created_at = SYSUTCDATETIME()
         WHERE assignment_id = @assignment_id;
    END;

    COMMIT TRANSACTION;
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

CREATE OR ALTER PROCEDURE dbo.sp_admin_workflow_officer_options
AS
BEGIN
    SET NOCOUNT ON;

    SELECT DISTINCT
           CONVERT(BIGINT, o.officer_id) AS officer_id,
           COALESCE(CONVERT(VARCHAR(50), o.employee_code), '') AS ec,
           o.officer_name,
           o.designation,
           CONVERT(VARCHAR(30), o.district_code) AS district_code,
           o.place_of_posting,
           CONVERT(VARCHAR(30), o.mobile_no) AS mobile_no,
           o.email_address
    FROM dbo.officer_group_assignment AS a
    INNER JOIN dbo.v_employee_officer AS o ON o.officer_id = a.officer_id
    WHERE a.portal_id = 5
      AND UPPER(LTRIM(RTRIM(ISNULL(a.is_active, 'Y')))) IN ('Y', '1')
      AND UPPER(LTRIM(RTRIM(ISNULL(o.isActive, 'Y')))) = 'Y'
      AND o.district_code = 230
      AND UPPER(LTRIM(RTRIM(o.[type]))) = 'NICBSU'
      AND o.designation_id NOT IN (9, 5, 7, 25)
    ORDER BY officer_name, officer_id;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_message_workflow_assign_officer
    @admin_assignment_id BIGINT,
    @officer_id BIGINT,
    @workflow_role VARCHAR(10),
    @actor_user_login_id INT,
    @userid VARCHAR(20),
    @password_hash NVARCHAR(500)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @workflow_role NOT IN ('MKR', 'CKR')
        THROW 50401, 'Choose Maker or Checker.', 1;

    DECLARE @portal_id BIGINT;
    SELECT @portal_id = portal_id
    FROM dbo.admin_scope_assignment
    WHERE admin_assignment_id = @admin_assignment_id AND is_active = 1
      AND admin_role IN ('GROUP_ADMIN', 'SUBGROUP_ADMIN');
    IF @portal_id IS NULL
        THROW 50402, 'The selected administrator scope is not active.', 1;

    IF NOT EXISTS
    (
        SELECT 1
        FROM dbo.admin_scope_assignment target_scope
        WHERE target_scope.admin_assignment_id = @admin_assignment_id
          AND target_scope.is_active = 1
          AND EXISTS
          (
              SELECT 1 FROM dbo.admin_scope_assignment actor_scope
              WHERE actor_scope.user_login_id = @actor_user_login_id AND actor_scope.is_active = 1
                AND
                (
                    actor_scope.admin_role = 'SUPER_ADMIN'
                    OR (actor_scope.admin_role = 'GROUP_ADMIN'
                        AND actor_scope.portal_id = target_scope.portal_id
                        AND target_scope.admin_role IN ('GROUP_ADMIN', 'SUBGROUP_ADMIN'))
                    OR actor_scope.admin_assignment_id = target_scope.admin_assignment_id
                )
          )
    )
        THROW 50403, 'Not authorized to assign workflow officers for this scope.', 1;

    IF NOT EXISTS
    (
        SELECT 1
        FROM dbo.v_employee_officer o
        INNER JOIN dbo.officer_group_assignment a ON a.officer_id = o.officer_id
        WHERE o.officer_id = @officer_id
          AND a.portal_id = 5
          AND UPPER(LTRIM(RTRIM(ISNULL(a.is_active, 'Y')))) IN ('Y', '1')
          AND UPPER(LTRIM(RTRIM(ISNULL(o.isActive, 'Y')))) = 'Y'
          AND o.district_code = 230
          AND UPPER(LTRIM(RTRIM(o.[type]))) = 'NICBSU'
          AND o.designation_id NOT IN (9, 5, 7, 25)
    )
        THROW 50404, 'Select an active NIC officer.', 1;

    BEGIN TRANSACTION;
    DECLARE @user_login_id INT;
    DECLARE @username VARCHAR(50);
    DECLARE @mobile_no VARCHAR(30);
    DECLARE @actor_userid VARCHAR(100);
    DECLARE @account_created BIT = 0;

    SELECT @actor_userid = userid FROM dbo.user_login WHERE id = @actor_user_login_id;

    SELECT @username = LEFT(o.officer_name, 50),
           @mobile_no = CONVERT(VARCHAR(30), o.mobile_no)
    FROM dbo.v_employee_officer o WHERE o.officer_id = @officer_id;

    -- Reuse the existing account for this scope/role on officer changes.
    SELECT TOP (1) @user_login_id = a.user_login_id
    FROM dbo.message_workflow_officer_assignment a WITH (UPDLOCK, HOLDLOCK)
    WHERE a.admin_assignment_id = @admin_assignment_id
      AND a.workflow_role = @workflow_role
      AND a.user_login_id IS NOT NULL
    ORDER BY a.workflow_officer_assignment_id DESC;

    IF @user_login_id IS NULL
    BEGIN
        IF EXISTS (SELECT 1 FROM dbo.user_login WITH (UPDLOCK, HOLDLOCK) WHERE userid = @userid)
            THROW 50405, 'The generated workflow login ID is already used by another account. Change the scope name or resolve the duplicate login ID.', 1;

        INSERT INTO dbo.user_login
            (userid, username, [password], userrole, contactno, islock, ischangepassword, created_date, createdby)
        VALUES
            (@userid, @username, @password_hash,
             CASE WHEN @workflow_role = 'MKR' THEN 'MKR' ELSE 'CKR' END,
             @mobile_no, 'N', 'N', GETUTCDATE(), @actor_userid);

        SET @user_login_id = CONVERT(INT, SCOPE_IDENTITY());
        SET @account_created = 1;
    END
    ELSE
    BEGIN
        UPDATE dbo.user_login
           SET username = @username,
               contactno = @mobile_no,
               islock = 'N',
               userrole = CASE WHEN @workflow_role = 'MKR' THEN 'MKR' ELSE 'CKR' END
         WHERE id = @user_login_id;
        SET @userid = (SELECT userid FROM dbo.user_login WHERE id = @user_login_id);
    END;

    UPDATE dbo.message_workflow_officer_assignment
       SET is_active = 0, updated_by = @actor_user_login_id, updated_at = SYSUTCDATETIME()
     WHERE admin_assignment_id = @admin_assignment_id
       AND workflow_role = @workflow_role AND is_active = 1;

    INSERT INTO dbo.message_workflow_officer_assignment
        (admin_assignment_id, officer_id, user_login_id, workflow_role, created_by)
    VALUES (@admin_assignment_id, @officer_id, @user_login_id, @workflow_role, @actor_user_login_id);

    -- Keep the legacy access mapping used by campaign and broadcast APIs in sync.
    UPDATE dbo.message_workflow_assignment
       SET is_active = 0, updated_by = @actor_user_login_id, updated_at = SYSUTCDATETIME()
     WHERE admin_assignment_id = @admin_assignment_id
       AND workflow_role = @workflow_role AND is_active = 1;

    INSERT INTO dbo.message_workflow_assignment
        (admin_assignment_id, user_login_id, workflow_role, created_by)
    VALUES (@admin_assignment_id, @user_login_id, @workflow_role, @actor_user_login_id);

    COMMIT TRANSACTION;

    SELECT @userid AS userid, @account_created AS account_created;
END;
GO
