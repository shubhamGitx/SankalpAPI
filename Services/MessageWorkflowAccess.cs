using System.Data;
using Microsoft.Data.SqlClient;
using SankalpAPI.Helper;

namespace SankalpAPI.Services;

public record WorkflowScope(long Id, string Role, long? PortalId, long? UserTypeId, string Owner);

public sealed class MessageWorkflowAccess(clsDataAccess db)
{
    public List<WorkflowScope> Scopes(string actor)
    {
        const string sql = """
            SELECT w.admin_assignment_id, w.workflow_role, s.portal_id, u.User_Type_ID, owner.userid
            FROM dbo.message_workflow_assignment w
            JOIN dbo.admin_scope_assignment s ON s.admin_assignment_id = w.admin_assignment_id
            JOIN dbo.user_login l ON l.id = w.user_login_id
            JOIN dbo.user_login owner ON owner.id = s.user_login_id
            LEFT JOIN dbo.UserType u ON u.ID = s.user_type_row_id AND u.Portal_ID = s.portal_id
            WHERE l.userid = @actor AND dbo.fn_message_scope_access(@actor, s.admin_assignment_id, w.workflow_role) = 1
            """;
        return db.GetDataTable(sql, [new SqlParameter("@actor", actor)]).Rows.Cast<DataRow>()
            .Select(r => new WorkflowScope(Convert.ToInt64(r[0]), r[1].ToString()!,
                r.IsNull(2) ? null : Convert.ToInt64(r[2]), r.IsNull(3) ? null : Convert.ToInt64(r[3]), r[4].ToString()!)).ToList();
    }

    public WorkflowScope RequireScope(string actor, string? role = null)
    {
        var scopes = Scopes(actor).Where(s => role == null || s.Role == role).ToList();
        if (scopes.Count != 1) throw new UnauthorizedAccessException("An active workflow assignment is required. Ask your administrator to configure your scope.");
        return scopes[0];
    }

    public bool CanAccess(string actor, long? scopeId, string? role = null)
    {
        var rows = db.GetDataTable("SELECT dbo.fn_message_scope_access(@actor, @scope, @role);", [
            new SqlParameter("@actor", actor), new SqlParameter("@scope", SqlDbType.BigInt) { Value = (object?)scopeId ?? DBNull.Value },
            new SqlParameter("@role", SqlDbType.VarChar, 10) { Value = (object?)role ?? DBNull.Value }]);
        return Convert.ToBoolean(rows.Rows[0][0]);
    }

    public long? RequireRecord(string actor, long id, bool campaign, string? role = null)
    {
        string sql = campaign
            ? "SELECT AdminAssignmentId FROM dbo.tbl_MessageCampaign WHERE CampaignId = @id;"
            : "SELECT AdminAssignmentId FROM dbo.tbl_BroadCastMessage WHERE Bmsg_id = @id;";
        var rows = db.GetDataTable(sql, [new SqlParameter("@id", id)]);
        long? scope = rows.Rows.Count == 1 && !rows.Rows[0].IsNull(0) ? Convert.ToInt64(rows.Rows[0][0]) : null;
        if (id <= 0 || rows.Rows.Count != 1 || !CanAccess(actor, scope, role))
            throw new UnauthorizedAccessException("This message is unavailable in your assigned workflow scope.");
        return scope;
    }

    public long CampaignForNotice(long id)
    {
        var rows = db.GetDataTable("SELECT CampaignId FROM dbo.tbl_MessageCampaign WHERE Bmsg_id = @id ORDER BY CampaignId DESC;", [new SqlParameter("@id", id)]);
        if (rows.Rows.Count != 1) throw new InvalidOperationException("This notice must have exactly one campaign before it can be reviewed. Open its campaign to continue.");
        return Convert.ToInt64(rows.Rows[0][0]);
    }

    public static (long? Portal, long? UserType) Audience(WorkflowScope scope, long? portal, long? userType)
    {
        if (scope.PortalId.HasValue && portal.HasValue && portal != scope.PortalId)
            throw new UnauthorizedAccessException("The selected group is outside your assigned scope.");
        if (scope.UserTypeId.HasValue && userType.HasValue && userType != scope.UserTypeId)
            throw new UnauthorizedAccessException("The selected subgroup is outside your assigned scope.");
        return (scope.PortalId ?? portal, scope.UserTypeId ?? userType);
    }
}
