using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SankalpAPI.Interface;
using SankalpAPI.Model;
namespace SankalpAPI.Services;
public sealed class CampaignScopeFilter(MessageWorkflowAccess access) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var actor = context.HttpContext.Items["UserID"]?.ToString();
        if (string.IsNullOrWhiteSpace(actor)) { context.Result = new UnauthorizedResult(); return; }
        try
        {
            long id = context.ActionArguments.TryGetValue("id", out var raw) && raw is long value ? value : 0;
            string? requiredRole = context.ActionDescriptor.RouteValues["action"] switch
            { "Update" or "Send" or "Cancel" => "MKR", "IsVerified" => "CKR", "IsApproved" => "APR", _ => null };
            foreach (var argument in context.ActionArguments.Values)
            {
                switch (argument)
                {
                    case CreateCampaignRequest r:
                        r.CreatedBy = actor;
                        var maker = access.RequireScope(actor, "MKR");
                        (r.PortalId, r.UserTypeId) = MessageWorkflowAccess.Audience(maker, r.PortalId, r.UserTypeId);
                        if (r.BmsgId.HasValue && access.RequireRecord(actor, r.BmsgId.Value, false, "MKR") != maker.Id)
                            throw new UnauthorizedAccessException("The notice belongs to another scope.");
                        break;
                    case UpdateCampaignRequest r:
                        r.UpdatedBy = actor;
                        (r.PortalId, r.UserTypeId) = MessageWorkflowAccess.Audience(access.RequireScope(actor, "MKR"), r.PortalId, r.UserTypeId);
                        break;
                    case VerifyCampaignRequest r: id = r.CampaignId; r.VerifiedBy = actor; break;
                    case ApproveCampaignRequest r: id = r.CampaignId; r.ApprovedBy = actor; break;
                    case CancelCampaignRequest r: r.CancelledBy = actor; r.CampaignId = id; break;
                    case CampaignListFilter r: r.CurrentUserId = actor; break;
                    case EstimateRecipientsRequest r:
                        (r.PortalId, r.UserTypeId) = MessageWorkflowAccess.Audience(access.RequireScope(actor), r.PortalId, r.UserTypeId);
                        break;
                }
            }
            if (id > 0) access.RequireRecord(actor, id, true, requiredRole);
        }
        catch (UnauthorizedAccessException ex)
        { context.Result = new ObjectResult(new { status = false, message = ex.Message }) { StatusCode = 403 }; return; }
        await next();
    }
}
