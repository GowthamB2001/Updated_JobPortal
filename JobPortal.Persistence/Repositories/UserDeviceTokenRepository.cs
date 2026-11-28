using JobPortal.Application.Contracts.Persistence;
using JobPortal.Domain.Domain.Entities;
using JobPortal.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace JobPortal.Persistence.Repositories
{
    public class UserDeviceTokenRepository
        : GenericRepository<UserDeviceToken>, IUserDeviceTokenRepository
    {
        private readonly ApplicationDbContext _context;

        public UserDeviceTokenRepository(ApplicationDbContext context)
            : base(context)
        {
            _context = context;
        }

        public async Task<IReadOnlyList<UserDeviceToken>> GetActiveTokensByUserIdAsync(Guid userId)
        {
            return await _context.UserDeviceTokens
                .Where(t => t.UserId == userId && t.IsActive && !t.IsDeleted && !string.IsNullOrWhiteSpace(t.Token))
                .ToListAsync();
        }

        public async Task<IReadOnlyList<UserDeviceToken>> GetActiveTokensByUserIdsAsync(IEnumerable<Guid> userIds)
        {
            var idList = userIds.Distinct().ToList();
            return await _context.UserDeviceTokens
                .Where(t => idList.Contains(t.UserId) && t.IsActive && !t.IsDeleted && !string.IsNullOrWhiteSpace(t.Token))
                .ToListAsync();
        }

        public async Task<IReadOnlyList<UserDeviceToken>> GetActiveJobSeekerTokensAsync()
        {
            var jobSeekerIds = await _context.JobSeekerProfiles
                .Where(p => !p.IsDeleted)
                .Select(p => p.Id)
                .ToListAsync();

            return await _context.UserDeviceTokens
                .Where(t => t.IsActive && !t.IsDeleted && !string.IsNullOrWhiteSpace(t.Token) &&
                           (jobSeekerIds.Contains(t.UserId) || t.DeviceType == "Android" || t.DeviceType == "iOS"))
                .ToListAsync();
        }

        public async Task<IReadOnlyList<UserDeviceToken>> GetAllActiveTokensAsync()
        {
            return await _context.UserDeviceTokens
                .Where(t => t.IsActive && !t.IsDeleted && !string.IsNullOrWhiteSpace(t.Token))
                .ToListAsync();
        }

        public async Task RegisterOrUpdateTokenAsync(Guid userId, string token, string deviceType)
        {
            var trimmedToken = token.Trim();
            var existing = await _context.UserDeviceTokens
                .FirstOrDefaultAsync(t => t.Token == trimmedToken && !t.IsDeleted);

            if (existing != null)
            {
                existing.UserId = userId;
                existing.DeviceType = !string.IsNullOrWhiteSpace(deviceType) ? deviceType.Trim() : existing.DeviceType;
                existing.IsActive = true;
                existing.ModifiedOn = DateTime.UtcNow;
                _context.UserDeviceTokens.Update(existing);
            }
            else
            {
                var newToken = new UserDeviceToken
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    Token = trimmedToken,
                    DeviceType = !string.IsNullOrWhiteSpace(deviceType) ? deviceType.Trim() : "Web",
                    IsActive = true,
                    CreatedOn = DateTime.UtcNow,
                    ModifiedOn = DateTime.UtcNow,
                    IsDeleted = false
                };
                await _context.UserDeviceTokens.AddAsync(newToken);
            }

            await _context.SaveChangesAsync();
        }

        public async Task DeactivateTokenAsync(string token)
        {
            var trimmedToken = token.Trim();
            var existing = await _context.UserDeviceTokens
                .FirstOrDefaultAsync(t => t.Token == trimmedToken && !t.IsDeleted);

            if (existing != null)
            {
                existing.IsActive = false;
                existing.ModifiedOn = DateTime.UtcNow;
                _context.UserDeviceTokens.Update(existing);
                await _context.SaveChangesAsync();
            }
        }
    }
}
