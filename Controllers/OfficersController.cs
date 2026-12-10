using Microsoft.AspNetCore.Mvc;
using SankalpAPI.Services;

namespace SankalpAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OfficersController(AdminHierarchyService hierarchy, ILogger<OfficersController> logger) : ControllerBase
{
    [HttpGet("coordinators")]
    [ProducesResponseType(typeof(List<AdminCoordinatorOption>), StatusCodes.Status200OK)]
    public IActionResult GetCoordinators([FromQuery] long portalId)
    {
        var userId = HttpContext.Items["UserID"] as string;
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (portalId <= 0) return BadRequest(new { message = "A valid portalId is required." });

        var scopes = hierarchy.GetScopes(userId);
        if (!scopes.Any(s => s.Role == "SUPER_ADMIN" || (s.Role == "GROUP_ADMIN" && s.PortalId == portalId)))
            return Forbid();

        try { return Ok(hierarchy.GetCoordinators(portalId)); }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not load coordinators for portal {PortalId}", portalId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { message = "Unable to load coordinators." });
        }
    }

}
