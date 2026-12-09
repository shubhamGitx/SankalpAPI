
USE [NotificationDB];
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

-- 1. mst_Designation
CREATE TABLE [dbo].[mst_Designation]
(
    [DesignationId] INT IDENTITY(1,1) NOT NULL,
    [DesignationName] NVARCHAR(100) NOT NULL,
    [portal_id] BIGINT NULL,
    [IsActive] CHAR(1) NOT NULL,
    [CreatedAt] DATETIME2(7) NOT NULL
);
GO

SET IDENTITY_INSERT [dbo].[mst_Designation] ON;
GO

INSERT INTO [dbo].[mst_Designation]
([DesignationId], [DesignationName], [portal_id], [IsActive], [CreatedAt])
VALUES
(1, N'DDG & SIO', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(2, N'ASO', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(3, N'Developer', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(4, N'Distirct Rollout Manager', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(5, N'Driver', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(6, N'Help Desk', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(7, N'JSA', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(8, N'Mobile Application Developer', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(9, N'MTS', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(10, N'Network Administrator', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(11, N'Network Engineer', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(12, N'PA', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(13, N'PROGRAMMER', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(14, N'Scientist-B', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(15, N'Scientist-C', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(16, N'Scientist-D', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(17, N'Scientist-E', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(18, N'Scientist-F', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(19, N'Senior Developer', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(20, N'SO', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(21, N'SOE-SB', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(22, N'Sotware Devloper', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(23, N'Sr. Network Administrator', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(24, N'Sr.Network Engineer', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(25, N'SSA', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(26, N'STA-A', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(27, N'STA-B', NULL, 'Y', '2026-12-03T16:52:58.2701763'),
(28, N'System Administrator', NULL, 'Y', '2026-12-03T16:52:58.2701763');
GO

SET IDENTITY_INSERT [dbo].[mst_Designation] OFF;
GO


-- 2. mst_EmployeeList
CREATE TABLE [dbo].[mst_EmployeeList]
(
    [emp_id] BIGINT IDENTITY(1,1) NOT NULL,
    [emp_code] VARCHAR(20) NULL,
    [portal_id] BIGINT NULL,
    [userType_id] BIGINT NULL,
    [user_category_id] INT NULL,
    [Designationid] INT NULL,
    [emp_Name] NVARCHAR(150) NOT NULL,
    [Mobilenumber] VARCHAR(15) NULL,
    [Email_id] VARCHAR(150) NULL,
    [UserRole] VARCHAR(50) NULL,
    [UserLevel] CHAR(3) NULL,
    [Dist_code] INT NULL,
    [block_code] INT NULL,
    [Panchayat_Code] INT NULL,
    [Area_type] CHAR(1) NULL,
    [place_of_posting] NVARCHAR(200) NULL,
    [Created_By] INT NULL,
    [Created_date] DATETIME NULL,
    [Created_ip] VARCHAR(45) NULL,
    [Updated_By] INT NULL,
    [Updated_Date] DATETIME NULL,
    [Updated_ip] VARCHAR(45) NULL,
    [is_active] CHAR(1) NOT NULL
);
GO


-- 3. mst_UserCategory
CREATE TABLE [dbo].[mst_UserCategory]
(
    [user_category_id] INT IDENTITY(1,1) NOT NULL,
    [category_name] VARCHAR(50) NOT NULL,
    [category_name_hn] NVARCHAR(50) NOT NULL,
    [category_code] VARCHAR(20) NOT NULL,
    [description] VARCHAR(200) NULL,
    [is_active] CHAR(1) NOT NULL,
    [Created_By] INT NULL,
    [Created_Date] DATETIME NOT NULL,
    [Created_ip] VARCHAR(45) NULL,
    [Updated_By] INT NULL,
    [Updated_Date] DATETIME NULL,
    [Updated_ip] VARCHAR(45) NULL
);
GO

SET IDENTITY_INSERT [dbo].[mst_UserCategory] ON;
GO

INSERT INTO [dbo].[mst_UserCategory]
(
    [user_category_id], [category_name], [category_name_hn],
    [category_code], [description], [is_active],
    [Created_By], [Created_Date], [Created_ip],
    [Updated_By], [Updated_Date], [Updated_ip]
)
VALUES
(1, 'Government', N'सरकारी', 'GOVT', 'Government Employee', 'Y',
 NULL, '2026-12-09T15:28:25.077', NULL, NULL, NULL, NULL),
(2, 'Outsource', N'आउटसोर्स', 'OUTSOURCE', 'Outsourced Employee', 'Y',
 NULL, '2026-12-09T15:28:25.077', NULL, NULL, NULL, NULL);
GO

SET IDENTITY_INSERT [dbo].[mst_UserCategory] OFF;
GO


-- 4. mst_UserLevel
CREATE TABLE [dbo].[mst_UserLevel]
(
    [UserLevel_id] INT IDENTITY(1,1) NOT NULL,
    [UserLevel_Name] VARCHAR(50) NOT NULL,
    [UserLevel_Name_hn] NVARCHAR(50) NOT NULL,
    [UserLevel_Code] CHAR(1) NOT NULL,
    [description] VARCHAR(200) NULL,
    [is_active] CHAR(1) NOT NULL,
    [Created_By] INT NULL,
    [Created_Date] DATETIME NOT NULL,
    [Created_ip] VARCHAR(45) NULL,
    [Updated_By] INT NULL,
    [Updated_Date] DATETIME NULL,
    [Updated_ip] VARCHAR(45) NULL
);
GO

SET IDENTITY_INSERT [dbo].[mst_UserLevel] ON;
GO

INSERT INTO [dbo].[mst_UserLevel]
(
    [UserLevel_id], [UserLevel_Name], [UserLevel_Name_hn],
    [UserLevel_Code], [description], [is_active],
    [Created_By], [Created_Date], [Created_ip],
    [Updated_By], [Updated_Date], [Updated_ip]
)
VALUES
(1, 'State', N'राजकीय', 'S', 'State Level User', '1',
 NULL, '2026-12-09T15:34:22.183', NULL, NULL, NULL, NULL),
(2, 'District', N'ज़िला', 'D', 'District Level User', '1',
 NULL, '2026-12-09T15:34:22.183', NULL, NULL, NULL, NULL),
(3, 'Block', N'प्रखंड', 'B', 'Block Level User', '1',
 NULL, '2026-12-09T15:34:22.183', NULL, NULL, NULL, NULL),
(4, 'Panchayat', N'पंचायत', 'P', 'Panchayat Level User', '1',
 NULL, '2026-12-09T15:34:22.183', NULL, NULL, NULL, NULL);
GO

SET IDENTITY_INSERT [dbo].[mst_UserLevel] OFF;
GO
