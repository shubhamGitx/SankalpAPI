USE [NotificationDB];
GO

IF EXISTS (SELECT 1 FROM sys.key_constraints
           WHERE parent_object_id = OBJECT_ID('dbo.officer_group_assignment')
             AND name = 'UQ_officer_group_assignment')
    ALTER TABLE dbo.officer_group_assignment DROP CONSTRAINT UQ_officer_group_assignment;

ALTER TABLE dbo.officer_group_assignment ALTER COLUMN user_type_row_id BIGINT NULL;
GO
