USE [NotificationDB];
GO

CREATE TABLE dbo.officer_group_assignment
(
    assignment_id BIGINT IDENTITY(1,1),
    officer_id BIGINT NULL,
    portal_id BIGINT NULL,
    user_type_row_id BIGINT NULL,
    is_active BIT NULL,
    created_at DATETIME2(0) NULL
);
GO

CREATE TABLE dbo.officer_account_link
(
    link_id BIGINT IDENTITY(1,1),
    assignment_id BIGINT NULL,
    app_account_id NVARCHAR(100) NULL,
    link_status VARCHAR(20) NULL,
    requested_at DATETIME2(0) NULL,
    approved_at DATETIME2(0) NULL,
    approved_by NVARCHAR(100) NULL
);
GO

