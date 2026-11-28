using System;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using JobPortal.Application.Features.Dashboard.Queries.GetDashboardStats;
using JobPortal.Application.Features.Dashboard.Queries.GetJobSeekerDashboard;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace JobPortal.WebApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DashboardController : ControllerBase
    {
        private readonly IMediator _mediator;

        public DashboardController(
            IMediator mediator)
        {
            _mediator = mediator;
        }

        private Guid? ExtractRecruiterIdFromToken()
        {
            // 1. Try from ClaimsPrincipal (NameIdentifier or sub)
            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;

            if (Guid.TryParse(claim, out var id))
                return id;

            // 2. Fallback: Parse Authorization Bearer header directly if claims not mapped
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

        [HttpGet("stats")]
        [HttpGet("stats/{recruiterId}")]
        public async Task<IActionResult> GetStats([FromRoute] Guid? recruiterId = null, [FromQuery] Guid? queryRecruiterId = null)
        {
            // Prefer route or query param, fallback to authenticated JWT token
            Guid? targetRecruiterId = recruiterId ?? queryRecruiterId;

            if (targetRecruiterId == null || targetRecruiterId == Guid.Empty)
            {
                targetRecruiterId = ExtractRecruiterIdFromToken();
            }

            var result = await _mediator.Send(
                new GetDashboardStatsQuery
                {
                    RecruiterId = targetRecruiterId
                });

            return Ok(result);
        }

        [HttpGet("jobseeker")]
        public async Task<IActionResult> GetJobSeekerDashboard([FromQuery] Guid? jobSeekerId = null)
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
    }
}
