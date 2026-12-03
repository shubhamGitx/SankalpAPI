USE [NotificationDB];
GO

CREATE TABLE dbo.nic_officer
(
    officer_id BIGINT IDENTITY(1,1) NOT NULL
        CONSTRAINT PK_nic_officer PRIMARY KEY,
    ec VARCHAR(20) NOT NULL
        CONSTRAINT UQ_nic_officer_ec UNIQUE,
    officer_name NVARCHAR(150) NOT NULL,
    designation NVARCHAR(100) NULL,
    place_of_posting NVARCHAR(150) NULL,
    mobile_no VARCHAR(20) NULL,
    email_address VARCHAR(255) NULL
);
GO

INSERT INTO dbo.nic_officer
    (ec, officer_name, designation, place_of_posting, mobile_no, email_address)
VALUES
    ('3902', N'S.K. Shrivastava', N'DDG & SIO', N'Bihar State Centre', '9431432962', 'sk.shrivastava@nic.in'),
    ('4312', N'Ranjeet Kumar', N'Scientist-F', N'Bihar State Centre', '9868286567', 'ranjeet@nic.in'),
    ('4610', N'S.M. Hussain', N'Scientist-F', N'Bihar State Centre', '9473192598', 'sm.hussain@nic.in'),
    ('4806', N'Uma Prasad Mitra', N'Scientist-F', N'Bihar State Centre', '9431019612', 'up.mitra@nic.in');
GO

SELECT officer_id, ec, officer_name, designation, place_of_posting, mobile_no, email_address
FROM dbo.nic_officer
ORDER BY officer_id;
GO
