USE [NotificationDB];
GO

CREATE OR ALTER PROCEDURE dbo.sp_get_nic_officers
    @user_id VARCHAR(100),
    @is_admin BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    SET @is_admin = 0;
    IF EXISTS (SELECT 1 FROM dbo.user_login
               WHERE userid = @user_id AND UPPER(LTRIM(RTRIM(userrole))) = 'ADM')
    BEGIN
        SET @is_admin = 1;
        SELECT CONVERT(bigint, officer_id) AS officer_id,
               COALESCE(CONVERT(varchar(50), employee_code), '') AS ec,
               officer_name, designation, place_of_posting,
               CONVERT(varchar(30), mobile_no) AS mobile_no, email_address
        FROM dbo.v_employee_officer
        ORDER BY officer_name, officer_id;
    END
END;
GO
