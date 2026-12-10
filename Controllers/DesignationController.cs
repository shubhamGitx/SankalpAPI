using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using SankalpAPI.Helper;

namespace SankalpAPI.Controllers;

[ApiController]
[Tags("EmployeeList")]
[Route("api/[controller]")]
public sealed class DesignationController(clsDataAccess dataAccess, ILogger<DesignationController> logger) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(List<DesignationRecord>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] long? userCategoryId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(HttpContext.Items["UserID"]?.ToString())) return Unauthorized();
        if (userCategoryId is <= 0)
            return BadRequest(new { message = "User category ID must be positive." });

        try
        {
            await using var connection = dataAccess.GetConnection();
            await using var command = new SqlCommand("""
                SELECT DesignationId, DesignationName, portal_id, IsActive, CreatedAt, user_category_id
                FROM dbo.mst_Designation
                WHERE (@userCategoryId IS NULL OR user_category_id = @userCategoryId)
                ORDER BY DesignationName, DesignationId;
                """, connection);
            command.Parameters.Add("@userCategoryId", System.Data.SqlDbType.BigInt).Value = (object?)userCategoryId ?? DBNull.Value;
            await connection.OpenAsync(cancellationToken);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var designations = new List<DesignationRecord>();
            while (await reader.ReadAsync(cancellationToken))
            {
                designations.Add(new DesignationRecord(Convert.ToInt64(reader.GetValue(0)),
                    reader.IsDBNull(1) ? null : Convert.ToString(reader.GetValue(1)),
                    reader.IsDBNull(2) ? null : Convert.ToInt64(reader.GetValue(2)),
                    reader.IsDBNull(3) ? null : Convert.ToString(reader.GetValue(3)),
                    reader.IsDBNull(4) ? null : Convert.ToDateTime(reader.GetValue(4)),
                    reader.IsDBNull(5) ? null : Convert.ToInt64(reader.GetValue(5))));
            }
            return Ok(designations);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to load designations");
            return StatusCode(StatusCodes.Status500InternalServerError, new { message = "Unable to load designations." });
        }
    }
}

public record DesignationRecord(long DesignationId, string? DesignationName, long? PortalId, string? IsActive, DateTime? CreatedAt, long? UserCategoryId);
