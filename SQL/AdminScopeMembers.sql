USE [NotificationDB];
GO

IF OBJECT_ID(N'dbo.officer_group_assignment', N'U') IS NULL
    THROW 50500, 'The officer_group_assignment table must exist before managing scope members.', 1;
GO

/* If the earlier migration added user_type_id, fold it into the existing
   column and remove it. Otherwise convert legacy row IDs to User_Type_ID. */
IF COL_LENGTH(N'dbo.officer_group_assignment', N'user_type_id') IS NOT NULL
BEGIN
    UPDATE a
       SET user_type_id = mapped.User_Type_ID
    FROM dbo.officer_group_assignment a
    CROSS APPLY
    (
        SELECT TOP (1) u.User_Type_ID
        FROM dbo.UserType u
        WHERE u.Portal_ID = a.portal_id
          AND (u.ID = a.user_type_row_id OR u.User_Type_ID = a.user_type_row_id)
        ORDER BY CASE WHEN u.ID = a.user_type_row_id THEN 0 ELSE 1 END
    ) mapped
    WHERE a.user_type_id IS NULL
      AND a.user_type_row_id IS NOT NULL;

    UPDATE dbo.officer_group_assignment
       SET user_type_row_id = user_type_id
     WHERE user_type_id IS NOT NULL;

    ALTER TABLE dbo.officer_group_assignment DROP COLUMN user_type_id;
END
ELSE
BEGIN
    UPDATE a
       SET user_type_row_id = u.User_Type_ID
    FROM dbo.officer_group_assignment a
    INNER JOIN dbo.UserType u
        ON u.ID = a.user_type_row_id AND u.Portal_ID = a.portal_id
    WHERE a.user_type_row_id IS NOT NULL
      AND u.User_Type_ID <> a.user_type_row_id;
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
