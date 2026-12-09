using SankalpAPI.Model;

namespace SankalpAPI.Interface;

public interface IEmployeeListRepository
{
    Task<List<EmployeeListRecord>> GetAsync(CancellationToken cancellationToken);
    Task<long> CreateAsync(CreateEmployeeRequest request, string? areaType, string actor, string? ipAddress, CancellationToken cancellationToken);
}
