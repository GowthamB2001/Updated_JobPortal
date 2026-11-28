using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace JobPortal.Application.Contracts.Infrastructure
{
    public interface IPushNotificationService
    {
        Task SendNotificationToUserAsync(Guid userId, string title, string message, string type = "General", string? targetUrl = null, Dictionary<string, string>? data = null);

        Task SendNotificationToUsersAsync(IEnumerable<Guid> userIds, string title, string message, string type = "General", string? targetUrl = null, Dictionary<string, string>? data = null);

        Task SendNotificationToTokenAsync(string deviceToken, string title, string message, Dictionary<string, string>? data = null);

        Task BroadcastToJobSeekersAsync(string title, string message, string type = "General", string? targetUrl = null, Dictionary<string, string>? data = null, IEnumerable<Guid>? targetUserIds = null);
    }
}
