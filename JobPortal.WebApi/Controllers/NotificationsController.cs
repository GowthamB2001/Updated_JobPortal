using JobPortal.Application.Contracts.Infrastructure;
using JobPortal.Application.Contracts.Persistence;
using JobPortal.Application.DTOs.Notifications;
using JobPortal.Application.Features.Notifications.Commands.MarkAllNotificationsAsRead;
using JobPortal.Application.Features.Notifications.Commands.MarkNotificationAsRead;
using JobPortal.Application.Features.Notifications.Queries.GetNotificationCount;
using JobPortal.Application.Features.Notifications.Queries.GetNotifications;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Security.Claims;
using System.Threading.Tasks;

namespace JobPortal.WebApi.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class NotificationsController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPushNotificationService _pushNotificationService;

        public NotificationsController(
            IMediator mediator,
            IUnitOfWork unitOfWork,
            IPushNotificationService pushNotificationService)
        {
            _mediator = mediator;
            _unitOfWork = unitOfWork;
            _pushNotificationService = pushNotificationService;
        }

        private Guid? GetCurrentUserId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;

            if (Guid.TryParse(claim, out var id))
                return id;

            return null;
        }

        // 1. Notification Count API
        [HttpGet("count")]
        public async Task<IActionResult> GetCount()
        {
            var userId = GetCurrentUserId();
            if (userId == null)
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing token claims." });

            var result = await _mediator.Send(new GetNotificationCountQuery
            {
                UserId = userId.Value
            });

            return Ok(result);
        }

        // 2. Notification List API
        [HttpGet]
        public async Task<IActionResult> GetList()
        {
            var userId = GetCurrentUserId();
            if (userId == null)
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing token claims." });

            var result = await _mediator.Send(new GetNotificationsQuery
            {
                UserId = userId.Value
            });

            return Ok(result);
        }

        // 3. Mark Single Notification As Read API
        [HttpPut("{id}/read")]
        public async Task<IActionResult> MarkAsRead(Guid id)
        {
            var userId = GetCurrentUserId();
            if (userId == null)
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing token claims." });

            await _mediator.Send(new MarkNotificationAsReadCommand
            {
                NotificationId = id,
                UserId = userId.Value
            });

            return Ok(new
            {
                Success = true,
                Message = "Notification marked as read."
            });
        }

        // 4. Mark All Notifications As Read API
        [HttpPut("read-all")]
        public async Task<IActionResult> MarkAllAsRead()
        {
            var userId = GetCurrentUserId();
            if (userId == null)
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing token claims." });

            await _mediator.Send(new MarkAllNotificationsAsReadCommand
            {
                UserId = userId.Value
            });

            return Ok(new
            {
                Success = true,
                Message = "All notifications marked as read."
            });
        }

        // 5. Dedicated API: Register FCM Token for JobSeeker Mobile App
        [AllowAnonymous]
        [HttpPost("jobseeker/fcm-token")]
        public async Task<IActionResult> RegisterJobSeekerFcmToken([FromBody] JobSeekerFcmTokenRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.FcmToken))
            {
                return BadRequest(new { Success = false, Message = "FcmToken is required." });
            }

            var userId = request.JobSeekerId ?? GetCurrentUserId();
            if (userId == null)
            {
                return BadRequest(new { Success = false, Message = "JobSeekerId or Bearer token is required." });
            }

            var deviceType = !string.IsNullOrWhiteSpace(request.DeviceType) ? request.DeviceType : "Android";

            await _unitOfWork.UserDeviceTokens.RegisterOrUpdateTokenAsync(
                userId.Value,
                request.FcmToken,
                deviceType);

            return Ok(new
            {
                Success = true,
                Message = "JobSeeker FCM token registered successfully.",
                JobSeekerId = userId.Value,
                DeviceType = deviceType
            });
        }

        // 6. Dedicated API: Register FCM Token for Recruiter Website
        [AllowAnonymous]
        [HttpPost("recruiter/fcm-token")]
        public async Task<IActionResult> RegisterRecruiterFcmToken([FromBody] RecruiterFcmTokenRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.FcmToken))
            {
                return BadRequest(new { Success = false, Message = "FcmToken is required." });
            }

            var userId = request.RecruiterId ?? GetCurrentUserId();
            if (userId == null)
            {
                return BadRequest(new { Success = false, Message = "RecruiterId or Bearer token is required." });
            }

            var deviceType = !string.IsNullOrWhiteSpace(request.DeviceType) ? request.DeviceType : "Web";

            await _unitOfWork.UserDeviceTokens.RegisterOrUpdateTokenAsync(
                userId.Value,
                request.FcmToken,
                deviceType);

            return Ok(new
            {
                Success = true,
                Message = "Recruiter FCM token registered successfully.",
                RecruiterId = userId.Value,
                DeviceType = deviceType
            });
        }

        // 7. Unified API: Register Device / FCM Token (Accepts any user type & device)
        [AllowAnonymous]
        [HttpPost("device-token")]
        [HttpPost("fcm-token")]
        public async Task<IActionResult> RegisterDeviceToken([FromBody] RegisterDeviceTokenRequest request)
        {
            var token = !string.IsNullOrWhiteSpace(request.FcmToken) ? request.FcmToken : request.DeviceToken;
            if (string.IsNullOrWhiteSpace(token))
            {
                return BadRequest(new { Success = false, Message = "DeviceToken or FcmToken is required." });
            }

            var userId = request.JobSeekerId ?? request.RecruiterId ?? request.UserId ?? GetCurrentUserId();
            if (userId == null)
            {
                return BadRequest(new { Success = false, Message = "UserId, JobSeekerId, RecruiterId, or Bearer token is required." });
            }

            await _unitOfWork.UserDeviceTokens.RegisterOrUpdateTokenAsync(
                userId.Value,
                token,
                request.DeviceType ?? "Web");

            return Ok(new
            {
                Success = true,
                Message = "FCM device token registered successfully.",
                UserId = userId.Value,
                DeviceType = request.DeviceType ?? "Web"
            });
        }

        // 8. Unregister Device / FCM Token API (on Logout)
        [AllowAnonymous]
        [HttpDelete("device-token")]
        [HttpDelete("fcm-token")]
        public async Task<IActionResult> UnregisterDeviceToken([FromBody] UnregisterDeviceTokenRequest request)
        {
            var token = !string.IsNullOrWhiteSpace(request.FcmToken) ? request.FcmToken : request.DeviceToken;
            if (string.IsNullOrWhiteSpace(token))
            {
                return BadRequest(new { Success = false, Message = "DeviceToken or FcmToken is required." });
            }

            await _unitOfWork.UserDeviceTokens.DeactivateTokenAsync(token);

            return Ok(new
            {
                Success = true,
                Message = "FCM device token unregistered successfully."
            });
        }

        // 9. Send Test Push Notification API
        [AllowAnonymous]
        [HttpPost("test-push")]
        public async Task<IActionResult> SendTestPush([FromBody] TestPushNotificationRequest request)
        {
            var title = string.IsNullOrWhiteSpace(request.Title) ? "InterviewSpot Test" : request.Title;
            var message = string.IsNullOrWhiteSpace(request.Message) ? "Push notification working!" : request.Message;
            var token = !string.IsNullOrWhiteSpace(request.FcmToken) ? request.FcmToken : request.DeviceToken;

            if (!string.IsNullOrWhiteSpace(token))
            {
                await _pushNotificationService.SendNotificationToTokenAsync(token, title, message);
                return Ok(new { Success = true, Message = "Test push sent to device token." });
            }

            var userId = request.JobSeekerId ?? request.RecruiterId ?? request.UserId ?? GetCurrentUserId();
            if (userId != null)
            {
                await _pushNotificationService.SendNotificationToUserAsync(userId.Value, title, message, type: "Test");
                return Ok(new { Success = true, Message = $"Test push sent to user {userId.Value}." });
            }

            return BadRequest(new { Success = false, Message = "Either FcmToken / DeviceToken or UserId / JobSeekerId / RecruiterId must be provided." });
        }
    }
}
