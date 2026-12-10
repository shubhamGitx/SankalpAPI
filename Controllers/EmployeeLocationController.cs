using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using SankalpAPI.Helper;

namespace SankalpAPI.Controllers;

[ApiController]
[Tags("EmployeeList")]
[Route("api/[controller]")]
public sealed class EmployeeLocationController(clsDataAccess dataAccess, ILogger<EmployeeLocationController> logger) : ControllerBase
{
    [HttpGet("blocks")]
    public Task<IActionResult> Blocks([FromQuery] string districtCode, CancellationToken cancellationToken) =>
        GetLocations("SELECT BlockCode, BlockName, NULL FROM dbo.Blocks WHERE DistCode = @districtCode", districtCode, null, cancellationToken);

    [HttpGet("panchayats")]
    public Task<IActionResult> Panchayats([FromQuery] string districtCode, [FromQuery] string blockCode, CancellationToken cancellationToken) =>
        GetLocations("SELECT PanchayatCode, PanchayatName, AreaType FROM dbo.Panchayats WHERE DistrictCode = @districtCode AND BlockCode = @blockCode", districtCode, blockCode, cancellationToken);

    private async Task<IActionResult> GetLocations(string sql, string districtCode, string? blockCode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(HttpContext.Items["UserID"]?.ToString())) return Unauthorized();
        if (string.IsNullOrWhiteSpace(districtCode) || (sql.Contains("@blockCode") && string.IsNullOrWhiteSpace(blockCode)))
            return BadRequest(new { message = "A district code and, for panchayats, a block code are required." });
        try
        {
            await using var connection = dataAccess.GetConnection();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@districtCode", System.Data.SqlDbType.NVarChar, 50).Value = districtCode.Trim();
            if (blockCode is not null)
                command.Parameters.Add("@blockCode", System.Data.SqlDbType.NVarChar, 50).Value = blockCode.Trim();
            await connection.OpenAsync(cancellationToken);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var locations = new List<EmployeeLocation>();
            while (await reader.ReadAsync(cancellationToken))
                locations.Add(new EmployeeLocation(Convert.ToString(reader.GetValue(0)) ?? "",
                    reader.IsDBNull(1) ? "" : Convert.ToString(reader.GetValue(1)) ?? "",
                    reader.IsDBNull(2) ? null : Convert.ToString(reader.GetValue(2))?.Trim()));
            return Ok(locations.OrderBy(location => location.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(location => location.Code, StringComparer.OrdinalIgnoreCase).ToList());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to load employee locations");
            return StatusCode(StatusCodes.Status500InternalServerError, new { message = "Unable to load locations." });
        }
    }
}

public record EmployeeLocation(string Code, string Name, string? AreaType);
