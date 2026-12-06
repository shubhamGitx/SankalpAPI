using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using SankalpAPI.Helper;
using SankalpAPI.Services;

namespace SankalpAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OfficersController(clsDataAccess dataAccess, AdminHierarchyService hierarchy, ILogger<OfficersController> logger) : ControllerBase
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

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var userId = HttpContext.Items["UserID"] as string;
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        try
        {
            await using var connection = dataAccess.GetConnection();
            await using var command = new SqlCommand("dbo.sp_get_nic_officers", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.Add("@user_id", SqlDbType.VarChar, 100).Value = userId;
            var isAdmin = command.Parameters.Add("@is_admin", SqlDbType.Bit);
            isAdmin.Direction = ParameterDirection.Output;
            await connection.OpenAsync(cancellationToken);
            var officers = new List<OfficerDto>();
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    officers.Add(new OfficerDto(reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
                        reader.IsDBNull(3) ? null : reader.GetString(3),
                        reader.IsDBNull(4) ? null : reader.GetString(4),
                        reader.IsDBNull(5) ? null : reader.GetString(5),
                        reader.IsDBNull(6) ? null : reader.GetString(6)));
                }
            }
            if (isAdmin.Value is not true) return StatusCode(StatusCodes.Status403Forbidden);
            return Ok(officers);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not load NIC officers");
            return StatusCode(StatusCodes.Status500InternalServerError, new { message = "Unable to load officers." });
        }
    }
}

public record OfficerDto(long OfficerId, string Ec, string OfficerName, string? Designation,
    string? PlaceOfPosting, string? MobileNo, string? EmailAddress);
