namespace SankalpAPI.Model;

public sealed class CreateEmployeeRequest
{
    public string? EmpCode { get; set; }
    public long? PortalId { get; set; }
    public long? UserTypeId { get; set; }
    public long? UserCategoryId { get; set; }
    public long? DesignationId { get; set; }
    public string? EmpName { get; set; }
    public string? MobileNumber { get; set; }
    public string? EmailId { get; set; }
    public string? UserLevel { get; set; }
    public string? DistCode { get; set; }
    public string? BlockCode { get; set; }
    public string? PanchayatCode { get; set; }
    public string? AreaType { get; set; }
    public string? PlaceOfPosting { get; set; }
}

public sealed record EmployeeListRecord(
    long EmpId, string? EmpCode, long? PortalId, long? UserTypeId, long? UserCategoryId,
    long? DesignationId, string? EmpName, string? MobileNumber, string? EmailId, string? UserRole,
    string? UserLevel, string? DistCode, string? BlockCode, string? PanchayatCode, string? AreaType,
    string? PlaceOfPosting, string? CreatedBy, DateTime? CreatedDate, string? IsActive,
    string? UserCategoryName, string? DesignationName, string? UserLevelName);

