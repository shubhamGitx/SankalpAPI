using System.Data;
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
    bool IsActive,
    DateTime? CreatedAt);
public record AdminCoordinatorOption(long OfficerId, string Ec, string OfficerName,
    string? Designation, string? PlaceOfPosting, string? MobileNo, string? EmailAddress);

public class AdminHierarchyService(clsDataAccess db)
{
    private const string InitialAdminPassword = "Admin@123456";

    public List<AdminScope> GetScopes(string userId)
    {
        var rows = db.GetDataTableWithProc("dbo.sp_admin_scopes", [new SqlParameter("@userid", userId)]);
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
            WHERE userid = @actor AND ISNULL(islock, 'N') <> 'Y'
            ORDER BY id;

            SELECT a.admin_assignment_id, a.user_login_id, l.userid, l.username,
                   a.admin_role, a.portal_id, p.portal_name, a.user_type_row_id,
                   u.user_type_name, a.is_active, a.created_at
            FROM dbo.admin_scope_assignment a
            INNER JOIN dbo.user_login l ON l.id = a.user_login_id
            LEFT JOIN dbo.mst_portal p ON p.portal_id = a.portal_id
            LEFT JOIN dbo.UserType u ON u.ID = a.user_type_row_id AND u.Portal_ID = a.portal_id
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

    public (bool Managed, UserDto? User) Authenticate(string userId, string password)
    {
        var table = db.GetDataTableWithProc("dbo.sp_admin_login_info", [new SqlParameter("@userid", userId)]);
        if (table.Rows.Count == 0) return (false, null);
        if (table.Rows.Count != 1) return (true, null);
        var r = table.Rows[0];
        if (string.Equals(r["islock"].ToString(), "Y", StringComparison.OrdinalIgnoreCase)) return (true, null);
        var user = new UserDto { UserID = r["userid"].ToString()!, Username = r["username"].ToString()!, UserRole = r["userrole"].ToString()!, Mobile = r["contactno"].ToString() ?? "" };
        PasswordVerificationResult check;
        try { check = new PasswordHasher<UserDto>().VerifyHashedPassword(user, r["password"].ToString() ?? "", password); }
        catch (FormatException) { return (true, null); }
        return (true, check == PasswordVerificationResult.Failed || GetScopes(userId).Count == 0 ? null : user);
    }

    public bool IsManagedAccount(string userId) => db.GetDataTableWithProc("dbo.sp_admin_login_info", [new SqlParameter("@userid", userId)]).Rows.Count > 0;

    public void CreateAccount(string actor, CreateAdminRequest request)
    {
        var hash = new PasswordHasher<UserDto>().HashPassword(new UserDto(), InitialAdminPassword);
        db.GetDataTableWithProc("dbo.sp_admin_create_account", [
            new SqlParameter("@actor", actor), new SqlParameter("@userid", request.UserId.Trim()),
            new SqlParameter("@username", request.UserId.Trim()), new SqlParameter("@password_hash", hash),
            new SqlParameter("@admin_role", request.Role), new SqlParameter("@portal_id", request.PortalId),
            new SqlParameter("@coordinator_officer_id", request.CoordinatorOfficerId),
            new SqlParameter("@user_type_row_id", (object?)request.SubgroupId ?? DBNull.Value)]);
    }
}

public class CreateAdminRequest
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(20, MinimumLength = 3)] public string UserId { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Required] public string Role { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Range(1, long.MaxValue)] public long PortalId { get; set; }
    [System.ComponentModel.DataAnnotations.Range(1, long.MaxValue)] public long CoordinatorOfficerId { get; set; }
    public long? SubgroupId { get; set; }
}
