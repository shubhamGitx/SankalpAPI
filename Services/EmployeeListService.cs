using SankalpAPI.Interface;
using SankalpAPI.Model;

namespace SankalpAPI.Services;

public sealed class EmployeeListService(IEmployeeListRepository repository, AdminHierarchyService hierarchy)
{
    public bool IsSuperAdmin(string? userId) =>
        !string.IsNullOrWhiteSpace(userId) && hierarchy.GetScopes(userId)
            .Any(scope => string.Equals(scope.Role, "SUPER_ADMIN", StringComparison.OrdinalIgnoreCase));

    public bool CanCreateEmployee(string? userId) =>
        !string.IsNullOrWhiteSpace(userId) && hierarchy.GetScopes(userId)
            .Any(scope => string.Equals(scope.Role, "SUPER_ADMIN", StringComparison.OrdinalIgnoreCase)
                || string.Equals(scope.Role, "GROUP_ADMIN", StringComparison.OrdinalIgnoreCase)
                || string.Equals(scope.Role, "SUBGROUP_ADMIN", StringComparison.OrdinalIgnoreCase));

    public Task<List<EmployeeListRecord>> GetAsync(CancellationToken cancellationToken) => repository.GetAsync(cancellationToken);

    public Task<long> CreateAsync(CreateEmployeeRequest request, string actor, string? ipAddress, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.EmpName))
            throw new ArgumentException("Employee name is required.");
        var areaType = !string.IsNullOrWhiteSpace(request.PanchayatCode)
            ? "R" : request.AreaType?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(areaType) && areaType is not ("R" or "U"))
            throw new ArgumentException("Area type must be R (Rural) or U (Urban).");
        return repository.CreateAsync(request, areaType, actor, ipAddress, cancellationToken);
    }
}
