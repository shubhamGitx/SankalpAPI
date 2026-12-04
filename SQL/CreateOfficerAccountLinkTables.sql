USE [NotificationDB];
GO

-- Assignments must be confirmed by an administrator before linking.
CREATE TABLE dbo.officer_group_assignment
(
    assignment_id BIGINT IDENTITY(1,1) NOT NULL
        CONSTRAINT PK_officer_group_assignment PRIMARY KEY,
    officer_id BIGINT NOT NULL,  
    portal_id BIGINT NOT NULL,     
    user_type_row_id BIGINT NOT NULL,
    is_active BIT NOT NULL CONSTRAINT DF_officer_group_assignment_active DEFAULT (1),
    created_at DATETIME2(0) NOT NULL CONSTRAINT DF_officer_group_assignment_created DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT UQ_officer_group_assignment UNIQUE (officer_id, portal_id, user_type_row_id)
);
GO

CREATE TABLE dbo.officer_account_link
(
    link_id BIGINT IDENTITY(1,1) NOT NULL
        CONSTRAINT PK_officer_account_link PRIMARY KEY,
    assignment_id BIGINT NOT NULL,
    app_account_id NVARCHAR(100) NOT NULL,
    link_status VARCHAR(20) NOT NULL CONSTRAINT DF_officer_account_link_status DEFAULT ('PENDING'),
    requested_at DATETIME2(0) NOT NULL CONSTRAINT DF_officer_account_link_requested DEFAULT (SYSUTCDATETIME()),
    approved_at DATETIME2(0) NULL,
    approved_by NVARCHAR(100) NULL,
    CONSTRAINT FK_officer_account_link_assignment FOREIGN KEY (assignment_id)
        REFERENCES dbo.officer_group_assignment (assignment_id),
    CONSTRAINT UQ_officer_account_link UNIQUE (assignment_id, app_account_id),
    CONSTRAINT CK_officer_account_link_status CHECK (link_status IN ('PENDING', 'APPROVED', 'REJECTED', 'REVOKED')),
    CONSTRAINT CK_officer_account_link_approval CHECK
        (link_status <> 'APPROVED' OR (approved_at IS NOT NULL AND approved_by IS NOT NULL))
);
GO

