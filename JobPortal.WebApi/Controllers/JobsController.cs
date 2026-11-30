using JobPortal.Application.Features.Jobs.Commands.CreateJob;
using JobPortal.Application.Features.Jobs.Commands.PublishJob;
using JobPortal.Application.Features.Jobs.Queries.GetJobById;
using JobPortal.Application.Features.Jobs.Commands.UpdateJob;
using JobPortal.Application.Features.Jobs.Commands.DeleteJob;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using JobPortal.Application.Features.Jobs.Queries.GetPagedJobs;
using JobPortal.Application.Features.Jobs.Queries.SearchJobs;
using JobPortal.Domain.Domain.Enums;
using JobPortal.Application.Features.Jobs.Queries.GetJobsByRecruiter;
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using JobPortal.Application.Features.Jobs.Commands.RenewJob;
using JobPortal.Application.Features.Jobs.Queries.GetFilterPreferences;

namespace JobPortal.WebApi.Controllers
{
    [Authorize(Roles = "Recruiter,recruiter,Admin,admin")]
    [Route("api/[controller]")]
    [ApiController]
    public class JobsController : ControllerBase
    {
        private readonly IMediator _mediator;

        public JobsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        private Guid? GetCurrentRecruiterId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value
                ?? User.FindFirst("nameid")?.Value;

            if (Guid.TryParse(claim, out var id))
                return id;

            // Direct extraction from Authorization header as fallback
            if (Request.Headers.TryGetValue("Authorization", out var authHeader))
            {
                var tokenStr = authHeader.ToString().Replace("Bearer ", "", StringComparison.OrdinalIgnoreCase).Trim();
                if (!string.IsNullOrEmpty(tokenStr))
                {
                    try
                    {
                        var handler = new JwtSecurityTokenHandler();
                        if (handler.CanReadToken(tokenStr))
                        {
                            var jwt = handler.ReadJwtToken(tokenStr);
                            var sub = jwt.Claims.FirstOrDefault(c => c.Type == "sub" || c.Type == ClaimTypes.NameIdentifier || c.Type == "nameid")?.Value;
                            if (Guid.TryParse(sub, out var jwtId))
                                return jwtId;
                        }
                    }
                    catch
                    {
                        // Ignore parsing errors
                    }
                }
            }

            return null;
        }

        [HttpGet("{id}")]
        [HttpGet("my-jobs/{id}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var result = await _mediator.Send(
                new GetJobByIdQuery
                {
                    Id = id
                });

            if (result == null)
                return NotFound(new { Success = false, Message = "Job not found." });

            // Drafts are private to the recruiter who created them
            if (result.IsDraft)
            {
                var recruiterId = GetCurrentRecruiterId();
                if (recruiterId == null || recruiterId.Value != result.RecruiterId)
                {
                    return NotFound(new { Success = false, Message = "Job not found." });
                }
            }

            return Ok(result);
        }

        [HttpPost]
        public async Task<IActionResult> Create(CreateJobCommand command)
        {
            var recruiterId = GetCurrentRecruiterId();

            if (recruiterId.HasValue && command.RecruiterId == Guid.Empty)
            {
                command.RecruiterId = recruiterId.Value;
            }

            var jobId = await _mediator.Send(command);

            return Ok(new
            {
                Success = true,
                Message = command.IsDraft ? "Job saved as draft successfully." : "Job created successfully.",
                JobId = jobId
            });
        }

        // =====================================================================
        // SAVE AS DRAFT (Dedicated endpoint for "Save as Draft" button)
        // POST /api/Jobs/save-draft OR POST /api/Jobs/draft
        // Creates a new draft or updates an existing draft if Id / JobId is provided
        // =====================================================================
        [HttpPost("save-draft")]
        [HttpPost("draft")]
        public async Task<IActionResult> SaveDraft([FromBody] CreateJobCommand command)
        {
            var recruiterId = GetCurrentRecruiterId();

            if (recruiterId == null && command.RecruiterId == Guid.Empty)
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing recruiter token claims." });

            if (recruiterId.HasValue)
            {
                command.RecruiterId = recruiterId.Value;
            }

            command.IsDraft = true;

            var jobId = await _mediator.Send(command);

            return Ok(new
            {
                Success = true,
                Message = "Job saved as draft successfully.",
                JobId = jobId,
                IsDraft = true
            });
        }

        // =====================================================================
        // UPDATE DRAFT (PUT /api/Jobs/save-draft/{id} OR PUT /api/Jobs/draft/{id})
        // =====================================================================
        [HttpPut("save-draft/{id}")]
        [HttpPut("draft/{id}")]
        [HttpPut("my-jobs/{id}/draft")]
        public async Task<IActionResult> UpdateDraft(
            Guid id,
            [FromBody] CreateJobCommand command)
        {
            var recruiterId = GetCurrentRecruiterId();

            if (recruiterId == null && command.RecruiterId == Guid.Empty)
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing recruiter token claims." });

            if (recruiterId.HasValue)
            {
                command.RecruiterId = recruiterId.Value;
            }

            command.JobId = id;
            command.IsDraft = true;

            var jobId = await _mediator.Send(command);

            return Ok(new
            {
                Success = true,
                Message = "Job draft updated successfully.",
                JobId = jobId,
                IsDraft = true
            });
        }

        // =====================================================================
        // GET ALL DRAFTS (GET /api/Jobs/drafts OR GET /api/Jobs/my-drafts)
        // =====================================================================
        [HttpGet("drafts")]
        [HttpGet("my-drafts")]
        public async Task<IActionResult> GetMyDrafts()
        {
            var recruiterId = GetCurrentRecruiterId();

            if (recruiterId == null)
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing recruiter token claims." });

            var result = await _mediator.Send(
                new GetJobsByRecruiterQuery
                {
                    RecruiterId = recruiterId.Value
                });

            var drafts = result.Where(x => x.IsDraft).ToList();

            return Ok(new
            {
                Success = true,
                TotalDrafts = drafts.Count,
                Drafts = drafts
            });
        }

        // =====================================================================
        // PUBLISH DRAFT (POST /api/Jobs/{id}/publish OR POST /api/Jobs/publish/{id})
        // Makes the draft live, sets isActive: true, triggers push notifications
        // =====================================================================
        [HttpPost("{id}/publish")]
        [HttpPost("publish/{id}")]
        [HttpPut("my-jobs/{id}/publish")]
        [HttpPut("{id}/publish")]
        public async Task<IActionResult> PublishJob(
            Guid id,
            [FromBody] PublishJobCommand? command)
        {
            var recruiterId = GetCurrentRecruiterId();

            if (recruiterId == null)
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing recruiter token claims." });

            command ??= new PublishJobCommand();
            command.JobId = id;
            command.RecruiterId = recruiterId.Value;

            var result = await _mediator.Send(command);

            return Ok(result);
        }

        // =====================================================================
        // EDIT / UPDATE JOB (Supported on both /api/Jobs/my-jobs/{id} and /api/Jobs/{id})
        // =====================================================================
        [HttpPut("{id}")]
        [HttpPut("my-jobs/{id}")]
        public async Task<IActionResult> Update(
            Guid id,
            [FromBody] UpdateJobCommand command)
        {
            var recruiterId = GetCurrentRecruiterId();

            if (recruiterId == null && command.RecruiterId == Guid.Empty)
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing recruiter token claims." });

            command.JobId = id;
            if (recruiterId.HasValue)
            {
                command.RecruiterId = recruiterId.Value;
            }

            await _mediator.Send(command);

            var updatedJob = await _mediator.Send(new GetJobByIdQuery { Id = id });

            return Ok(new
            {
                Success = true,
                Message = "Job updated successfully.",
                JobId = id,
                Data = updatedJob
            });
        }

        // =====================================================================
        // DELETE JOB (Supported on both /api/Jobs/my-jobs/{id} and /api/Jobs/{id})
        // =====================================================================
        [HttpDelete("{id}")]
        [HttpDelete("my-jobs/{id}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var recruiterId = GetCurrentRecruiterId();

            if (recruiterId == null)
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing recruiter token claims." });

            await _mediator.Send(
                new DeleteJobCommand
                {
                    JobId = id,
                    RecruiterId = recruiterId.Value
                });

            return Ok(new
            {
                Success = true,
                Message = "Job deleted successfully.",
                JobId = id
            });
        }

        [HttpGet("paged")]
        public async Task<IActionResult> GetPagedJobs(
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 10)
        {
            return Ok(
                await _mediator.Send(
                    new GetPagedJobsQuery
                    {
                        PageNumber = pageNumber,
                        PageSize = pageSize
                    }));
        }

        [HttpGet("search")]
        [AllowAnonymous]
        public async Task<IActionResult> SearchJobs(
            [FromQuery] string? keyword,
            [FromQuery] string? role,
            [FromQuery] string? location,
            [FromQuery] string? experience,
            [FromQuery] string? workMode,
            [FromQuery] JobType? jobType,
            [FromQuery] decimal? minSalary,
            [FromQuery] decimal? maxSalary,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 10)
        {
            var result = await _mediator.Send(
                new SearchJobsQuery
                {
                    Keyword = keyword,
                    Role = role,
                    Location = location,
                    Experience = experience,
                    WorkMode = workMode,
                    JobType = jobType,
                    MinSalary = minSalary,
                    MaxSalary = maxSalary,
                    PageNumber = pageNumber,
                    PageSize = pageSize
                });

            return Ok(result);
        }

        [HttpGet("filterpreferancedata")]
        [HttpGet("filter-preferences")]
        [AllowAnonymous]
        public async Task<IActionResult> GetFilterPreferences()
        {
            var result = await _mediator.Send(new GetFilterPreferencesQuery());

            return Ok(new
            {
                Success = true,
                Data = result
            });
        }

        [HttpGet("my-jobs")]
        public async Task<IActionResult> GetMyJobs()
        {
            var recruiterId = GetCurrentRecruiterId();

            if (recruiterId == null)
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing recruiter token claims." });

            var result = await _mediator.Send(
                new GetJobsByRecruiterQuery
                {
                    RecruiterId = recruiterId.Value
                });

            return Ok(result);
        }

        [HttpPut("{id}/renew")]
        [HttpPut("my-jobs/{id}/renew")]
        public async Task<IActionResult> Renew(Guid id)
        {
            var recruiterId = GetCurrentRecruiterId();

            if (recruiterId == null)
                return Unauthorized(new { Success = false, Message = "Unauthorized: Invalid or missing recruiter token claims." });

            await _mediator.Send(
                new RenewJobCommand
                {
                    JobId = id,
                    RecruiterId = recruiterId.Value
                });

            return Ok(new
            {
                Success = true,
                Message = "Job renewed successfully.",
                JobId = id
            });
        }
    }
}
