USE [NotificationDB];
GO

CREATE TABLE dbo.master_user_role
(
    user_role_id BIGINT NOT NULL,
    role_code VARCHAR(50) NOT NULL,
    role_name NVARCHAR(100) NOT NULL,
    is_active BIT NOT NULL
        CONSTRAINT DF_master_user_role_is_active DEFAULT (1),
    lang_code SMALLINT NOT NULL,
    CONSTRAINT PK_master_user_role PRIMARY KEY (user_role_id, lang_code)
);
GO

-- lang_code: 1 = English, 2 = Hindi.
-- Confirm the meaning of MOB before using this seed data.
INSERT INTO dbo.master_user_role
    (user_role_id, role_code, role_name, is_active, lang_code)
VALUES
    (1, 'ADM', N'Administrator', 1, 1),
    (1, 'ADM', N'प्रशासक', 1, 2),
    (2, 'MOB', N'Mobile User', 1, 1),
    (2, 'MOB', N'मोबाइल उपयोगकर्ता', 1, 2),
    (3, 'MKR', N'Maker', 1, 1),
    (3, 'MKR', N'मेकर', 1, 2),
    (4, 'CKR', N'Checker', 1, 1),
    (4, 'CKR', N'चेकर', 1, 2),
    (5, 'APR', N'Approver', 1, 1),
    (5, 'APR', N'अनुमोदक', 1, 2);
GO

SELECT *
FROM dbo.master_user_role
ORDER BY user_role_id ASC, lang_code ASC;
GO
