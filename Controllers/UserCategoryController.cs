using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using SankalpAPI.Helper;

namespace SankalpAPI.Controllers;

[ApiController]
[Tags("EmployeeList")]
[Route("api/[controller]")]
public sealed class UserCategoryController(clsDataAccess dataAccess, ILogger<UserCategoryController> logger) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(List<UserCategoryRecord>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(HttpContext.Items["UserID"]?.ToString())) return Unauthorized();

        try
        {
            await using var connection = dataAccess.GetConnection();
            await using var command = new SqlCommand("""
                SELECT user_category_id, category_name, category_name_hn, category_code,
                       description, is_active, Created_By, Created_Date, Created_ip,
                       Updated_By, Updated_Date, Updated_ip
                FROM dbo.mst_UserCategory
                ORDER BY user_category_id;
                """, connection);
            await connection.OpenAsync(cancellationToken);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var categories = new List<UserCategoryRecord>();
            while (await reader.ReadAsync(cancellationToken))
            {
                string? Value(int index) => reader.IsDBNull(index) ? null : Convert.ToString(reader.GetValue(index));
                DateTime? Date(int index) => reader.IsDBNull(index) ? null : Convert.ToDateTime(reader.GetValue(index));
                categories.Add(new UserCategoryRecord(Convert.ToInt64(reader.GetValue(0)), Value(1), Value(2),
                    Value(3), Value(4), Value(5), Value(6), Date(7), Value(8), Value(9), Date(10), Value(11)));
            }
            return Ok(categories);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to load user categories");
            return StatusCode(StatusCodes.Status500InternalServerError, new { message = "Unable to load user categories." });
        }
    }
}

public record UserCategoryRecord(long UserCategoryId, string? CategoryName, string? CategoryNameHn,
    string? CategoryCode, string? Description, string? IsActive, string? CreatedBy,
    DateTime? CreatedDate, string? CreatedIp, string? UpdatedBy, DateTime? UpdatedDate, string? UpdatedIp);
