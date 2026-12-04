using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using SankalpAPI.DTO;
using SankalpAPI.Helper;

namespace SankalpAPI.Services;

public record AdminScope(string Role, long? PortalId, long? SubgroupId);

public class AdminHierarchyService(clsDataAccess db)
{
    public List<AdminScope> GetScopes(string userId)
    {
        var rows = db.GetDataTableWithProc("dbo.sp_admin_scopes", [new SqlParameter("@userid", userId)]);
        return rows.Rows.Cast<DataRow>().Select(r => new AdminScope(r["admin_role"].ToString()!,
            r.IsNull("portal_id") ? null : Convert.ToInt64(r["portal_id"]),
            r.IsNull("user_type_row_id") ? null : Convert.ToInt64(r["user_type_row_id"]))).ToList();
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
        var hash = new PasswordHasher<UserDto>().HashPassword(new UserDto(), request.Password);
        db.GetDataTableWithProc("dbo.sp_admin_create_account", [
            new SqlParameter("@actor", actor), new SqlParameter("@userid", request.UserId.Trim()),
            new SqlParameter("@username", request.UserName.Trim()), new SqlParameter("@password_hash", hash),
            new SqlParameter("@admin_role", request.Role), new SqlParameter("@portal_id", request.PortalId),
            new SqlParameter("@user_type_row_id", (object?)request.SubgroupId ?? DBNull.Value)]);
    }
}

public class CreateAdminRequest
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(15, MinimumLength = 3)] public string UserId { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(50)] public string UserName { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(128, MinimumLength = 12)] public string Password { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Required] public string Role { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Range(1, long.MaxValue)] public long PortalId { get; set; }
    public long? SubgroupId { get; set; }
}
