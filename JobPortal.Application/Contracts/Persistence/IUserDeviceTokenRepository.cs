using JobPortal.Domain.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace JobPortal.Application.Contracts.Persistence
{
    public interface IUserDeviceTokenRepository : IGenericRepository<UserDeviceToken>
    {
        Task<IReadOnlyList<UserDeviceToken>> GetActiveTokensByUserIdAsync(Guid userId);

        Task<IReadOnlyList<UserDeviceToken>> GetActiveTokensByUserIdsAsync(IEnumerable<Guid> userIds);

        Task<IReadOnlyList<UserDeviceToken>> GetActiveJobSeekerTokensAsync();

        Task<IReadOnlyList<UserDeviceToken>> GetAllActiveTokensAsync();

        Task RegisterOrUpdateTokenAsync(Guid userId, string token, string deviceType);

        Task DeactivateTokenAsync(string token);
    }
}
