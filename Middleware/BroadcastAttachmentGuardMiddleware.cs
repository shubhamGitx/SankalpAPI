using Microsoft.Data.SqlClient;
using SankalpAPI.Helper;
using SankalpAPI.Interface;
using SankalpAPI.Security;

namespace SankalpAPI.Middleware;

public sealed class BroadcastAttachmentGuardMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IClientTokenRepository tokens, clsDataAccess db)
    {
        if (!context.Request.Path.StartsWithSegments("/uploads/broadcast", StringComparison.OrdinalIgnoreCase))
        { await next(context); return; }
        var token = context.Request.Headers["X-Client-Token"].ToString();
        if (string.IsNullOrWhiteSpace(token)) { context.Response.StatusCode = 401; return; }
        var actor = await tokens.ValidateTokenAsync(ClientTokenHasher.Hash(token));
        if (string.IsNullOrWhiteSpace(actor)) { context.Response.StatusCode = 401; return; }
        const string sql = """
            SELECT COUNT(*) FROM dbo.tbl_BroadCastMessage b
            WHERE @path IN (b.photo1path,b.photo2path,b.videopath,b.documentpath,b.audiopath)
              AND ISNULL(b.IsDeleted,'N') <> 'Y'
              AND dbo.fn_message_scope_access(@actor, b.AdminAssignmentId, NULL) = 1;
            """;
        var rows = db.GetDataTable(sql, [new SqlParameter("@path", context.Request.Path.Value ?? ""), new SqlParameter("@actor", actor)]);
        if (Convert.ToInt32(rows.Rows[0][0]) == 0) { context.Response.StatusCode = 403; return; }
        context.Response.Headers.CacheControl = "private, no-store";
        await next(context);
    }
}
