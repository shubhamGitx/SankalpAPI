USE [NotificationDB];
GO

IF OBJECT_ID(N'dbo.admin_scope_assignment', N'U') IS NULL
    THROW 50400, 'Run AdminHierarchySchema.sql before configuring workflow officers.', 1;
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

IF OBJECT_ID(N'dbo.message_workflow_officer_assignment', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.message_workflow_officer_assignment
    (
        workflow_officer_assignment_id BIGINT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_message_workflow_officer_assignment PRIMARY KEY,
        admin_assignment_id BIGINT NOT NULL,
        officer_id BIGINT NOT NULL,
        user_login_id INT NULL,
        workflow_role VARCHAR(10) NOT NULL,
        is_active BIT NOT NULL CONSTRAINT DF_message_workflow_officer_active DEFAULT (1),
        created_by INT NOT NULL,
        created_at DATETIME2(0) NOT NULL CONSTRAINT DF_message_workflow_officer_created DEFAULT SYSUTCDATETIME(),
        updated_by INT NULL,
        updated_at DATETIME2(0) NULL,
        CONSTRAINT CK_message_workflow_officer_role CHECK (workflow_role IN ('MKR', 'CKR'))
    );
END;
GO

IF COL_LENGTH(N'dbo.message_workflow_officer_assignment', N'user_login_id') IS NULL
    ALTER TABLE dbo.message_workflow_officer_assignment ADD user_login_id INT NULL;
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.message_workflow_officer_assignment')
      AND name = N'UX_message_workflow_officer_active_role'
)
    CREATE UNIQUE INDEX UX_message_workflow_officer_active_role
        ON dbo.message_workflow_officer_assignment(admin_assignment_id, workflow_role)
        WHERE is_active = 1;
GO

IF OBJECT_ID(N'dbo.sp_message_workflow_assign_officers', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_message_workflow_assign_officers;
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

-- Maker/Checker accounts use the managed password-hash authentication path.
CREATE OR ALTER PROCEDURE dbo.sp_admin_login_info @userid VARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT l.userid, l.username, l.userrole, l.contactno, l.[password], l.islock
    FROM dbo.user_login l
    WHERE l.userid = @userid
      AND
      (
          l.userrole IN ('GADM', 'SADM')
          OR EXISTS
          (
              SELECT 1 FROM dbo.message_workflow_assignment w
              WHERE w.user_login_id = l.id AND w.is_active = 1
                AND w.workflow_role IN ('MKR', 'CKR', 'APR')
          )
      );
END;
GO
