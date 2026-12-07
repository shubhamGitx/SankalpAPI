using SankalpAPI.DTO;
using SankalpAPI.Helper;
using SankalpAPI.Interface;
using SankalpAPI.Model;
using Microsoft.Data.SqlClient;
using System.Data;

namespace SankalpAPI.Repository
{
    public class AuthRepository : IAuthRepository
    {
        private readonly clsDataAccess _dataAccess;

        public AuthRepository(clsDataAccess dataAccess)
        {
            _dataAccess = dataAccess;
        }

        public string? ResolveLoginIdentifier(string loginIdentifier)
        {
            if (string.IsNullOrWhiteSpace(loginIdentifier)) return null;
            var value = loginIdentifier.Trim();

            // Prefer an exact User ID match. A phone number that belongs to
            // another account must not override a valid User ID.
            var byUserId = _dataAccess.GetDataTable(
                "SELECT TOP (2) userid FROM dbo.user_login WHERE userid = @value AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), islock)))), 'N') NOT IN ('Y', '1') ORDER BY id;",
                [new SqlParameter("@value", SqlDbType.VarChar, 100) { Value = value }]);
            if (byUserId.Rows.Count == 1) return byUserId.Rows[0]["userid"].ToString();
            if (byUserId.Rows.Count > 1) return null;

            // Contact-number login is accepted only when it identifies one
            // active account, avoiding ambiguous shared phone numbers.
            var byContact = _dataAccess.GetDataTable(
                "SELECT TOP (2) userid FROM dbo.user_login WHERE LTRIM(RTRIM(CONVERT(VARCHAR(100), contactno))) = @value AND ISNULL(UPPER(LTRIM(RTRIM(CONVERT(VARCHAR(10), islock)))), 'N') NOT IN ('Y', '1') ORDER BY id;",
                [new SqlParameter("@value", SqlDbType.VarChar, 100) { Value = value }]);
            return byContact.Rows.Count == 1 ? byContact.Rows[0]["userid"].ToString() : null;
        }

        public Task<UserDto?> LoginAsync(string userId, string password)
        {
            var enc = new Encryptor(Encryptor.PrivateKey.ToString());

            SqlParameter _UserID = new SqlParameter("@p_userid", userId);
            SqlParameter _Password = new SqlParameter("@p_psw", enc.Encrypt(password));

            SqlParameter[] parameters = { _UserID, _Password };

            DataTable dt = _dataAccess.GetDataTableWithProc("sp_login", parameters);

            if (dt.Rows.Count == 0)
            {
                return Task.FromResult<UserDto?>(null);
            }   

            DataRow row = dt.Rows[0];

            var user = new UserDto
            {
                UserID = GetColumnValue(row, "UserID"),

                Username = GetColumnValue(row, "Username"),

                UserRole = GetColumnValue(row, "UserRole"),

                Mobile = GetColumnValue(row, "ContactNo")
            };

            return Task.FromResult<UserDto?>(user);
        }

        private static string GetColumnValue(DataRow row, string columnName)
        {
            if (!row.Table.Columns.Contains(columnName))
            {
                return string.Empty;
            }

            if (row[columnName] == DBNull.Value)
            {
                return string.Empty;
            }

            return row[columnName]?.ToString() ?? string.Empty;
        }
    }
}
