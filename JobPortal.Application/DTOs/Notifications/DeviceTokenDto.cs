using System;

namespace JobPortal.Application.DTOs.Notifications
{
    // Dedicated request for JobSeeker Mobile App
    public class JobSeekerFcmTokenRequest
    {
        public Guid? JobSeekerId { get; set; }

        public string FcmToken { get; set; } = string.Empty;

        public string DeviceType { get; set; } = "Android"; // "Android" or "iOS"
    }

    // Dedicated request for Recruiter Web App
    public class RecruiterFcmTokenRequest
    {
        public Guid? RecruiterId { get; set; }

        public string FcmToken { get; set; } = string.Empty;

        public string DeviceType { get; set; } = "Web"; // "Web"
    }

    // Unified / General Device Token Request
    public class RegisterDeviceTokenRequest
    {
        public Guid? UserId { get; set; }

        public Guid? JobSeekerId { get; set; }

        public Guid? RecruiterId { get; set; }

        public string? DeviceToken { get; set; }

        public string? FcmToken { get; set; }

        public string DeviceType { get; set; } = "Web"; // "Web", "Android", "iOS"
    }

    public class UnregisterDeviceTokenRequest
    {
        public string? DeviceToken { get; set; }

        public string? FcmToken { get; set; }
    }

    public class TestPushNotificationRequest
    {
        public string? DeviceToken { get; set; }

        public string? FcmToken { get; set; }

        public Guid? UserId { get; set; }

        public Guid? JobSeekerId { get; set; }

        public Guid? RecruiterId { get; set; }

        public string Title { get; set; } = "InterviewSpot Test Notification";

        public string Message { get; set; } = "Push notification delivered successfully!";
    }
}
