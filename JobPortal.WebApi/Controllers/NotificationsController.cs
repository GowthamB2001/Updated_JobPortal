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

        // 5. Register Device Token API (Web FCM or Mobile FCM)
        [AllowAnonymous]
        [HttpPost("device-token")]
        public async Task<IActionResult> RegisterDeviceToken([FromBody] RegisterDeviceTokenRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.DeviceToken))
            {
                return BadRequest(new { Success = false, Message = "DeviceToken is required." });
            }

            var userId = request.UserId ?? GetCurrentUserId();
            if (userId == null)
            {
                return BadRequest(new { Success = false, Message = "UserId or Bearer token is required." });
            }

            await _unitOfWork.UserDeviceTokens.RegisterOrUpdateTokenAsync(
                userId.Value,
                request.DeviceToken,
                request.DeviceType ?? "Web");

            return Ok(new
            {
                Success = true,
                Message = "Device token registered successfully."
            });
        }

        // 6. Unregister Device Token API (on Logout)
        [AllowAnonymous]
        [HttpDelete("device-token")]
        public async Task<IActionResult> UnregisterDeviceToken([FromBody] UnregisterDeviceTokenRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.DeviceToken))
            {
                return BadRequest(new { Success = false, Message = "DeviceToken is required." });
            }

            await _unitOfWork.UserDeviceTokens.DeactivateTokenAsync(request.DeviceToken);

            return Ok(new
            {
                Success = true,
                Message = "Device token unregistered successfully."
            });
        }

        // 7. Send Test Push Notification API
        [AllowAnonymous]
        [HttpPost("test-push")]
        public async Task<IActionResult> SendTestPush([FromBody] TestPushNotificationRequest request)
        {
            var title = string.IsNullOrWhiteSpace(request.Title) ? "InterviewSpot Test" : request.Title;
            var message = string.IsNullOrWhiteSpace(request.Message) ? "Push notification working!" : request.Message;

            if (!string.IsNullOrWhiteSpace(request.DeviceToken))
            {
                await _pushNotificationService.SendNotificationToTokenAsync(request.DeviceToken, title, message);
                return Ok(new { Success = true, Message = "Test push sent to device token." });
            }

            var userId = request.UserId ?? GetCurrentUserId();
            if (userId != null)
            {
                await _pushNotificationService.SendNotificationToUserAsync(userId.Value, title, message, type: "Test");
                return Ok(new { Success = true, Message = $"Test push sent to user {userId.Value}." });
            }

            return BadRequest(new { Success = false, Message = "Either DeviceToken or UserId must be provided." });
        }
    }
}
