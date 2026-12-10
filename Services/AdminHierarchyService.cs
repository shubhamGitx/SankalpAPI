using System.Data;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using SankalpAPI.DTO;
using SankalpAPI.Helper;

namespace SankalpAPI.Services;

public record AdminScope(string Role, long? PortalId, long? SubgroupId);
public record AdminAccountSummary(
    long AdminAssignmentId,
    int UserLoginId,
    string UserId,
    string UserName,
    string AdminRole,
    long? PortalId,
    string? PortalName,
    long? SubgroupId,
    string? SubgroupName,
    long? CoordinatorOfficerId,
    string? CoordinatorName,
    bool IsActive,
    DateTime? CreatedAt);
public record AdminCoordinatorOption(long OfficerId, string Ec, string OfficerName,
    string? Designation, string? PlaceOfPosting, string? MobileNo, string? EmailAddress);
public record WorkflowOfficerOption(long OfficerId, string Ec, string OfficerName,
    string? Designation, string? DistrictCode, string? PlaceOfPosting,
    string? MobileNo, string? EmailAddress);
public record WorkflowOfficerAssignment(long OfficerId, string OfficerName, string WorkflowRole,
    string UserId, string? MobileNo);
public record WorkflowOfficerAssignmentResult(string UserId, bool Created);
public record MemberOfficerOption(long OfficerId, string EmployeeCode, string OfficerName,
    string? Designation, string? DistrictCode, string? PlaceOfPosting, string? MobileNo, string? EmailAddress);
public record ScopeMember(long AssignmentId, long OfficerId, string EmployeeCode, string OfficerName,
    string? Designation, string? DistrictCode, string? PlaceOfPosting, string? MobileNo,
    string? EmailAddress, DateTime? AssignedAt, List<long> UserTypeIds);
public record AddMemberPageData(string Role, long PortalId, string PortalName, string? SubgroupName,
    List<MemberOfficerOption> Officers, List<ScopeMember> Members);

public class AdminHierarchyService(clsDataAccess db)
{
    private const string InitialAdminPassword = "Admin@123456";

    public List<AdminScope> GetScopes(string userId)
    {
        const string sql = """
            SELECT a.admin_role, a.portal_id, a.user_type_row_id
            FROM dbo.admin_scope_assignment a
            JOIN dbo.user_login l ON l.id = a.user_login_id
            LEFT JOIN dbo.mst_portal p ON p.portal_id = a.portal_id
            LEFT JOIN dbo.UserType u ON u.ID = a.user_type_row_id AND u.Portal_ID = a.portal_id
            WHERE l.userid = @userid AND a.is_active = 1
              AND (a.portal_id IS NULL OR p.is_active = 'Y')
              AND (a.user_type_row_id IS NULL OR u.IsActive = 'Y')
              AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), l.islock)))), 'N') NOT IN ('Y', '1');
            """;
        var rows = db.GetDataTable(sql, [new SqlParameter("@userid", userId)]);
        return rows.Rows.Cast<DataRow>().Select(r => new AdminScope(r["admin_role"].ToString()!,
            r.IsNull("portal_id") ? null : Convert.ToInt64(r["portal_id"]),
            r.IsNull("user_type_row_id") ? null : Convert.ToInt64(r["user_type_row_id"]))).ToList();
    }

    public List<AdminAccountSummary> GetVisibleAccounts(string actor)
    {
        if (GetScopes(actor).Count == 0)
            throw new UnauthorizedAccessException("The current user has no active administrator scope.");

        const string query = """
            DECLARE @actor_id INT;
            SELECT TOP (1) @actor_id = id
            FROM dbo.user_login
            WHERE userid = @actor AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), islock)))), 'N') NOT IN ('Y', '1')
            ORDER BY id;

            SELECT a.admin_assignment_id, a.user_login_id, l.userid, l.username,
                   a.admin_role, a.portal_id, p.portal_name, a.user_type_row_id,
                   u.user_type_name, a.coordinator_officer_id, o.officer_name AS coordinator_name,
                   a.is_active, a.created_at
            FROM dbo.admin_scope_assignment a
            INNER JOIN dbo.user_login l ON l.id = a.user_login_id
            LEFT JOIN dbo.mst_portal p ON p.portal_id = a.portal_id
            LEFT JOIN dbo.UserType u ON u.ID = a.user_type_row_id AND u.Portal_ID = a.portal_id
            LEFT JOIN dbo.v_employee_officer o ON o.officer_id = a.coordinator_officer_id
            WHERE EXISTS
              (
                  SELECT 1
                  FROM dbo.admin_scope_assignment caller_scope
                  WHERE caller_scope.user_login_id = @actor_id
                    AND caller_scope.is_active = 1
                    AND
                    (
                        -- Super admins can see every administrator assignment, including their own row.
                        caller_scope.admin_role = 'SUPER_ADMIN'
                        OR (caller_scope.admin_role = 'GROUP_ADMIN'
                            AND a.admin_role IN ('GROUP_ADMIN', 'SUBGROUP_ADMIN')
                            AND a.portal_id = caller_scope.portal_id)
                        OR (caller_scope.admin_role = 'SUBGROUP_ADMIN'
                            AND a.admin_role = 'SUBGROUP_ADMIN'
                            AND a.user_login_id = @actor_id
                            AND a.portal_id = caller_scope.portal_id
                            AND a.user_type_row_id = caller_scope.user_type_row_id)
                    )
              )
            ORDER BY a.created_at DESC, a.admin_assignment_id DESC;
            """;

        var rows = db.GetDataTable(query, [new SqlParameter("@actor", actor)]);
        return rows.Rows.Cast<DataRow>().Select(r => new AdminAccountSummary(
            Convert.ToInt64(r["admin_assignment_id"]),
            Convert.ToInt32(r["user_login_id"]),
            r["userid"].ToString() ?? "",
            r["username"].ToString() ?? "",
            r["admin_role"].ToString() ?? "",
            r.IsNull("portal_id") ? null : Convert.ToInt64(r["portal_id"]),
            r.IsNull("portal_name") ? null : r["portal_name"].ToString(),
            r.IsNull("user_type_row_id") ? null : Convert.ToInt64(r["user_type_row_id"]),
            r.IsNull("user_type_name") ? null : r["user_type_name"].ToString(),
            r.IsNull("coordinator_officer_id") ? null : Convert.ToInt64(r["coordinator_officer_id"]),
            r.IsNull("coordinator_name") ? null : r["coordinator_name"].ToString(),
            !r.IsNull("is_active") && Convert.ToBoolean(r["is_active"]),
            r.IsNull("created_at") ? null : Convert.ToDateTime(r["created_at"]))).ToList();
    }

    public List<AdminCoordinatorOption> GetCoordinators(long portalId)
    {
        var rows = db.GetDataTableWithProc("dbo.sp_admin_coordinators_for_portal", [
            new SqlParameter("@portal_id", portalId)]);
        return rows.Rows.Cast<DataRow>().Select(r => new AdminCoordinatorOption(
            Convert.ToInt64(r["officer_id"]),
            r["ec"].ToString() ?? "",
            r["officer_name"].ToString() ?? "",
            r.IsNull("designation") ? null : r["designation"].ToString(),
            r.IsNull("place_of_posting") ? null : r["place_of_posting"].ToString(),
            r.IsNull("mobile_no") ? null : r["mobile_no"].ToString(),
            r.IsNull("email_address") ? null : r["email_address"].ToString())).ToList();
    }

    public List<WorkflowOfficerOption> GetWorkflowOfficerOptions(string actor, long adminAssignmentId)
    {
        var scope = GetVisibleAccounts(actor).SingleOrDefault(a => a.AdminAssignmentId == adminAssignmentId)
            ?? throw new UnauthorizedAccessException();
        if (!scope.PortalId.HasValue) throw new ArgumentException("A group-scoped administrator is required.");

        var rows = db.GetDataTableWithProc("dbo.sp_admin_workflow_officer_options", []);
        return rows.Rows.Cast<DataRow>().Select(r => new WorkflowOfficerOption(
            Convert.ToInt64(r["officer_id"]), r["ec"].ToString() ?? "", r["officer_name"].ToString() ?? "",
            r.IsNull("designation") ? null : r["designation"].ToString(),
            r.IsNull("district_code") ? null : r["district_code"].ToString(),
            r.IsNull("place_of_posting") ? null : r["place_of_posting"].ToString(),
            r.IsNull("mobile_no") ? null : r["mobile_no"].ToString(),
            r.IsNull("email_address") ? null : r["email_address"].ToString())).ToList();
    }

    public List<WorkflowOfficerAssignment> GetWorkflowOfficerAssignments(string actor, long adminAssignmentId)
    {
        if (!GetVisibleAccounts(actor).Any(a => a.AdminAssignmentId == adminAssignmentId))
            throw new UnauthorizedAccessException();
        const string sql = """
            SELECT a.officer_id, o.officer_name, a.workflow_role, COALESCE(l.userid, '') AS userid,
                   CONVERT(VARCHAR(30), o.mobile_no) AS mobile_no
            FROM dbo.message_workflow_officer_assignment a
            INNER JOIN dbo.v_employee_officer o ON o.officer_id = a.officer_id
            LEFT JOIN dbo.user_login l ON l.id = a.user_login_id
            WHERE a.admin_assignment_id = @scope AND a.is_active = 1
              AND a.workflow_role IN ('MKR', 'CKR')
            ORDER BY a.workflow_role, o.officer_name;
            """;
        var rows = db.GetDataTable(sql, [new SqlParameter("@scope", adminAssignmentId)]);
        return rows.Rows.Cast<DataRow>().Select(r => new WorkflowOfficerAssignment(
            Convert.ToInt64(r["officer_id"]), r["officer_name"].ToString() ?? "",
            r["workflow_role"].ToString() ?? "", r["userid"].ToString() ?? "",
            r.IsNull("mobile_no") ? null : r["mobile_no"].ToString())).ToList();
    }

    public WorkflowOfficerAssignmentResult AssignWorkflowOfficer(string actor, long adminAssignmentId, long officerId, string role)
    {
        if (officerId <= 0 || role is not ("MKR" or "CKR"))
            throw new ArgumentException("Select a NIC officer and a valid workflow role.");
        var actorRows = db.GetDataTable("SELECT id FROM dbo.user_login WHERE userid = @actor AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), islock)))), 'N') NOT IN ('Y', '1');",
            [new SqlParameter("@actor", actor)]);
        if (actorRows.Rows.Count != 1) throw new UnauthorizedAccessException();
        var visibleScope = GetVisibleAccounts(actor).SingleOrDefault(a => a.AdminAssignmentId == adminAssignmentId)
            ?? throw new UnauthorizedAccessException();
        var prefix = NormalizeLoginPrefix(visibleScope.SubgroupName ?? visibleScope.PortalName ?? "SCOPE");
        var userId = $"{prefix}_{role}";
        var hash = new PasswordHasher<UserDto>().HashPassword(new UserDto(), "Admin@123");
        var result = db.GetDataTableWithProc("dbo.sp_message_workflow_assign_officer", [
            new SqlParameter("@admin_assignment_id", adminAssignmentId),
            new SqlParameter("@officer_id", officerId),
            new SqlParameter("@workflow_role", role),
            new SqlParameter("@actor_user_login_id", Convert.ToInt32(actorRows.Rows[0]["id"])),
            new SqlParameter("@userid", userId),
            new SqlParameter("@password_hash", hash)]);
        if (result.Rows.Count == 0) throw new InvalidOperationException("The workflow account was not returned after assignment.");
        return new WorkflowOfficerAssignmentResult(result.Rows[0]["userid"].ToString() ?? userId,
            Convert.ToBoolean(result.Rows[0]["account_created"]));
    }

    private static string NormalizeLoginPrefix(string value)
    {
        var normalized = Regex.Replace(value.Trim().ToUpperInvariant(), "[^A-Z0-9]+", "_").Trim('_');
        if (normalized.Length == 0) normalized = "SCOPE";
        return normalized.Length > 16 ? normalized[..16] : normalized;
    }

    public AddMemberPageData GetAddMemberPage(string actor)
    {
        var scopes = GetScopes(actor).Where(s => s.Role is "GROUP_ADMIN" or "SUBGROUP_ADMIN").ToList();
        if (scopes.Count != 1 || !scopes[0].PortalId.HasValue)
            throw new UnauthorizedAccessException("An active group or subgroup administrator scope is required.");
        var scope = scopes[0];
        var portalId = scope.PortalId ?? throw new UnauthorizedAccessException("An active group scope is required.");

        const string namesSql = """
            SELECT p.portal_name, u.user_type_name, u.User_Type_ID
            FROM dbo.mst_portal p
            LEFT JOIN dbo.UserType u ON u.Portal_ID = p.portal_id AND u.ID = @subgroup_id
            WHERE p.portal_id = @portal_id;
            """;
        var names = db.GetDataTable(namesSql, [
            new SqlParameter("@portal_id", portalId),
            new SqlParameter("@subgroup_id", (object?)scope.SubgroupId ?? DBNull.Value)]);
        if (names.Rows.Count != 1) throw new InvalidOperationException("The assigned group or subgroup could not be found.");

        var officerRows = db.GetDataTableWithProc("dbo.sp_admin_scope_member_options", []);
        var officers = officerRows.Rows.Cast<DataRow>().Select(r => new MemberOfficerOption(
            Convert.ToInt64(r["officer_id"]), r["ec"].ToString() ?? "", r["officer_name"].ToString() ?? "",
            r.IsNull("designation") ? null : r["designation"].ToString(),
            r.IsNull("district_code") ? null : r["district_code"].ToString(),
            r.IsNull("place_of_posting") ? null : r["place_of_posting"].ToString(),
            r.IsNull("mobile_no") ? null : r["mobile_no"].ToString(),
            r.IsNull("email_address") ? null : r["email_address"].ToString())).ToList();

        var memberRows = scope.Role == "GROUP_ADMIN"
            ? db.GetDataTable("""
                WITH portal_members AS
                (
                    SELECT a.assignment_id, a.created_at, a.officer_id,
                           ROW_NUMBER() OVER
                           (PARTITION BY a.officer_id ORDER BY a.created_at DESC, a.assignment_id DESC) AS rn
                    FROM dbo.officer_group_assignment a
                    WHERE a.portal_id = @portal_id
                      AND UPPER(LTRIM(RTRIM(ISNULL(CONVERT(VARCHAR(10), a.is_active), 'Y')))) IN ('Y', '1')
                )
                SELECT a.assignment_id, CONVERT(BIGINT, o.officer_id) AS officer_id,
                       COALESCE(CONVERT(VARCHAR(50), o.employee_code), '') AS ec,
                       o.officer_name, o.designation,
                       CONVERT(VARCHAR(30), o.district_code) AS district_code,
                       o.place_of_posting, CONVERT(VARCHAR(30), o.mobile_no) AS mobile_no,
                       o.email_address, a.created_at
                FROM portal_members a
                INNER JOIN dbo.v_employee_officer o ON o.officer_id = a.officer_id
                WHERE a.rn = 1
                ORDER BY o.officer_name, o.officer_id;
                """, [new SqlParameter("@portal_id", portalId)])
            : db.GetDataTableWithProc("dbo.sp_admin_scope_member_list", [
                new SqlParameter("@actor", actor)]);
        var projectRows = db.GetDataTable("""
            SELECT DISTINCT officer_id, user_type_row_id
            FROM dbo.officer_group_assignment
            WHERE portal_id = @portal_id AND user_type_row_id IS NOT NULL
              AND UPPER(LTRIM(RTRIM(ISNULL(CONVERT(VARCHAR(10), is_active), 'Y')))) IN ('Y', '1')
              AND (@subgroup_id IS NULL OR user_type_row_id = @subgroup_id);
            """, [new SqlParameter("@portal_id", portalId),
                new SqlParameter("@subgroup_id", scope.Role == "SUBGROUP_ADMIN" ? names.Rows[0]["User_Type_ID"] : DBNull.Value)]);
        var projectsByOfficer = projectRows.Rows.Cast<DataRow>()
            .GroupBy(r => Convert.ToInt64(r["officer_id"]))
            .ToDictionary(g => g.Key, g => g.Select(r => Convert.ToInt64(r["user_type_row_id"])).Distinct().ToList());
        var members = memberRows.Rows.Cast<DataRow>().Select(r => new ScopeMember(
            Convert.ToInt64(r["assignment_id"]), Convert.ToInt64(r["officer_id"]), r["ec"].ToString() ?? "",
            r["officer_name"].ToString() ?? "", r.IsNull("designation") ? null : r["designation"].ToString(),
            r.IsNull("district_code") ? null : r["district_code"].ToString(),
            r.IsNull("place_of_posting") ? null : r["place_of_posting"].ToString(),
            r.IsNull("mobile_no") ? null : r["mobile_no"].ToString(),
            r.IsNull("email_address") ? null : r["email_address"].ToString(),
            r.IsNull("created_at") ? null : Convert.ToDateTime(r["created_at"]),
            projectsByOfficer.GetValueOrDefault(Convert.ToInt64(r["officer_id"])) ?? [])).ToList();

        return new AddMemberPageData(scope.Role, portalId, names.Rows[0]["portal_name"].ToString() ?? "",
            names.Rows[0].IsNull("user_type_name") ? null : names.Rows[0]["user_type_name"].ToString(),
            officers, members);
    }

    public void AddMember(string actor, long officerId)
    {
        if (officerId <= 0) throw new ArgumentException("Select a NIC officer.");
        db.GetDataTableWithProc("dbo.sp_admin_scope_add_member", [
            new SqlParameter("@actor", actor), new SqlParameter("@officer_id", officerId)]);
    }

    public (bool Managed, UserDto? User) Authenticate(string userId, string password)
    {
        const string loginSql = """
            SELECT TOP (2) l.userid, l.username, l.userrole, l.contactno, l.[password], l.islock
            FROM dbo.user_login l
            WHERE l.userid = @userid
              AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), l.islock)))), 'N') NOT IN ('Y', '1')
              AND
              (
                  UPPER(LTRIM(RTRIM(l.userrole))) IN ('GADM', 'SADM')
                  OR EXISTS
                  (
                      SELECT 1 FROM dbo.message_workflow_assignment w
                      WHERE w.user_login_id = l.id AND w.is_active = 1
                        AND w.workflow_role IN ('MKR', 'CKR', 'APR')
                  )
              )
            ORDER BY l.id;
            """;
        var table = db.GetDataTable(loginSql, [new SqlParameter("@userid", userId)]);
        if (table.Rows.Count == 0) return (false, null);
        if (table.Rows.Count != 1) return (true, null);
        var r = table.Rows[0];
        var managedRole = r["userrole"].ToString()?.Trim().ToUpperInvariant();
        if (managedRole is not ("GADM" or "SADM" or "MKR" or "CKR" or "APR"))
            return (false, null); // Legacy roles such as ADM must continue through sp_login.
        if (new[] { "Y", "1" }.Contains(r["islock"].ToString()?.Trim(), StringComparer.OrdinalIgnoreCase)) return (true, null);
        var user = new UserDto { UserID = r["userid"].ToString()!, Username = r["username"].ToString()!, UserRole = r["userrole"].ToString()!, Mobile = r["contactno"].ToString() ?? "" };
        PasswordVerificationResult check;
        try { check = new PasswordHasher<UserDto>().VerifyHashedPassword(user, r["password"].ToString() ?? "", password); }
        catch (FormatException) { return (true, null); }
        if (check == PasswordVerificationResult.Failed || (GetScopes(userId).Count == 0 && !HasWorkflowAccess(userId)))
            return (true, null);
        var workflowRole = db.GetDataTable("""
            SELECT TOP (1) workflow_role
            FROM dbo.message_workflow_assignment
            WHERE user_login_id = (SELECT id FROM dbo.user_login WHERE userid = @userid)
              AND is_active = 1
            ORDER BY CASE workflow_role WHEN 'APR' THEN 1 WHEN 'CKR' THEN 2 WHEN 'MKR' THEN 3 ELSE 4 END;
            """, [new SqlParameter("@userid", userId)]);
        if (workflowRole.Rows.Count == 1 && !workflowRole.Rows[0].IsNull("workflow_role"))
            user.UserRole = workflowRole.Rows[0]["workflow_role"].ToString()!;
        // Login authentication must not mutate legacy user_login status fields.
        return (true, user);
    }

    private bool HasWorkflowAccess(string userId) => db.GetDataTable("""
        SELECT TOP (1) 1
        FROM dbo.message_workflow_assignment w
        INNER JOIN dbo.admin_scope_assignment s ON s.admin_assignment_id = w.admin_assignment_id
        INNER JOIN dbo.user_login account ON account.id = w.user_login_id
        INNER JOIN dbo.user_login owner ON owner.id = s.user_login_id
        LEFT JOIN dbo.mst_portal p ON p.portal_id = s.portal_id
        LEFT JOIN dbo.UserType u ON u.ID = s.user_type_row_id AND u.Portal_ID = s.portal_id
        WHERE account.userid = @actor AND w.is_active = 1 AND s.is_active = 1
          AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), account.islock)))), 'N') NOT IN ('Y', '1')
          AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), owner.islock)))), 'N') NOT IN ('Y', '1')
          AND (s.portal_id IS NULL OR p.is_active = 'Y')
          AND (s.user_type_row_id IS NULL OR u.IsActive = 'Y');
        """, [new SqlParameter("@actor", userId)]).Rows.Count > 0;

    public bool IsManagedAdministrator(string userId) => db.GetDataTable(
        "SELECT 1 FROM dbo.user_login WHERE userid = @actor AND userrole IN ('GADM','SADM');",
        [new SqlParameter("@actor", userId)]).Rows.Count > 0;

    public bool IsManagedAccount(string userId) => db.GetDataTableWithProc("dbo.sp_admin_login_info", [new SqlParameter("@userid", userId)]).Rows.Count > 0;

    public void CreateAccount(string actor, CreateAdminRequest request)
    {
        var hash = new PasswordHasher<UserDto>().HashPassword(new UserDto(), InitialAdminPassword);
        db.GetDataTableWithProc("dbo.sp_admin_create_account", [
            new SqlParameter("@actor", actor), new SqlParameter("@userid", request.UserId.Trim()),
            new SqlParameter("@username", request.UserId.Trim()), new SqlParameter("@password_hash", hash),
            new SqlParameter("@admin_role", request.Role), new SqlParameter("@portal_id", request.PortalId),
            new SqlParameter("@coordinator_officer_id", (object?)request.CoordinatorOfficerId ?? DBNull.Value),
            new SqlParameter("@user_type_row_id", (object?)request.SubgroupId ?? DBNull.Value)]);
    }
}

public class CreateAdminRequest
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(20, MinimumLength = 3)] public string UserId { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Required] public string Role { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Range(1, long.MaxValue)] public long PortalId { get; set; }
    public long? CoordinatorOfficerId { get; set; }
    public long? SubgroupId { get; set; }
}
