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

    [HttpPost("accounts")]
    public IActionResult Create([FromBody] CreateAdminRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.UserId) || string.IsNullOrWhiteSpace(request.UserName))
            return BadRequest(new { message = "Login ID and name are required." });
        if (!Request.IsHttps && (HttpContext.Connection.RemoteIpAddress is null || !System.Net.IPAddress.IsLoopback(HttpContext.Connection.RemoteIpAddress)))
            return BadRequest(new { message = "HTTPS is required to create an administrator." });
        try { hierarchy.CreateAccount((string)HttpContext.Items["UserID"]!, request); return Ok(new { message = "Administrator created." }); }
        catch (SqlException ex) when (ex.Number is >= 50200 and <= 50205)
        { return StatusCode(ex.Number is 50200 or 50203 or 50204 ? 403 : 400, new { message = ex.Message }); }
        catch (Exception ex) { logger.LogError(ex, "Unable to create admin account"); return StatusCode(500, new { message = "Unable to create administrator." }); }
    }
}
