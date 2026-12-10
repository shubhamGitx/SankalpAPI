using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using SankalpAPI.Helper;

namespace SankalpAPI.Controllers;

[ApiController]
[Tags("EmployeeList")]
[Route("api/[controller]")]
public sealed class UserLevelController(clsDataAccess dataAccess, ILogger<UserLevelController> logger) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(List<UserLevelRecord>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(HttpContext.Items["UserID"]?.ToString())) return Unauthorized();

        try
        {
            await using var connection = dataAccess.GetConnection();
            await using var command = new SqlCommand("""
                SELECT UserLevel_id, UserLevel_Name, UserLevel_Name_hn, UserLevel_Code,
                       description, is_active, Created_By, Created_Date, Created_ip,
                       Updated_By, Updated_Date, Updated_ip
                FROM dbo.mst_UserLevel
                ORDER BY UserLevel_id;
                """, connection);
            await connection.OpenAsync(cancellationToken);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var levels = new List<UserLevelRecord>();
            while (await reader.ReadAsync(cancellationToken))
            {
                string? Value(int index) => reader.IsDBNull(index) ? null : Convert.ToString(reader.GetValue(index));
                DateTime? Date(int index) => reader.IsDBNull(index) ? null : Convert.ToDateTime(reader.GetValue(index));
                levels.Add(new UserLevelRecord(Convert.ToInt64(reader.GetValue(0)), Value(1), Value(2),
                    Value(3), Value(4), reader.IsDBNull(5) ? null : IsActive(Value(5)),
                    Value(6), Date(7), Value(8), Value(9), Date(10), Value(11)));
            }
            return Ok(levels);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to load user levels");
            return StatusCode(StatusCodes.Status500InternalServerError, new { message = "Unable to load user levels." });
        }
    }

    private static bool IsActive(string? value) =>
        value?.Trim().ToUpperInvariant() is "1" or "Y" or "TRUE";
}

public record UserLevelRecord(long UserLevelId, string? UserLevelName, string? UserLevelNameHn,
    string? UserLevelCode, string? Description, bool? IsActive, string? CreatedBy,
    DateTime? CreatedDate, string? CreatedIp, string? UpdatedBy, DateTime? UpdatedDate, string? UpdatedIp);
