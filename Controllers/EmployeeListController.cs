using Microsoft.AspNetCore.Mvc;
using SankalpAPI.Model;
using SankalpAPI.Services;

namespace SankalpAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class EmployeeListController(EmployeeListService service, ILogger<EmployeeListController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (!service.IsSuperAdmin(HttpContext.Items["UserID"]?.ToString())) return Forbid();
        try { return Ok(await service.GetAsync(cancellationToken)); }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to fetch employee list");
            return StatusCode(StatusCodes.Status500InternalServerError, new { message = "Unable to load employees." });
        }
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateEmployeeRequest request, CancellationToken cancellationToken)
    {
        var actor = HttpContext.Items["UserID"]?.ToString();
        if (!service.CanCreateEmployee(actor)) return Forbid();
        try
        {
            var id = await service.CreateAsync(request, actor!, HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);
            return Ok(new { message = "Employee added.", empId = id });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to create employee record");
            return StatusCode(StatusCodes.Status500InternalServerError, new { message = "Unable to add employee." });
        }
    }
}
