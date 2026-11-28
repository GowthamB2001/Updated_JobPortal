using JobPortal.Application.Contracts.Persistence;
using JobPortal.Application.DTOs.Dashboard;
using JobPortal.Domain.Domain.Enums;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace JobPortal.Application.Features.Dashboard.Queries.GetDashboardStats
{
    public class GetDashboardStatsQueryHandler
       : IRequestHandler<
           GetDashboardStatsQuery,
           DashboardStatsDto>
    {
        private readonly IUnitOfWork _unitOfWork;

        public GetDashboardStatsQueryHandler(
            IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<DashboardStatsDto> Handle(
            GetDashboardStatsQuery request,
            CancellationToken cancellationToken)
        {
            // =========================================================
            // 1. PARTICULAR RECRUITER STATS (WHEN RECRUITER ID PRESENT)
            // =========================================================
            if (request.RecruiterId.HasValue && request.RecruiterId.Value != Guid.Empty)
            {
                var recruiterId = request.RecruiterId.Value;

                // Jobs posted by this recruiter
                var allJobs = await _unitOfWork.Jobs.GetAllAsync();
                var recruiterJobs = allJobs
                    .Where(j => j.RecruiterId == recruiterId && !j.IsDeleted)
                    .ToList();

                var recruiterJobIds = recruiterJobs.Select(j => j.Id).ToHashSet();

                // Active Job Postings: active, not draft, and not expired
                var activeJobsCount = recruiterJobs.Count(j => j.IsActive && !j.IsDraft && j.ExpiryDate > DateTime.UtcNow);

                // Applications for this recruiter's jobs
                var allApplications = await _unitOfWork.JobApplications.GetAllAsync();
                var recruiterApplications = allApplications
                    .Where(a => recruiterJobIds.Contains(a.JobId) && !a.IsDeleted)
                    .ToList();

                var recruiterApplicationIds = recruiterApplications.Select(a => a.Id).ToHashSet();

                // Renewals for this recruiter's jobs
                var allRenewals = await _unitOfWork.JobRenewals.GetAllAsync();
                var recruiterRenewals = allRenewals
                    .Where(r => recruiterJobIds.Contains(r.JobId) && !r.IsDeleted)
                    .ToList();

                var renewalJobsCount = Math.Max(recruiterRenewals.Count, recruiterJobs.Count(j => j.RepostCount > 0));

                // Interviews for this recruiter's job applications
                var allInterviews = await _unitOfWork.Interviews.GetAllAsync();
                var recruiterInterviews = allInterviews
                    .Where(i => recruiterApplicationIds.Contains(i.JobApplicationId) && !i.IsDeleted)
                    .ToList();

                var scheduledInterviews = recruiterInterviews.Count(x => x.Status == InterviewStatus.Scheduled);
                var acceptedInterviews = recruiterInterviews.Count(x => x.Status == InterviewStatus.Accepted);
                var rejectedInterviews = recruiterInterviews.Count(x => x.Status == InterviewStatus.Rejected);
                var completedInterviews = recruiterInterviews.Count(x => x.Status == InterviewStatus.Completed);
                var cancelledInterviews = recruiterInterviews.Count(x => x.Status == InterviewStatus.Cancelled);

                var pendingApps = recruiterApplications.Count(a => a.Status == ApplicationStatus.Pending);
                var shortlistedApps = recruiterApplications.Count(a => a.Status == ApplicationStatus.Shortlisted);
                var hiredApps = recruiterApplications.Count(a => a.Status == ApplicationStatus.Hired);
                var rejectedApps = recruiterApplications.Count(a => a.Status == ApplicationStatus.Rejected);

                // In Process: interviews scheduled/accepted, or applications actively under review
                var inProcessCount = (scheduledInterviews + acceptedInterviews > 0)
                    ? (scheduledInterviews + acceptedInterviews)
                    : (pendingApps + shortlistedApps);

                return new DashboardStatsDto
                {
                    TotalUsers = 1,
                    TotalRecruiters = 1,
                    TotalJobSeekers = recruiterApplications.Select(a => a.JobSeekerId).Distinct().Count(),

                    TotalJobs = activeJobsCount,
                    ActiveJobs = activeJobsCount,
                    ActiveJobPostings = activeJobsCount,

                    TotalApplications = recruiterApplications.Count,
                    TotalApplicants = recruiterApplications.Count,

                    TotalSkills = 0,
                    TotalResumes = recruiterApplications.Count(a => !string.IsNullOrWhiteSpace(a.ResumeUrl)),

                    TotalJobRenewals = renewalJobsCount,
                    RenewalJobs = renewalJobsCount,

                    TotalInterviews = recruiterInterviews.Count,
                    ScheduledInterviews = scheduledInterviews,
                    AcceptedInterviews = acceptedInterviews,
                    RejectedInterviews = rejectedInterviews,
                    CompletedInterviews = completedInterviews,
                    CancelledInterviews = cancelledInterviews,

                    InProcess = inProcessCount,
                    PendingApplications = pendingApps,
                    ShortlistedApplications = shortlistedApps,
                    HiredApplications = hiredApps,
                    RejectedApplications = rejectedApps
                };
            }

            // =========================================================
            // 2. GLOBAL PLATFORM STATS (FALLBACK / ADMIN)
            // =========================================================
            var users = await _unitOfWork.Users.GetAllAsync();
            var recruiters = await _unitOfWork.Recruiters.GetAllAsync();
            var jobSeekers = await _unitOfWork.JobSeekers.GetAllAsync();
            var jobs = await _unitOfWork.Jobs.GetAllAsync();
            var applications = await _unitOfWork.JobApplications.GetAllAsync();
            var skills = await _unitOfWork.Skills.GetAllAsync();
            var resumes = await _unitOfWork.Resumes.GetAllAsync();
            var renewals = await _unitOfWork.JobRenewals.GetAllAsync();
            var interviews = await _unitOfWork.Interviews.GetAllAsync();

            var globalActiveJobs = jobs.Count(j => j.IsActive && !j.IsDraft && j.ExpiryDate > DateTime.UtcNow);
            var globalScheduledInterviews = interviews.Count(x => x.Status == InterviewStatus.Scheduled);
            var globalInProcess = globalScheduledInterviews + interviews.Count(x => x.Status == InterviewStatus.Accepted);

            return new DashboardStatsDto
            {
                TotalUsers = users.Count(),
                TotalRecruiters = recruiters.Count(),
                TotalJobSeekers = jobSeekers.Count(),

                TotalJobs = globalActiveJobs,
                ActiveJobs = globalActiveJobs,
                ActiveJobPostings = globalActiveJobs,

                TotalApplications = applications.Count(),
                TotalApplicants = applications.Count(),

                TotalSkills = skills.Count(),
                TotalResumes = resumes.Count(),

                TotalJobRenewals = renewals.Count(),
                RenewalJobs = renewals.Count(),

                TotalInterviews = interviews.Count(),
                ScheduledInterviews = globalScheduledInterviews,
                AcceptedInterviews = interviews.Count(x => x.Status == InterviewStatus.Accepted),
                RejectedInterviews = interviews.Count(x => x.Status == InterviewStatus.Rejected),
                CompletedInterviews = interviews.Count(x => x.Status == InterviewStatus.Completed),
                CancelledInterviews = interviews.Count(x => x.Status == InterviewStatus.Cancelled),

                InProcess = globalInProcess,
                PendingApplications = applications.Count(a => a.Status == ApplicationStatus.Pending),
                ShortlistedApplications = applications.Count(a => a.Status == ApplicationStatus.Shortlisted),
                HiredApplications = applications.Count(a => a.Status == ApplicationStatus.Hired),
                RejectedApplications = applications.Count(a => a.Status == ApplicationStatus.Rejected)
            };
        }
    }
}
