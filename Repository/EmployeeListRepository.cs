using System.Data;
using Microsoft.Data.SqlClient;
using SankalpAPI.Helper;
using SankalpAPI.Interface;
using SankalpAPI.Model;

namespace SankalpAPI.Repository;

public sealed class EmployeeListRepository(clsDataAccess dataAccess) : IEmployeeListRepository
{
    public async Task<List<EmployeeListRecord>> GetAsync(CancellationToken cancellationToken)
    {
            await using var connection = dataAccess.GetConnection();
            await using var command = new SqlCommand("""
                SELECT e.emp_id, e.emp_code, e.portal_id, e.userType_id, e.user_category_id, e.Designationid,
                       e.emp_Name, e.Mobilenumber, e.Email_id, e.UserRole, e.UserLevel, e.Dist_code, e.block_code,
                       e.Panchayat_Code, e.Area_type, e.place_of_posting, e.Created_By, e.Created_date, e.is_active,
                       category.category_name, designation.DesignationName, posting.UserLevel_Name
                FROM dbo.mst_EmployeeList e
                LEFT JOIN dbo.mst_UserCategory category ON category.user_category_id = e.user_category_id
                LEFT JOIN dbo.mst_Designation designation ON designation.DesignationId = e.Designationid
                OUTER APPLY (
                    SELECT TOP (1) ul.UserLevel_Name
                    FROM dbo.mst_UserLevel ul
                    WHERE ul.UserLevel_Code = LTRIM(RTRIM(e.UserLevel))
                       OR ul.UserLevel_id = TRY_CONVERT(INT, e.UserLevel)
                    ORDER BY CASE WHEN ul.UserLevel_Code = LTRIM(RTRIM(e.UserLevel)) THEN 0 ELSE 1 END
                ) posting
                ORDER BY e.emp_id DESC;
                """, connection);
            await connection.OpenAsync(cancellationToken);
            var result = new List<EmployeeListRecord>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                result.Add(new EmployeeListRecord(
                    GetInt64(reader, "emp_id"), GetString(reader, "emp_code"), GetNullableInt64(reader, "portal_id"),
                    GetNullableInt64(reader, "userType_id"), GetNullableInt64(reader, "user_category_id"),
                    GetNullableInt64(reader, "Designationid"), GetString(reader, "emp_Name"),
                    GetString(reader, "Mobilenumber"), GetString(reader, "Email_id"), GetString(reader, "UserRole"),
                    GetString(reader, "UserLevel"), GetString(reader, "Dist_code"), GetString(reader, "block_code"),
                    GetString(reader, "Panchayat_Code"), GetString(reader, "Area_type"),
                    GetString(reader, "place_of_posting"), GetString(reader, "Created_By"),
                    reader.IsDBNull(reader.GetOrdinal("Created_date")) ? null : reader.GetDateTime(reader.GetOrdinal("Created_date")),
                    GetString(reader, "is_active"), GetString(reader, "category_name"),
                    GetString(reader, "DesignationName"), GetString(reader, "UserLevel_Name")));
            }
            return result;
    }

    public async Task<long> CreateAsync(CreateEmployeeRequest request, string? areaType, string actor, string? ipAddress, CancellationToken cancellationToken)
    {
            await using var connection = dataAccess.GetConnection();
            await using var command = new SqlCommand("""
                INSERT INTO dbo.mst_EmployeeList
                (
                    emp_code, portal_id, userType_id, user_category_id, Designationid, emp_Name,
                    Mobilenumber, Email_id, UserRole, UserLevel, Dist_code, block_code,
                    Panchayat_Code, Area_type, place_of_posting, Created_By, Created_date,
                    Created_ip, is_active
                )
                OUTPUT INSERTED.emp_id
                VALUES
                (
                    @emp_code, @portal_id, NULL, @user_category_id, @Designationid, @emp_Name,
                    @Mobilenumber, @Email_id, NULL, @UserLevel, @Dist_code, @block_code,
                    @Panchayat_Code, @Area_type, @place_of_posting,
                    (SELECT TOP (1) id FROM dbo.user_login WHERE userid = @actor ORDER BY id), SYSDATETIME(),
                    @Created_ip, 'Y'
                );
                """, connection);

            AddNullableText(command, "@emp_code", request.EmpCode);
            AddNullableInt64(command, "@portal_id", request.PortalId);
            AddNullableInt64(command, "@user_category_id", request.UserCategoryId);
            AddNullableInt64(command, "@Designationid", request.DesignationId);
            AddNullableText(command, "@emp_Name", request.EmpName!.Trim());
            AddNullableText(command, "@Mobilenumber", request.MobileNumber);
            AddNullableText(command, "@Email_id", request.EmailId);
            AddNullableText(command, "@UserLevel", request.UserLevel);
            AddNullableText(command, "@Dist_code", request.DistCode);
            AddNullableText(command, "@block_code", request.BlockCode);
            AddNullableText(command, "@Panchayat_Code", request.PanchayatCode);
            AddNullableText(command, "@Area_type", areaType);
            AddNullableText(command, "@place_of_posting", request.PlaceOfPosting);
            AddNullableText(command, "@actor", actor);
            AddNullableText(command, "@Created_ip", ipAddress);

            await connection.OpenAsync(cancellationToken);
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
            command.Transaction = transaction;
            var employeeId = await command.ExecuteScalarAsync(cancellationToken);
            var id = Convert.ToInt64(employeeId);
            await using var assignment = new SqlCommand("""
                INSERT INTO dbo.officer_group_assignment
                    (officer_id, portal_id, user_type_row_id, is_active, created_at)
                VALUES (@employeeId, @portalId, NULL, 'Y', SYSUTCDATETIME());
                """, connection, transaction);
            AddNullableInt64(assignment, "@employeeId", id);
            AddNullableInt64(assignment, "@portalId", request.PortalId);
            await assignment.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return id;
    }

    private static void AddNullableText(SqlCommand command, string name, string? value)
    {
        command.Parameters.Add(new SqlParameter(name, SqlDbType.NVarChar, 4000)
        {
            Value = string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim()
        });
    }

    private static void AddNullableInt64(SqlCommand command, string name, long? value)
    {
        command.Parameters.Add(new SqlParameter(name, SqlDbType.BigInt)
        {
            Value = value.HasValue ? value.Value : DBNull.Value
        });
    }

    private static long GetInt64(SqlDataReader reader, string column) =>
        Convert.ToInt64(reader.GetValue(reader.GetOrdinal(column)));

    private static long? GetNullableInt64(SqlDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : Convert.ToInt64(reader.GetValue(ordinal));
    }

    private static string? GetString(SqlDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : Convert.ToString(reader.GetValue(ordinal));
    }
}

