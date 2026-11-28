using JobPortal.Application.Contracts.Persistence;
using JobPortal.Application.DTOs.Notifications;
using JobPortal.Application.Features.Auth.Commands.RefreshToken;
using JobPortal.Application.Features.Recruiters.Commands.CreateRecruits;
using JobPortal.Application.Features.Recruiters.Queries.GetAllRecruiters;
using JobPortal.Application.Features.Recruiters.Queries.GetRecruiterById;
using JobPortal.Application.Features.Recruiters.Queries.GetMyRecruiterProfile;
using JobPortal.Application.Features.Recruiters.Commands.UpdateRecruiter;
using JobPortal.Application.Features.Recruiters.Commands.DeleteRecruiter;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace JobPortal.WebApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class RecruitersController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly IUnitOfWork _unitOfWork;

        public RecruitersController(
            IMediator mediator,
            IUnitOfWork unitOfWork)
        {
            _mediator = mediator;
            _unitOfWork = unitOfWork;
        }

        [Authorize]
        [HttpGet("my-profile")]
        public async Task<IActionResult> GetMyProfile()
        {
            var recruiterIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;

            if (string.IsNullOrEmpty(recruiterIdClaim) || !Guid.TryParse(recruiterIdClaim, out var recruiterId))
            {
                return Unauthorized(new
                {
                    Success = false,
                    Message = "Invalid or missing recruiter token claims."
                });
            }

            var result = await _mediator.Send(new GetMyRecruiterProfileQuery
            {
                RecruiterId = recruiterId
            });

            if (result == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = "Recruiter profile not found."
                });
            }

            return Ok(result);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        public async Task<IActionResult> Create(
            CreateRecruiterCommand command)
        {
            return Ok(
                await _mediator.Send(command));
        }

        [Authorize(Roles = "Admin,Recruiter")]
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(
            Guid id)
        {
            return Ok(
                await _mediator.Send(
                    new GetRecruiterByIdQuery
                    {
                        Id = id
                    }));
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            return Ok(
                await _mediator.Send(
                    new GetAllRecruitersQuery()));
        }

        [Authorize(Roles = "Admin,Recruiter")]
        [HttpPut]
        public async Task<IActionResult> Update(
    UpdateRecruiterCommand command)
        {
            return Ok(
                await _mediator.Send(command));
        }

        [Authorize(Roles = "Admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(
    Guid id)
        {
            return Ok(
                await _mediator.Send(
                    new DeleteRecruiterCommand
                    {
                        Id = id
                    }));
        }

        // ======================= Recruiter Web FCM Token =======================
        [AllowAnonymous]
        [HttpPost("fcm-token")]
        public async Task<IActionResult> RegisterFcmToken([FromBody] RecruiterFcmTokenRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.FcmToken))
            {
                return BadRequest(new { Success = false, Message = "FcmToken is required." });
            }

            var recruiterId = request.RecruiterId;
            if (recruiterId == null)
            {
                var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
                if (Guid.TryParse(claim, out var parsed))
                    recruiterId = parsed;
            }

            if (recruiterId == null)
            {
                return BadRequest(new { Success = false, Message = "RecruiterId or Bearer token is required." });
            }

            var deviceType = !string.IsNullOrWhiteSpace(request.DeviceType) ? request.DeviceType : "Web";

            await _unitOfWork.UserDeviceTokens.RegisterOrUpdateTokenAsync(
                recruiterId.Value,
                request.FcmToken,
                deviceType);

            return Ok(new
            {
                Success = true,
                Message = "Recruiter FCM token registered successfully.",
                RecruiterId = recruiterId.Value,
                DeviceType = deviceType
            });
        }

        [AllowAnonymous]
        [HttpDelete("fcm-token")]
        public async Task<IActionResult> UnregisterFcmToken([FromBody] UnregisterDeviceTokenRequest request)
        {
            var token = !string.IsNullOrWhiteSpace(request.FcmToken) ? request.FcmToken : request.DeviceToken;
            if (string.IsNullOrWhiteSpace(token))
            {
                return BadRequest(new { Success = false, Message = "FcmToken is required." });
            }

            await _unitOfWork.UserDeviceTokens.DeactivateTokenAsync(token);

            return Ok(new
            {
                Success = true,
                Message = "Recruiter FCM token unregistered successfully."
            });
        }

        [AllowAnonymous]
        [HttpPost("refresh-token")]
        public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenCommand command)
        {
            var result = await _mediator.Send(command);

            return Ok(result);
        }
    }
}

