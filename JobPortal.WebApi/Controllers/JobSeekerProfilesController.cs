using JobPortal.Application.Contracts.Persistence;
using JobPortal.Application.DTOs.Notifications;
using JobPortal.Application.Features.JobSeekers.Commands.RegisterJobSeeker;
using Microsoft.AspNetCore.Http;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using JobPortal.Application.Features.RegisterJobSeeker.Command.UpdateJobSeekerProfile;
using JobPortal.Application.Features.RegisterJobSeeker.Queries.GetAllJobSeekerProfiles;
using JobPortal.Application.Features.RegisterJobSeeker.Queries.GetJobSeekerProfileById;
using JobPortal.Application.Features.RegisterJobSeeker.Command.DeleteJobSeekerProfile;
using JobPortal.Application.Features.RegisterJobSeeker.Queries.LoginJobSeeker;
using JobPortal.Application.Features.Jobs.Queries.SearchJobs;
using JobPortal.Application.Features.Jobs.Queries.GetAllJobs;
using JobPortal.Application.Features.Dashboard.Queries.GetJobSeekerDashboard;
using JobPortal.Application.DTOs.SavedJobs;
using JobPortal.Application.Features.SavedJobs.Commands.DeleteSavedJob;
using JobPortal.Application.Features.SavedJobs.Commands.SaveJob;
using JobPortal.Application.Features.SavedJobs.Queries.GetSavedJobs;
using JobPortal.Application.Features.Notifications.Commands.MarkAllNotificationsAsRead;
using JobPortal.Application.Features.Notifications.Commands.MarkNotificationAsRead;
using JobPortal.Application.Features.Notifications.Queries.GetNotificationCount;
using JobPortal.Application.Features.Notifications.Queries.GetNotifications;
using JobPortal.Application.Features.AppInfo.Queries.GetAppInfo;
using JobPortal.Application.Features.AppInfo.Queries.GetPrivacyPolicy;
using JobPortal.Application.Features.AppInfo.Queries.GetTermsAndConditions;
using JobPortal.Application.Features.JobApplications.Queries.GetApplicationsByJobSeeker;
using JobPortal.Application.Features.Auth.Commands.RefreshToken;
using JobPortal.Application.Features.Jobs.Queries.GetFilterPreferences;

namespace JobPortal.WebApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class JobSeekerProfilesController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly IUnitOfWork _unitOfWork;

        public JobSeekerProfilesController(IMediator mediator, IUnitOfWork unitOfWork) { 
        
            _mediator = mediator;
            _unitOfWork = unitOfWork;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var result = await _mediator.Send(
                new GetAllJobSeekerProfilesQuery());

            return Ok(result);
        }

        [HttpGet("my-profile")]
        public async Task<IActionResult> GetMyProfile([FromQuery] Guid? jobSeekerId = null)
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;

            Guid profileId;
            if (jobSeekerId.HasValue && jobSeekerId.Value != Guid.Empty)
            {
                profileId = jobSeekerId.Value;
            }
            else if (!string.IsNullOrEmpty(userIdClaim) && Guid.TryParse(userIdClaim, out var claimId))
            {
                profileId = claimId;
            }
            else
            {
                return Unauthorized(new
                {
                    Success = false,
                    Message = "Invalid or missing token claims or jobSeekerId."
                });
            }

            var result = await _mediator.Send(
                new GetJobSeekerProfileByIdQuery
                {
                    Id = profileId
                });

            if (result == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = "Job seeker profile not found."
                });
            }

            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var result = await _mediator.Send(
                new GetJobSeekerProfileByIdQuery
                {
                    Id = id
                });

            if (result == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = "Job seeker profile not found."
                });
            }

            return Ok(result);
        }
        [HttpPost("register")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> Register(
     [FromForm] RegisterJobSeekerCommand command)
        {
            // If user is authenticated (e.g. Google login), always use their token ID
            // so we update the SAME profile instead of creating a duplicate
            if (!command.JobSeekerId.HasValue || command.JobSeekerId == Guid.Empty)
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? User.FindFirst("sub")?.Value;
                if (Guid.TryParse(userIdClaim, out var tokenId))
                {
                    command.JobSeekerId = tokenId;
                }
            }

            var result = await _mediator.Send(command);

            return Ok(new
            {
                Success = true,
                Message = "Job seeker profile completed successfully.",
                JobSeekerId = result.JobSeekerId,
                Token = result.Token,
                RefreshToken = result.RefreshToken,
                IsProfileCompleted = result.IsProfileCompleted
            });
        }

        [HttpPut("{id}")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> Update(
    Guid id,
    [FromForm] UpdateJobSeekerProfileCommand command)
        {
            command.Id = id;

            await _mediator.Send(command);

            return Ok(new
            {
                Success = true,
                Message = "Profile updated successfully."
            });
        }
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            await _mediator.Send(
                new DeleteJobSeekerProfileCommand
                {
                    Id = id
                });

            return Ok(new
            {
                Success = true,
                Message = "Account deleted successfully."
            });
        }
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] JobSeekerLoginQuery query)
        {
            var result = await _mediator.Send(query);

            if (result == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = "Mobile number not registered."
                });
            }

            return Ok(new
            {
                Success = true,
                User = result
            });
        }

        [HttpPost("refresh-token")]
        public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenCommand command)
        {
            var result = await _mediator.Send(command);

            return Ok(result);
        }
        [HttpGet("JobsList")]
        public async Task<IActionResult> GetAllJobs()
        {
            var result = await _mediator.Send(
                new SearchJobsQuery
                {
                    PageNumber = 1,
                    PageSize = 100
                });

            return Ok(result);
        }
        [HttpGet("Fulljoblist")]
        public async Task<IActionResult> GetAllJobList(
            [FromQuery] Guid? jobSeekerId = null,
            [FromQuery] string? keyword = null,
            [FromQuery] string? role = null,
            [FromQuery] string? location = null,
            [FromQuery] string? experience = null,
            [FromQuery] string? workMode = null,
            [FromQuery] string? jobType = null,
            [FromQuery] decimal? minSalary = null,
            [FromQuery] decimal? maxSalary = null)
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;
            Guid? seekerId = (jobSeekerId.HasValue && jobSeekerId.Value != Guid.Empty)
                ? jobSeekerId
                : (Guid.TryParse(userIdClaim, out var id) ? id : null);

            var result = await _mediator.Send(new GetAllJobsQuery
            {
                JobSeekerId = seekerId,
                Keyword = keyword,
                Role = role,
                Location = location,
                Experience = experience,
                WorkMode = workMode,
                JobType = jobType,
                MinSalary = minSalary,
                MaxSalary = maxSalary
            });

            return Ok(new
            {
                Success = true,
                Jobs = result
            });
        }

        [HttpGet("filterpreferancedata")]
        [HttpGet("filter-preferences")]
        public async Task<IActionResult> GetFilterPreferences()
        {
            var result = await _mediator.Send(new GetFilterPreferencesQuery());

            return Ok(new
            {
                Success = true,
                Data = result
            });
        }

        [HttpGet("dashboard")]
        public async Task<IActionResult> GetDashboard([FromQuery] Guid? jobSeekerId = null)
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;
            Guid? seekerId = (jobSeekerId.HasValue && jobSeekerId.Value != Guid.Empty)
                ? jobSeekerId
                : (Guid.TryParse(userIdClaim, out var id) ? id : null);

            var result = await _mediator.Send(new GetJobSeekerDashboardQuery { JobSeekerId = seekerId });

            return Ok(new
            {
                Success = true,
                Data = result
            });
        }

        // ======================= Applied Jobs =======================
        [HttpGet("applied-jobs")]
        public async Task<IActionResult> GetAppliedJobs([FromQuery] string? status = null)
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;

            if (!Guid.TryParse(userIdClaim, out var seekerId))
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing token claims." });

            var result = await _mediator.Send(new GetApplicationsByJobSeekerQuery
            {
                JobSeekerId = seekerId,
                Status = status
            });

            return Ok(new
            {
                Success = true,
                TotalCount = result.Count,
                Data = result
            });
        }

        // ======================= Saved Jobs =======================
        [HttpGet("saved-jobs")]
        public async Task<IActionResult> GetSavedJobs()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;

            if (!Guid.TryParse(userIdClaim, out var seekerId))
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing token claims." });

            var result = await _mediator.Send(new GetSavedJobsQuery { JobSeekerProfileId = seekerId });

            return Ok(new
            {
                Success = true,
                TotalCount = result.Count,
                Data = result
            });
        }

        [HttpPost("saved-jobs")]
        public async Task<IActionResult> SaveJob([FromBody] SaveJobRequestDto request)
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;

            if (!Guid.TryParse(userIdClaim, out var seekerId))
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing token claims." });

            if (request == null || request.JobId == Guid.Empty)
                return BadRequest(new { Success = false, Message = "JobId is required." });

            try
            {
                var result = await _mediator.Send(new SaveJobCommand
                {
                    JobSeekerProfileId = seekerId,
                    JobId = request.JobId
                });

                return Ok(new
                {
                    Success = true,
                    Message = "Job saved successfully.",
                    Data = result
                });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { Success = false, Message = ex.Message });
            }
        }

        [HttpDelete("saved-jobs/{jobId}")]
        public async Task<IActionResult> DeleteSavedJob(Guid jobId)
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;

            if (!Guid.TryParse(userIdClaim, out var seekerId))
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing token claims." });

            var success = await _mediator.Send(new DeleteSavedJobCommand
            {
                JobSeekerProfileId = seekerId,
                JobId = jobId
            });

            if (!success)
                return NotFound(new { Success = false, Message = "Saved job not found or already removed." });

            return Ok(new
            {
                Success = true,
                Message = "Job removed from saved jobs successfully."
            });
        }

        // ======================= Notifications =======================
        [HttpGet("notifications")]
        public async Task<IActionResult> GetNotifications()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;

            if (!Guid.TryParse(userIdClaim, out var seekerId))
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing token claims." });

            var result = await _mediator.Send(new GetNotificationsQuery { UserId = seekerId });

            return Ok(result);
        }

        [HttpGet("notifications/count")]
        public async Task<IActionResult> GetNotificationCount()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;

            if (!Guid.TryParse(userIdClaim, out var seekerId))
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing token claims." });

            var result = await _mediator.Send(new GetNotificationCountQuery { UserId = seekerId });

            return Ok(result);
        }

        [HttpPut("notifications/{id}/read")]
        public async Task<IActionResult> MarkNotificationAsRead(Guid id)
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;

            if (!Guid.TryParse(userIdClaim, out var seekerId))
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing token claims." });

            await _mediator.Send(new MarkNotificationAsReadCommand
            {
                NotificationId = id,
                UserId = seekerId
            });

            return Ok(new
            {
                Success = true,
                Message = "Notification marked as read."
            });
        }

        [HttpPut("notifications/read-all")]
        public async Task<IActionResult> MarkAllNotificationsAsRead()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;

            if (!Guid.TryParse(userIdClaim, out var seekerId))
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing token claims." });

            await _mediator.Send(new MarkAllNotificationsAsReadCommand
            {
                UserId = seekerId
            });

            return Ok(new
            {
                Success = true,
                Message = "All notifications marked as read."
            });
        }

        // ======================= App Info & Legal =======================
        [AllowAnonymous]
        [HttpGet("about")]
        public async Task<IActionResult> GetAboutApp()
        {
            var result = await _mediator.Send(new GetAppInfoQuery());
            return Ok(new
            {
                Success = true,
                Data = result
            });
        }

        [AllowAnonymous]
        [HttpGet("privacy-policy")]
        public async Task<IActionResult> GetPrivacyPolicy()
        {
            var result = await _mediator.Send(new GetPrivacyPolicyQuery());
            return Ok(new
            {
                Success = true,
                Data = result
            });
        }

        [AllowAnonymous]
        [HttpGet("terms-and-conditions")]
        public async Task<IActionResult> GetTermsAndConditions()
        {
            var result = await _mediator.Send(new GetTermsAndConditionsQuery());
            return Ok(new
            {
                Success = true,
                Data = result
            });
        }

        // ======================= JobSeeker Mobile FCM Token =======================
        [AllowAnonymous]
        [HttpPost("fcm-token")]
        public async Task<IActionResult> RegisterFcmToken([FromBody] JobSeekerFcmTokenRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.FcmToken))
            {
                return BadRequest(new { Success = false, Message = "FcmToken is required." });
            }

            var seekerId = request.JobSeekerId;
            if (seekerId == null)
            {
                var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
                if (Guid.TryParse(claim, out var parsed))
                    seekerId = parsed;
            }

            if (seekerId == null)
            {
                return BadRequest(new { Success = false, Message = "JobSeekerId or Bearer token is required." });
            }

            var deviceType = !string.IsNullOrWhiteSpace(request.DeviceType) ? request.DeviceType : "Android";

            await _unitOfWork.UserDeviceTokens.RegisterOrUpdateTokenAsync(
                seekerId.Value,
                request.FcmToken,
                deviceType);

            return Ok(new
            {
                Success = true,
                Message = "JobSeeker FCM token registered successfully.",
                JobSeekerId = seekerId.Value,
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
                Message = "JobSeeker FCM token unregistered successfully."
            });
        }
    }
}
