using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using JobPortal.Application.Contracts.Infrastructure;
using JobPortal.Application.Contracts.Persistence;
using JobPortal.Domain.Domain.Entities;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace JobPortal.Infrastructure.Services
{
    public class FirebasePushNotificationService : IPushNotificationService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<FirebasePushNotificationService> _logger;
        private static readonly object _initLock = new();
        private static bool _isInitialized = false;

        public FirebasePushNotificationService(
            IUnitOfWork unitOfWork,
            ILogger<FirebasePushNotificationService> logger)
        {
            _unitOfWork = unitOfWork;
            _logger = logger;
            EnsureFirebaseInitialized();
        }

        private void EnsureFirebaseInitialized()
        {
            if (_isInitialized || FirebaseApp.DefaultInstance != null)
            {
                _isInitialized = true;
                return;
            }

            lock (_initLock)
            {
                if (_isInitialized || FirebaseApp.DefaultInstance != null)
                {
                    _isInitialized = true;
                    return;
                }

                try
                {
                    var possiblePaths = new[]
                    {
                        Path.Combine(AppContext.BaseDirectory, "firebase-service-account.json"),
                        Path.Combine(AppContext.BaseDirectory, "interview-spot-2dc4f-firebase-adminsdk-fbsvc-9e10e0d1ff.json"),
                        Path.Combine(Directory.GetCurrentDirectory(), "firebase-service-account.json"),
                        Path.Combine(Directory.GetCurrentDirectory(), "interview-spot-2dc4f-firebase-adminsdk-fbsvc-9e10e0d1ff.json"),
                        "/var/www/jobportal/firebase-service-account.json",
                        "/var/www/jobportal/interview-spot-2dc4f-firebase-adminsdk-fbsvc-9e10e0d1ff.json"
                    };

                    string? credentialPath = possiblePaths.FirstOrDefault(p => File.Exists(p));

                    if (!string.IsNullOrEmpty(credentialPath))
                    {
                        FirebaseApp.Create(new AppOptions
                        {
                            Credential = GoogleCredential.FromFile(credentialPath)
                        });
                        _isInitialized = true;
                        _logger.LogInformation("Firebase Admin SDK initialized successfully using credential at {Path}", credentialPath);
                    }
                    else
                    {
                        _logger.LogWarning("Firebase service account credentials file not found in searched locations. Push notifications will be queued in-app only.");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to initialize Firebase Admin SDK.");
                }
            }
        }

        public async Task SendNotificationToUserAsync(
            Guid userId,
            string title,
            string message,
            string type = "General",
            string? targetUrl = null,
            Dictionary<string, string>? data = null)
        {
            // 1. Always record in-app notification in DB
            try
            {
                var notification = new Domain.Domain.Entities.Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    Title = title,
                    Message = message,
                    Type = type,
                    TargetUrl = targetUrl,
                    IsRead = false,
                    CreatedOn = DateTime.UtcNow,
                    ModifiedOn = DateTime.UtcNow,
                    IsDeleted = false
                };

                await _unitOfWork.Notifications.AddAsync(notification);
                await _unitOfWork.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving in-app notification for user {UserId}", userId);
            }

            // 2. Send Push Notification via Firebase FCM
            if (FirebaseApp.DefaultInstance == null)
            {
                _logger.LogWarning("Firebase is not initialized. Skipping FCM push for user {UserId}", userId);
                return;
            }

            try
            {
                var userTokens = await _unitOfWork.UserDeviceTokens.GetActiveTokensByUserIdAsync(userId);
                if (userTokens == null || userTokens.Count == 0)
                {
                    _logger.LogInformation("No active device tokens found for user {UserId}", userId);
                    return;
                }

                var tokenStrings = userTokens.Select(t => t.Token).Distinct().ToList();

                var fcmData = data ?? new Dictionary<string, string>();
                if (!fcmData.ContainsKey("title")) fcmData["title"] = title;
                if (!fcmData.ContainsKey("message")) fcmData["message"] = message;
                if (!fcmData.ContainsKey("type")) fcmData["type"] = type;
                if (!string.IsNullOrWhiteSpace(targetUrl) && !fcmData.ContainsKey("targetUrl")) fcmData["targetUrl"] = targetUrl;

                var multicast = new MulticastMessage
                {
                    Tokens = tokenStrings,
                    Notification = new FirebaseAdmin.Messaging.Notification
                    {
                        Title = title,
                        Body = message
                    },
                    Data = fcmData,
                    Webpush = new WebpushConfig
                    {
                        Notification = new WebpushNotification
                        {
                            Title = title,
                            Body = message,
                            Icon = "/favicon.ico"
                        }
                    }
                };

                var response = await FirebaseMessaging.DefaultInstance.SendMulticastAsync(multicast);
                _logger.LogInformation("FCM Push sent to user {UserId}. Success: {SuccessCount}, Failure: {FailureCount}",
                    userId, response.SuccessCount, response.FailureCount);

                // Handle dead or unregistered tokens
                if (response.FailureCount > 0)
                {
                    for (int i = 0; i < response.Responses.Count; i++)
                    {
                        if (!response.Responses[i].IsSuccess)
                        {
                            var err = response.Responses[i].Exception;
                            if (err != null && (err.MessagingErrorCode == MessagingErrorCode.Unregistered ||
                                                err.MessagingErrorCode == MessagingErrorCode.InvalidArgument))
                            {
                                await _unitOfWork.UserDeviceTokens.DeactivateTokenAsync(tokenStrings[i]);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send FCM push notification to user {UserId}", userId);
            }
        }

        public async Task SendNotificationToUsersAsync(
            IEnumerable<Guid> userIds,
            string title,
            string message,
            string type = "General",
            string? targetUrl = null,
            Dictionary<string, string>? data = null)
        {
            foreach (var userId in userIds.Distinct())
            {
                await SendNotificationToUserAsync(userId, title, message, type, targetUrl, data);
            }
        }

        public async Task SendNotificationToTokenAsync(
            string deviceToken,
            string title,
            string message,
            Dictionary<string, string>? data = null)
        {
            if (FirebaseApp.DefaultInstance == null)
            {
                _logger.LogWarning("Firebase is not initialized. Skipping FCM push for token.");
                return;
            }

            try
            {
                var fcmData = data ?? new Dictionary<string, string>();
                if (!fcmData.ContainsKey("title")) fcmData["title"] = title;
                if (!fcmData.ContainsKey("message")) fcmData["message"] = message;

                var msg = new Message
                {
                    Token = deviceToken.Trim(),
                    Notification = new FirebaseAdmin.Messaging.Notification
                    {
                        Title = title,
                        Body = message
                    },
                    Data = fcmData,
                    Webpush = new WebpushConfig
                    {
                        Notification = new WebpushNotification
                        {
                            Title = title,
                            Body = message,
                            Icon = "/favicon.ico"
                        }
                    }
                };

                var response = await FirebaseMessaging.DefaultInstance.SendAsync(msg);
                _logger.LogInformation("FCM direct push response: {Response}", response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send direct FCM push notification to token.");
                throw;
            }
        }

        public async Task BroadcastToJobSeekersAsync(
            string title,
            string message,
            string type = "General",
            string? targetUrl = null,
            Dictionary<string, string>? data = null,
            IEnumerable<Guid>? targetUserIds = null)
        {
            try
            {
                IReadOnlyList<UserDeviceToken> tokens;
                List<Guid> userIdsToNotify;

                if (targetUserIds != null && targetUserIds.Any())
                {
                    userIdsToNotify = targetUserIds.Distinct().ToList();
                    tokens = await _unitOfWork.UserDeviceTokens.GetActiveTokensByUserIdsAsync(userIdsToNotify);
                }
                else
                {
                    tokens = await _unitOfWork.UserDeviceTokens.GetActiveJobSeekerTokensAsync();
                    userIdsToNotify = tokens.Select(t => t.UserId).Distinct().ToList();
                }

                // 1. Batch record in-app notifications
                if (userIdsToNotify.Count > 0)
                {
                    var notifications = userIdsToNotify.Select(uId => new Domain.Domain.Entities.Notification
                    {
                        Id = Guid.NewGuid(),
                        UserId = uId,
                        Title = title,
                        Message = message,
                        Type = type,
                        TargetUrl = targetUrl,
                        IsRead = false,
                        CreatedOn = DateTime.UtcNow,
                        ModifiedOn = DateTime.UtcNow,
                        IsDeleted = false
                    }).ToList();

                    await _unitOfWork.Notifications.AddRangeAsync(notifications);
                    await _unitOfWork.SaveChangesAsync();
                }

                // 2. Multicast FCM push notifications
                if (FirebaseApp.DefaultInstance == null || tokens.Count == 0)
                {
                    return;
                }

                var tokenStrings = tokens.Select(t => t.Token).Distinct().ToList();
                var fcmData = data ?? new Dictionary<string, string>();
                if (!fcmData.ContainsKey("title")) fcmData["title"] = title;
                if (!fcmData.ContainsKey("message")) fcmData["message"] = message;
                if (!fcmData.ContainsKey("type")) fcmData["type"] = type;
                if (!string.IsNullOrWhiteSpace(targetUrl) && !fcmData.ContainsKey("targetUrl")) fcmData["targetUrl"] = targetUrl;

                // Multicast accepts up to 500 tokens per message
                var chunks = tokenStrings
                    .Select((token, index) => new { token, index })
                    .GroupBy(x => x.index / 500)
                    .Select(g => g.Select(x => x.token).ToList())
                    .ToList();

                foreach (var chunk in chunks)
                {
                    var multicast = new MulticastMessage
                    {
                        Tokens = chunk,
                        Notification = new FirebaseAdmin.Messaging.Notification
                        {
                            Title = title,
                            Body = message
                        },
                        Data = fcmData,
                        Webpush = new WebpushConfig
                        {
                            Notification = new WebpushNotification
                            {
                                Title = title,
                                Body = message,
                                Icon = "/favicon.ico"
                            }
                        }
                    };

                    await FirebaseMessaging.DefaultInstance.SendMulticastAsync(multicast);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to broadcast notifications to job seekers.");
            }
        }
    }
}
