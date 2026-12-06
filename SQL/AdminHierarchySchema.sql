USE [NotificationDB];
GO

-- Validate legacy data before enforcing the subgroup's identity and parent.
IF EXISTS (SELECT ID FROM dbo.UserType GROUP BY ID HAVING COUNT(*) > 1)
    THROW 50100, 'Duplicate UserType.ID values must be corrected first.', 1;
IF EXISTS (SELECT 1 FROM dbo.UserType WHERE ID IS NULL)
    THROW 50101, 'Null UserType.ID values must be corrected first.', 1;
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

-- Admin scope and audit rows are intentionally not foreign-key constrained during development.
DECLARE @dropAdminForeignKeys NVARCHAR(MAX) = N'';
SELECT @dropAdminForeignKeys = @dropAdminForeignKeys +
    N'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(parent_object_id)) + N'.' +
    QUOTENAME(OBJECT_NAME(parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(name) + N';' + CHAR(13)
FROM sys.foreign_keys
WHERE parent_object_id IN (OBJECT_ID(N'dbo.admin_scope_assignment'), OBJECT_ID(N'dbo.admin_audit'));
IF @dropAdminForeignKeys <> N'' EXEC sys.sp_executesql @dropAdminForeignKeys;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.UserType') AND name = N'UX_UserType_ID_Portal')
    CREATE UNIQUE INDEX UX_UserType_ID_Portal ON dbo.UserType (ID, Portal_ID);

IF OBJECT_ID(N'dbo.admin_scope_assignment', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.admin_scope_assignment
    (
        admin_assignment_id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_admin_scope_assignment PRIMARY KEY,
        user_login_id INT NOT NULL,
        admin_role VARCHAR(20) NOT NULL,
        portal_id BIGINT NULL,
        user_type_row_id BIGINT NULL,
        coordinator_officer_id BIGINT NULL,
        is_active BIT NOT NULL CONSTRAINT DF_admin_scope_active DEFAULT (1),
        created_by INT NOT NULL,
        created_at DATETIME2(0) NOT NULL CONSTRAINT DF_admin_scope_created DEFAULT SYSUTCDATETIME(),
        updated_by INT NULL,
        updated_at DATETIME2(0) NULL,
        CONSTRAINT CK_admin_scope_role CHECK
        (
            (admin_role = 'SUPER_ADMIN' AND portal_id IS NULL AND user_type_row_id IS NULL) OR
            (admin_role = 'GROUP_ADMIN' AND portal_id IS NOT NULL AND user_type_row_id IS NULL) OR
            (admin_role = 'SUBGROUP_ADMIN' AND portal_id IS NOT NULL AND user_type_row_id IS NOT NULL)
        )
    );
    CREATE UNIQUE INDEX UX_admin_scope_active ON dbo.admin_scope_assignment
        (user_login_id, admin_role, portal_id, user_type_row_id) WHERE is_active = 1;
END;

IF OBJECT_ID(N'dbo.admin_audit', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.admin_audit
    (
        audit_id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_admin_audit PRIMARY KEY,
        actor_user_login_id INT NOT NULL,
        target_user_login_id INT NULL,
        action VARCHAR(50) NOT NULL,
        portal_id BIGINT NULL,
        user_type_row_id BIGINT NULL,
        occurred_at DATETIME2(0) NOT NULL CONSTRAINT DF_admin_audit_occurred DEFAULT SYSUTCDATETIME()
    );
END;

COMMIT TRANSACTION;
GO
