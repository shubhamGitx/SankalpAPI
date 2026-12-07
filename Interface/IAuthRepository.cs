using SankalpAPI.DTO;

namespace SankalpAPI.Interface
{
    public interface IAuthRepository
    {
        string? ResolveLoginIdentifier(string loginIdentifier);
        Task<UserDto?> LoginAsync(string userId, string password);
    }
}
