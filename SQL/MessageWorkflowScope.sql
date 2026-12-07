USE [NotificationDB];
GO

/*
  Scoped Maker / Checker / Approver assignments.
  Each assignment points at an existing admin_scope_assignment row, so
  different logins can work within one Group or Subgroup Admin scope.
*/
IF OBJECT_ID(N'dbo.message_workflow_assignment', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.message_workflow_assignment
    (
        workflow_assignment_id BIGINT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_message_workflow_assignment PRIMARY KEY,
        admin_assignment_id BIGINT NOT NULL,
        user_login_id INT NOT NULL,
        workflow_role VARCHAR(10) NOT NULL,
        is_active BIT NOT NULL CONSTRAINT DF_message_workflow_active DEFAULT (1),
        created_by INT NOT NULL,
        created_at DATETIME2(0) NOT NULL CONSTRAINT DF_message_workflow_created DEFAULT SYSUTCDATETIME(),
        updated_by INT NULL,
        updated_at DATETIME2(0) NULL,
        CONSTRAINT CK_message_workflow_role CHECK (workflow_role IN ('MKR', 'CKR', 'APR'))
    );

    CREATE UNIQUE INDEX UX_message_workflow_active_user_role
        ON dbo.message_workflow_assignment(admin_assignment_id, user_login_id, workflow_role)
        WHERE is_active = 1;
    CREATE INDEX IX_message_workflow_user
        ON dbo.message_workflow_assignment(user_login_id, workflow_role, is_active)
        INCLUDE (admin_assignment_id);
END;
GO

/* Existing group/subgroup admin accounts are the Approvers for their own scopes. */
INSERT INTO dbo.message_workflow_assignment
    (admin_assignment_id, user_login_id, workflow_role, created_by)
SELECT s.admin_assignment_id, s.user_login_id, 'APR', COALESCE(s.created_by, s.user_login_id)
FROM dbo.admin_scope_assignment s
INNER JOIN dbo.user_login l ON l.id = s.user_login_id
WHERE s.is_active = 1
  AND s.admin_role IN ('GROUP_ADMIN', 'SUBGROUP_ADMIN')
  AND UPPER(LTRIM(RTRIM(l.userrole))) IN ('GADM', 'SADM')
  AND NOT EXISTS
      (SELECT 1 FROM dbo.message_workflow_assignment existing
       WHERE existing.admin_assignment_id = s.admin_assignment_id
         AND existing.workflow_role = 'APR' AND existing.is_active = 1)
  AND NOT EXISTS
      (SELECT 1 FROM dbo.message_workflow_assignment existing
       WHERE existing.user_login_id = s.user_login_id AND existing.is_active = 1);
GO

IF COL_LENGTH(N'dbo.tbl_MessageCampaign', N'AdminAssignmentId') IS NULL
    ALTER TABLE dbo.tbl_MessageCampaign ADD AdminAssignmentId BIGINT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.tbl_MessageCampaign') AND name = N'IX_MessageCampaign_AdminAssignment_Status')
    CREATE INDEX IX_MessageCampaign_AdminAssignment_Status
        ON dbo.tbl_MessageCampaign(AdminAssignmentId, CampaignStatus, CampaignId DESC);
GO

/*
  Reviewer assignment is explicit: map existing CKR/APR logins to each scope.
  The caller must supply the admin_assignment_id and selected user_login_id.
*/
CREATE OR ALTER PROCEDURE dbo.sp_message_workflow_assign
    @admin_assignment_id BIGINT,
    @user_login_id INT,
    @workflow_role VARCHAR(10),
    @actor_user_login_id INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @workflow_role NOT IN ('CKR', 'APR')
        THROW 50300, 'Invalid workflow role.', 1;

    IF NOT EXISTS
    (
        SELECT 1
        FROM dbo.admin_scope_assignment s
        JOIN dbo.user_login l ON l.id = @user_login_id
          AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), l.islock)))), 'N') NOT IN ('Y', '1')
        WHERE s.admin_assignment_id = @admin_assignment_id
          AND s.is_active = 1
          AND ((@workflow_role = 'MKR' AND s.user_login_id = @user_login_id)
            OR (@workflow_role = 'CKR' AND UPPER(LTRIM(RTRIM(l.userrole))) IN ('CKR', 'CHECKER'))
            OR (@workflow_role = 'APR' AND UPPER(LTRIM(RTRIM(l.userrole))) IN ('APR', 'APPROVER')))
    )
        THROW 50301, 'User or admin scope is invalid for the selected workflow role.', 1;

    IF NOT EXISTS
    (
        SELECT 1 FROM dbo.admin_scope_assignment
        WHERE admin_assignment_id = @admin_assignment_id
          AND is_active = 1
          AND (user_login_id = @actor_user_login_id OR EXISTS
              (SELECT 1 FROM dbo.admin_scope_assignment actor_scope
               WHERE actor_scope.user_login_id = @actor_user_login_id
                 AND actor_scope.admin_role = 'SUPER_ADMIN' AND actor_scope.is_active = 1)
            OR (admin_role = 'SUBGROUP_ADMIN' AND EXISTS
                (SELECT 1 FROM dbo.admin_scope_assignment parent_scope
                 WHERE parent_scope.user_login_id = @actor_user_login_id AND parent_scope.admin_role = 'GROUP_ADMIN'
                   AND parent_scope.is_active = 1 AND parent_scope.portal_id = dbo.admin_scope_assignment.portal_id)))
    )
        THROW 50302, 'Not authorized to assign workflow roles for this scope.', 1;

    BEGIN TRANSACTION;
    -- Serialize assignments and prohibit sharing a reviewer across scopes or roles.
    DECLARE @locked_user INT;
    SELECT @locked_user = id FROM dbo.user_login WITH (UPDLOCK, HOLDLOCK) WHERE id = @user_login_id;
    IF EXISTS (SELECT 1 FROM dbo.message_workflow_assignment WITH (UPDLOCK, HOLDLOCK)
               WHERE user_login_id = @user_login_id AND is_active = 1
                 AND (admin_assignment_id <> @admin_assignment_id OR workflow_role <> @workflow_role))
        THROW 50303, 'This reviewer is already assigned to another workflow scope or role.', 1;
    UPDATE dbo.message_workflow_assignment
       SET is_active = 0, updated_by = @actor_user_login_id, updated_at = SYSUTCDATETIME()
     WHERE admin_assignment_id = @admin_assignment_id
       AND workflow_role = @workflow_role
       AND is_active = 1;

    INSERT INTO dbo.message_workflow_assignment
        (admin_assignment_id, user_login_id, workflow_role, created_by)
    VALUES (@admin_assignment_id, @user_login_id, @workflow_role, @actor_user_login_id);
    COMMIT TRANSACTION;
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

/* Existing campaign ownership is intentionally left NULL until reviewed and mapped. */
IF COL_LENGTH(N'dbo.tbl_BroadCastMessage', N'AdminAssignmentId') IS NULL
    ALTER TABLE dbo.tbl_BroadCastMessage ADD AdminAssignmentId BIGINT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.message_workflow_assignment') AND name = 'UX_workflow_active_person')
    CREATE UNIQUE INDEX UX_workflow_active_person ON dbo.message_workflow_assignment(user_login_id) WHERE is_active = 1;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.message_workflow_assignment') AND name = 'UX_workflow_active_role')
    CREATE UNIQUE INDEX UX_workflow_active_role ON dbo.message_workflow_assignment(admin_assignment_id, workflow_role) WHERE is_active = 1;
GO

CREATE OR ALTER FUNCTION dbo.fn_message_scope_access(@actor NVARCHAR(100), @scope BIGINT, @role VARCHAR(10))
RETURNS BIT
AS
BEGIN
    IF @role IS NULL AND EXISTS (
        SELECT 1 FROM dbo.admin_scope_assignment s JOIN dbo.user_login l ON l.id = s.user_login_id
        WHERE l.userid = @actor AND s.admin_role = 'SUPER_ADMIN' AND s.is_active = 1
          AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), l.islock)))), 'N') NOT IN ('Y', '1'))
        RETURN 1;
    IF EXISTS (
        SELECT 1 FROM dbo.message_workflow_assignment w
        JOIN dbo.admin_scope_assignment s ON s.admin_assignment_id = w.admin_assignment_id
        JOIN dbo.user_login l ON l.id = w.user_login_id
        JOIN dbo.user_login owner ON owner.id = s.user_login_id
        LEFT JOIN dbo.mst_portal p ON p.portal_id = s.portal_id
        LEFT JOIN dbo.UserType u ON u.ID = s.user_type_row_id AND u.Portal_ID = s.portal_id
        WHERE l.userid = @actor AND w.admin_assignment_id = @scope AND w.is_active = 1 AND s.is_active = 1
          AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), l.islock)))), 'N') NOT IN ('Y', '1')
          AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), owner.islock)))), 'N') NOT IN ('Y', '1')
          AND (s.portal_id IS NULL OR p.is_active = 'Y')
          AND (s.user_type_row_id IS NULL OR u.IsActive = 'Y')
          AND (@role IS NULL OR w.workflow_role = @role)) RETURN 1;
    RETURN 0;
END;
GO
