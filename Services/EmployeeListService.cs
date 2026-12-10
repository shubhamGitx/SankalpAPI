using SankalpAPI.Interface;
using SankalpAPI.Model;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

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
        var scopes = hierarchy.GetScopes(actor);
        if (!scopes.Any(scope => string.Equals(scope.Role, "SUPER_ADMIN", StringComparison.OrdinalIgnoreCase)))
        {
            var scoped = scopes.Where(scope => scope.Role is "GROUP_ADMIN" or "SUBGROUP_ADMIN").ToList();
            if (scoped.Count != 1 || !scoped[0].PortalId.HasValue)
                throw new UnauthorizedAccessException("An active group scope is required.");
            request.PortalId = scoped[0].PortalId;
        }
        if (string.IsNullOrWhiteSpace(request.EmpName))
            throw new ArgumentException("Employee name is required.");
        if (request.PortalId is null or <= 0) throw new ArgumentException("Department is required.");
        if (request.UserTypeId is null or <= 0) throw new ArgumentException("Project is required.");
        if (request.UserCategoryId is null or <= 0) throw new ArgumentException("Employee category is required.");
        if (request.DesignationId is null or <= 0) throw new ArgumentException("Designation is required.");
        var userLevel = request.UserLevel?.Trim().ToUpperInvariant();
        if (userLevel is not ("S" or "D" or "B" or "P"))
            throw new ArgumentException("A valid employee posting level is required.");
        if ((userLevel is "D" or "B" or "P") && string.IsNullOrWhiteSpace(request.DistCode))
            throw new ArgumentException("District is required for the selected posting level.");
        if ((userLevel is "B" or "P") && string.IsNullOrWhiteSpace(request.BlockCode))
            throw new ArgumentException("Block is required for the selected posting level.");
        if (userLevel == "P" && string.IsNullOrWhiteSpace(request.PanchayatCode))
            throw new ArgumentException("Panchayat is required for the selected posting level.");
        if (string.IsNullOrWhiteSpace(request.MobileNumber) ||
            !Regex.IsMatch(request.MobileNumber.Trim(), @"^[0-9]{10}$"))
            throw new ArgumentException("Mobile number must be a valid 10-digit number.");
        if (string.IsNullOrWhiteSpace(request.EmailId) ||
            !new EmailAddressAttribute().IsValid(request.EmailId.Trim()))
            throw new ArgumentException("Enter a valid email address.");
        if (string.IsNullOrWhiteSpace(request.PlaceOfPosting))
            throw new ArgumentException("Place of posting is required.");
        var areaType = request.AreaType?.Trim().ToUpperInvariant();
        if (userLevel == "P" && string.IsNullOrEmpty(areaType))
            throw new ArgumentException("Area type is required for the selected panchayat.");
        if (!string.IsNullOrEmpty(areaType) && areaType is not ("R" or "U"))
            throw new ArgumentException("Area type must be R (Rural) or U (Urban).");
        return repository.CreateAsync(request, areaType, actor, ipAddress, cancellationToken);
    }
}
