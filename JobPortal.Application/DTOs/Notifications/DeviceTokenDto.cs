using System;

namespace JobPortal.Application.DTOs.Notifications
{
    public class RegisterDeviceTokenRequest
    {
        public Guid? UserId { get; set; }

        public string DeviceToken { get; set; } = string.Empty;

        public string DeviceType { get; set; } = "Web"; // "Web", "Android", "iOS"
    }

    public class UnregisterDeviceTokenRequest
    {
        public string DeviceToken { get; set; } = string.Empty;
    }

    public class TestPushNotificationRequest
    {
        public string? DeviceToken { get; set; }

        public Guid? UserId { get; set; }

        public string Title { get; set; } = "InterviewSpot Test Notification";

        public string Message { get; set; } = "Push notification delivered successfully!";
    }
}
