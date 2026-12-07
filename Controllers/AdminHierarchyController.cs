using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using SankalpAPI.Services;

namespace SankalpAPI.Controllers;

[ApiController]
[Route("api/admin-hierarchy")]
public class AdminHierarchyController(AdminHierarchyService hierarchy, ILogger<AdminHierarchyController> logger) : ControllerBase
{
    [HttpGet("scopes")]
    public IActionResult Scopes() => Ok(hierarchy.GetScopes((string)HttpContext.Items["UserID"]!));

    [HttpGet("accounts")]
    [ProducesResponseType(typeof(List<AdminAccountSummary>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public IActionResult Accounts()
    {
        try { return Ok(hierarchy.GetVisibleAccounts((string)HttpContext.Items["UserID"]!)); }
        catch (UnauthorizedAccessException) { return StatusCode(403); }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to load administrator accounts for the current user scope");
            return StatusCode(500, new { message = "Unable to load administrator accounts." });
        }
    }

    [HttpGet("members")]
    public IActionResult Members()
    {
        try { return Ok(hierarchy.GetAddMemberPage((string)HttpContext.Items["UserID"]!)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to load members for the current administrator scope");
            return StatusCode(500, new { message = "Unable to load members for your scope." });
        }
    }

    [HttpPost("members")]
    public IActionResult AddMember([FromBody] AddMemberRequest request)
    {
        try
        {
            hierarchy.AddMember((string)HttpContext.Items["UserID"]!, request.OfficerId);
            return Ok(new { message = "Member added to this scope." });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (SqlException ex) when (ex.Number is >= 50501 and <= 50505)
        { return StatusCode(ex.Number is 50501 or 50502 ? 403 : 400, new { message = ex.Message }); }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to add officer {OfficerId} to the current scope", request.OfficerId);
            return StatusCode(500, new { message = "Unable to add member to your scope." });
        }
    }

    [HttpPost("accounts")]
    public IActionResult Create([FromBody] CreateAdminRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.UserId))
            return BadRequest(new { message = "UserName is required." });
        if (string.Equals(request.Role, "SUBGROUP_ADMIN", StringComparison.OrdinalIgnoreCase) && !request.CoordinatorOfficerId.HasValue)
            return BadRequest(new { message = "A coordinator is required when creating a subgroup administrator." });
        if (!Request.IsHttps && (HttpContext.Connection.RemoteIpAddress is null || !System.Net.IPAddress.IsLoopback(HttpContext.Connection.RemoteIpAddress)))
            return BadRequest(new { message = "HTTPS is required to create an administrator." });
        try { hierarchy.CreateAccount((string)HttpContext.Items["UserID"]!, request); return Ok(new { message = "Administrator created." }); }
        catch (SqlException ex) when (ex.Number is >= 50200 and <= 50206)
        { return StatusCode(ex.Number is 50200 or 50203 or 50204 ? 403 : 400, new { message = ex.Message }); }
        catch (Exception ex) { logger.LogError(ex, "Unable to create admin account"); return StatusCode(500, new { message = "Unable to create administrator." }); }
    }

    [HttpGet("accounts/{scopeId:long}/workflow-officers")]
    public IActionResult WorkflowOfficers(long scopeId)
    {
        try { return Ok(hierarchy.GetWorkflowOfficerOptions((string)HttpContext.Items["UserID"]!, scopeId)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (Exception ex) { logger.LogError(ex, "Unable to load NIC officers for workflow scope {ScopeId}", scopeId); return StatusCode(500, new { message = "Unable to load NIC officers for this scope." }); }
    }

    [HttpGet("accounts/{scopeId:long}/workflow-officer-assignments")]
    public IActionResult WorkflowOfficerAssignments(long scopeId)
    {
        try { return Ok(hierarchy.GetWorkflowOfficerAssignments((string)HttpContext.Items["UserID"]!, scopeId)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) { logger.LogError(ex, "Unable to load workflow officers for scope {ScopeId}", scopeId); return StatusCode(500, new { message = "Unable to load workflow assignments." }); }
    }

    [HttpPut("accounts/{scopeId:long}/workflow-officers/{role}")]
    public IActionResult AssignWorkflowOfficer(long scopeId, string role, [FromBody] AssignWorkflowOfficerRequest request)
    {
        try
        {
            var result = hierarchy.AssignWorkflowOfficer((string)HttpContext.Items["UserID"]!, scopeId,
                request.OfficerId, role.ToUpperInvariant());
            return Ok(new { message = $"{role} assigned.", result.UserId, result.Created,
                initialPassword = result.Created ? "Admin@123" : null });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (SqlException ex) when (ex.Number is >= 50400 and <= 50406)
        { return StatusCode(ex.Number == 50403 ? 403 : 400, new { message = ex.Message }); }
        catch (Exception ex) { logger.LogError(ex, "Unable to assign NIC workflow officer for scope {ScopeId}", scopeId); return StatusCode(500, new { message = "Unable to assign workflow officer." }); }
    }

}

public sealed class AssignWorkflowOfficerRequest
{
    public long OfficerId { get; set; }
}

public sealed class AddMemberRequest
{
    public long OfficerId { get; set; }
}
