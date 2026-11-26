using JobPortal.Application.Contracts.Persistence;
using JobPortal.Application.DTOs.Dashboard;
using JobPortal.Application.DTOs.Jobs;
using JobPortal.Application.Features.Jobs.Common;
using JobPortal.Domain.Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace JobPortal.Application.Features.Dashboard.Queries.GetJobSeekerDashboard
{
    public class GetJobSeekerDashboardQueryHandler
        : IRequestHandler<GetJobSeekerDashboardQuery, JobSeekerDashboardDto>
    {
        private readonly IUnitOfWork _unitOfWork;

        public GetJobSeekerDashboardQueryHandler(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<JobSeekerDashboardDto> Handle(
            GetJobSeekerDashboardQuery request,
            CancellationToken cancellationToken)
        {
            JobSeekerProfile? profile = null;
            if (request.JobSeekerId.HasValue && request.JobSeekerId.Value != Guid.Empty)
            {
                profile = await _unitOfWork.JobSeekerProfile.GetByIdAsync(request.JobSeekerId.Value);
            }

            var seekerName = !string.IsNullOrWhiteSpace(profile?.Name) ? profile.Name : "Job Seeker";

            // 1. Dynamic Greeting based on current time (IST UTC+5:30)
            var nowUtc = DateTime.UtcNow;
            var currentHour = nowUtc.AddHours(5.5).Hour;
            var greetingText = currentHour < 12
                ? "Good morning"
                : (currentHour < 17 ? "Good afternoon" : "Good evening");

            // 2. Fetch Jobs and Applications
            var allJobs = await _unitOfWork.Jobs.GetAllJobsAsync();
            var allApplications = (await _unitOfWork.JobApplications.GetAllAsync()).ToList();

            // 3. User Applications & Real Stats
            var userApps = profile != null
                ? allApplications.Where(a => a.JobSeekerId == profile.Id).ToList()
                : new List<JobApplication>();

            var appliedJobIds = new HashSet<Guid>(userApps.Select(a => a.JobId));

            // Real count: total jobs the seeker has applied to
            int jobsAppliedCount = userApps.Count;

            // Real count: active jobs posted today (UTC or IST)
            var todayUtc = nowUtc.Date;
            var todayIst = nowUtc.AddHours(5.5).Date;
            int postedTodayCount = allJobs.Count(j => j.IsActive && !j.IsDeleted && (j.PostedOn.Date == todayUtc || j.PostedOn.Date == todayIst));

            // Real count: expired or inactive jobs that the seeker did not apply to
            int jobsMissedCount = allJobs.Count(j => (!j.IsActive || j.ExpiryDate <= nowUtc) && !appliedJobIds.Contains(j.Id));

            // Real count: user's applications that have been opened/reviewed by recruiters
            int jobsViewedCount = userApps.Count(a => a.Status >= Domain.Domain.Enums.ApplicationStatus.Viewed);

            // 4. Banner Details: "Jobs Expiring Soon / Live Now" (within next 24 hours)
            var expiringJobs = allJobs
                .Where(j => j.IsActive && !j.IsDeleted && j.ExpiryDate > nowUtc && j.ExpiryDate <= nowUtc.AddHours(24))
                .OrderBy(j => j.ExpiryDate)
                .ToList();

            int closingJobsCount = expiringJobs.Count;
            TimeSpan shortestExpiry = closingJobsCount > 0
                ? expiringJobs.First().ExpiryDate - nowUtc
                : TimeSpan.Zero;

            if (shortestExpiry < TimeSpan.Zero)
            {
                shortestExpiry = TimeSpan.Zero;
            }

            string remainingTimeStr = $"{(int)shortestExpiry.Hours:D2}:{(int)shortestExpiry.Minutes:D2}:{(int)shortestExpiry.Seconds:D2}";
            string subTag = closingJobsCount == 1 ? "🔥 1 Job Closing Soon" : $"🔥 {closingJobsCount} Jobs Closing Soon";

            IReadOnlyCollection<Guid>? savedJobIds = null;
            if (profile != null)
            {
                savedJobIds = await _unitOfWork.SavedJobs.GetSavedJobIdsAsync(profile.Id);
            }

            // 5. Similar Jobs & Dynamic Matching
            var activeJobs = allJobs
                .Where(j => j.IsActive && !j.IsDeleted && j.ExpiryDate > nowUtc)
                .ToList();

            List<JobListDto> similarJobs;
            if (profile != null)
            {
                // Map all active jobs with real-time match scoring
                similarJobs = activeJobs
                    .Select(j => JobMappingHelper.MapToJobListDto(j, profile, allApplications, savedJobIds))
                    .OrderByDescending(j => j.MatchPercentage)
                    .ThenByDescending(j => j.PostedOn)
                    .ToList();
            }
            else
            {
                similarJobs = activeJobs
                    .Select(j => JobMappingHelper.MapToJobListDto(j, null, allApplications, savedJobIds))
                    .OrderByDescending(j => j.PostedOn)
                    .ToList();
            }

            // 6. Matches Today Summary (Dynamic real count)
            // Count active jobs that genuinely align with seeker skills & role (MatchPercentage >= 40)
            int matchingCount = profile != null
                ? similarJobs.Count(j => j.MatchPercentage >= 40)
                : 0;

            string matchesSummary;
            if (profile != null)
            {
                if (matchingCount > 0)
                {
                    matchesSummary = matchingCount == 1
                        ? "1 job matches you today"
                        : $"{matchingCount} jobs match you today";
                }
                else if (postedTodayCount > 0)
                {
                    matchesSummary = postedTodayCount == 1
                        ? "1 new job posted today"
                        : $"{postedTodayCount} new jobs posted today";
                }
                else
                {
                    matchesSummary = activeJobs.Count > 0
                        ? $"{activeJobs.Count} active {(activeJobs.Count == 1 ? "job" : "jobs")} available today"
                        : "0 jobs match you today";
                }
            }
            else
            {
                matchesSummary = activeJobs.Count > 0
                    ? $"{activeJobs.Count} active {(activeJobs.Count == 1 ? "job" : "jobs")} available today"
                    : "0 jobs available today";
            }

            // 7. Unread Notifications Count
            int unreadNotifications = 0;
            if (profile != null)
            {
                var userNotifications = await _unitOfWork.Notifications.GetByUserIdAsync(profile.Id);
                unreadNotifications = userNotifications.Count(n => !n.IsRead);
            }

            return new JobSeekerDashboardDto
            {
                Greeting = greetingText,
                JobSeekerName = seekerName,
                MatchesTodaySummary = matchesSummary,
                UnreadNotificationCount = unreadNotifications,

                Stats = new JobSeekerDashboardStatsDto
                {
                    JobsApplied = jobsAppliedCount,
                    PostedToday = postedTodayCount,
                    JobsMissed = jobsMissedCount,
                    JobsViewed = jobsViewedCount
                },

                Banner = new JobSeekerDashboardBannerDto
                {
                    Title = "Jobs Expiring Soon",
                    Tag = "LIVE NOW",
                    SubTag = subTag,
                    ClosingJobsCount = closingJobsCount,
                    RemainingTime = remainingTimeStr,
                    RemainingSeconds = shortestExpiry.TotalSeconds,
                    Description = closingJobsCount > 0
                        ? "Apply before these jobs expire. Don't miss opportunities closing soon."
                        : "No jobs closing within 24 hours. Explore all active opportunities.",
                    ActionText = "Explore Jobs",
                    ActionUrl = "/jobs/expiring"
                },

                SimilarJobs = similarJobs
            };
        }
    }
}
