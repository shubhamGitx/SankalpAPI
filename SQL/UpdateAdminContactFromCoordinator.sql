USE [NotificationDB];
GO

/* Backfill blank contact numbers for existing Group/Subgroup Admins using
   the coordinator selected for that administrator's scope. */
UPDATE login
   SET login.contactno = officer.mobile_no
FROM dbo.user_login AS login
INNER JOIN dbo.admin_scope_assignment AS scope
    ON scope.user_login_id = login.id
INNER JOIN dbo.v_employee_officer AS officer
    ON officer.officer_id = scope.coordinator_officer_id
WHERE scope.admin_role IN ('GROUP_ADMIN', 'SUBGROUP_ADMIN')
  AND scope.is_active = 1
  AND UPPER(LTRIM(RTRIM(login.userrole))) IN ('GADM', 'SADM')
  AND NULLIF(LTRIM(RTRIM(CONVERT(VARCHAR(30), login.contactno))), '') IS NULL
  AND NULLIF(LTRIM(RTRIM(officer.mobile_no)), '') IS NOT NULL;
GO
