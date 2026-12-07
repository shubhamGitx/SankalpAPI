using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SankalpAPI.Interface;
using SankalpAPI.Model;
namespace SankalpAPI.Services;

public sealed class BroadcastScopeFilter(MessageWorkflowAccess access, ICampaignService campaigns) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var actor = context.HttpContext.Items["UserID"]?.ToString();
        if (string.IsNullOrWhiteSpace(actor)) { context.Result = new UnauthorizedResult(); return; }
        try
        {
            foreach (var arg in context.ActionArguments.Values)
            {
                switch (arg)
                {
                    case GetBroadCastMessageRequest r: r.ScopeActor = actor; break;
                    case InsertBroadcastMessageRequest r:
                        var maker = access.RequireScope(actor, "MKR");
                        var audience = MessageWorkflowAccess.Audience(maker, r.PortalId, long.TryParse(r.UserTypeId, out var type) ? type : null);
                        r.PortalId = audience.Portal; r.UserTypeId = audience.UserType?.ToString();
                        r.EntryBy = actor; r.ClientKey = null;
                        break;
                    case InsertBroadcastMessageWithAttachmentsRequest r:
                        (r.PortalId, r.UserTypeId) = MessageWorkflowAccess.Audience(access.RequireScope(actor, "MKR"), r.PortalId, r.UserTypeId);
                        r.EntryBy = actor;
                        break;
                    case ForwardDraftMessagesRequest r:
                        var scope = access.RequireScope(actor);
                        r.ActionBy = actor; r.UserRole = scope.Role;
                        var ids = r.BmsgIds.Distinct().ToArray();
                        if (ids.Length == 0) throw new InvalidOperationException("Select at least one message.");
                        foreach (var notice in ids) access.RequireRecord(actor, notice, false, scope.Role);
                        int processed = 0;
                        foreach (var notice in ids)
                        {
                            long id = access.CampaignForNotice(notice);
                            access.RequireRecord(actor, id, true, scope.Role);
                            (bool ok, string message) result;
                            if (scope.Role == "MKR")
                            {
                                var c = await campaigns.GetCampaignByIdAsync(id) ?? throw new InvalidOperationException("Campaign unavailable.");
                                result = await campaigns.UpdateCampaignAsync(id, new UpdateCampaignRequest {
                                    CampaignName = c.CampaignName, CampaignDescription = c.CampaignDescription,
                                    StartDate = c.StartDate, EndDate = c.EndDate, ScheduledSendTime = c.ScheduledSendTime,
                                    TargetScope = c.TargetScope, PortalId = c.PortalId, UserTypeId = c.UserTypeId,
                                    IsAllDistrict = c.IsAllDistrict, IsAllBlock = c.IsAllBlock, IsAllPanchayat = c.IsAllPanchayat,
                                    TargetLocations = c.TargetLocations, SubmitForVerification = true, UpdatedBy = actor });
                            }
                            else if (scope.Role == "CKR") result = await campaigns.VerifyCampaignAsync(new VerifyCampaignRequest { CampaignId = id, IsVerified = "Y", VerifiedBy = actor }, "CKR");
                            else result = await campaigns.ApproveCampaignAsync(new ApproveCampaignRequest { CampaignId = id, IsApproved = "Y", ApprovedBy = actor }, "APR");
                            if (!result.ok) { context.Result = new BadRequestObjectResult(new { status = false, processedCount = processed, message = result.message }); return; }
                            processed++;
                        }
                        context.Result = new OkObjectResult(new { status = true, processedCount = processed, message = "Selected messages forwarded successfully." }); return;
                    case UpdateBroadcastVerifiedRequest r:
                        access.RequireRecord(actor, r.Bmsg_id, false, "CKR");
                        var verifyId = access.CampaignForNotice(r.Bmsg_id);
                        access.RequireRecord(actor, verifyId, true, "CKR");
                        var verify = await campaigns.VerifyCampaignAsync(new VerifyCampaignRequest { CampaignId = verifyId, IsVerified = r.IsVerified ? "Y" : "N", VerifiedBy = actor }, "CKR");
                        context.Result = new ObjectResult(new { status = verify.isSuccess, message = verify.message }) { StatusCode = verify.isSuccess ? 200 : 400 }; return;
                    case UpdateBroadcastApprovedRequest r:
                        access.RequireRecord(actor, r.Bmsg_id, false, "APR");
                        var approveId = access.CampaignForNotice(r.Bmsg_id);
                        access.RequireRecord(actor, approveId, true, "APR");
                        var approve = await campaigns.ApproveCampaignAsync(new ApproveCampaignRequest { CampaignId = approveId, IsApproved = r.IsApproved ? "Y" : "N", ApprovedBy = actor }, "APR");
                        context.Result = new ObjectResult(new { status = approve.isSuccess, message = approve.message }) { StatusCode = approve.isSuccess ? 200 : 400 }; return;
                    case UpdateBroadcastDeletedRequest r: access.RequireRecord(actor, r.Bmsg_id, false, "MKR"); r.DeletedBy = actor; r.ClientKey = null; break;
                    case UpdateBroadcastActiveRequest r: access.RequireRecord(actor, r.BmsgId, false, "MKR"); r.UpdatedBy = actor; break;
                    case UpdateBroadcastValidityRequest r: access.RequireRecord(actor, r.BmsgId, false, "MKR"); r.UpdatedBy = actor; break;
                }
            }
        }
        catch (UnauthorizedAccessException ex) { context.Result = new ObjectResult(new { status = false, message = ex.Message }) { StatusCode = 403 }; return; }
        catch (InvalidOperationException ex) { context.Result = new BadRequestObjectResult(new { status = false, message = ex.Message }); return; }
        await next();
    }
}
