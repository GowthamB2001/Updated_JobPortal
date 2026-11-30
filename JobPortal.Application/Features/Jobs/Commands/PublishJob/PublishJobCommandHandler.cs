using JobPortal.Application.Contracts.Infrastructure;
using JobPortal.Application.Contracts.Persistence;
using JobPortal.Domain.Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace JobPortal.Application.Features.Jobs.Commands.PublishJob
{
    public class PublishJobCommandHandler
        : IRequestHandler<PublishJobCommand, PublishJobResponse>
    {
        private readonly IJobRepository _jobRepository;
        private readonly IJobSkillRepository _jobSkillRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPushNotificationService _pushNotificationService;

        public PublishJobCommandHandler(
            IJobRepository jobRepository,
            IJobSkillRepository jobSkillRepository,
            IUnitOfWork unitOfWork,
            IPushNotificationService pushNotificationService)
        {
            _jobRepository = jobRepository;
            _jobSkillRepository = jobSkillRepository;
            _unitOfWork = unitOfWork;
            _pushNotificationService = pushNotificationService;
        }

        public async Task<PublishJobResponse> Handle(
            PublishJobCommand request,
            CancellationToken cancellationToken)
        {
            var job = await _jobRepository.GetJobByIdAndRecruiterAsync(
                request.JobId,
                request.RecruiterId);

            if (job == null)
            {
                var existingJob = await _jobRepository.GetJobByIdWithDetailsAsync(request.JobId);
                if (existingJob == null)
                    throw new Exception("Job draft not found.");

                if (request.RecruiterId != Guid.Empty && existingJob.RecruiterId != request.RecruiterId)
                    throw new Exception("You are not authorized to publish this job.");

                job = existingJob;
            }

            // Apply any fields updated during the final publish click
            if (!string.IsNullOrWhiteSpace(request.Title))
                job.Title = request.Title;

            if (!string.IsNullOrWhiteSpace(request.Company))
                job.Company = request.Company;

            if (!string.IsNullOrWhiteSpace(request.Location))
                job.Location = request.Location;

            if (!string.IsNullOrWhiteSpace(request.SalaryRange))
                job.SalaryRange = request.SalaryRange;

            if (request.MinSalary.HasValue)
                job.MinSalary = request.MinSalary.Value;

            if (request.MaxSalary.HasValue)
                job.MaxSalary = request.MaxSalary.Value;

            if (!string.IsNullOrWhiteSpace(request.Currency))
                job.Currency = request.Currency;

            if (!string.IsNullOrWhiteSpace(request.Experience))
                job.Experience = request.Experience;

            if (request.JobType.HasValue)
                job.JobType = request.JobType.Value;

            if (!string.IsNullOrWhiteSpace(request.WorkMode))
                job.WorkMode = request.WorkMode;

            if (!string.IsNullOrWhiteSpace(request.JobDescription))
                job.JobDescription = request.JobDescription;

            if (!string.IsNullOrWhiteSpace(request.Openings))
                job.Openings = request.Openings;

            if (!string.IsNullOrWhiteSpace(request.CompanyOverview))
                job.CompanyOverview = request.CompanyOverview;

            if (request.AutoRepostDays.HasValue && request.AutoRepostDays.Value > 0)
                job.AutoRepostDays = request.AutoRepostDays.Value;

            // Update skills if provided
            var effectiveSkills = (request.Skills != null && request.Skills.Count > 0)
                ? request.Skills
                : request.KeySkills;

            if (effectiveSkills != null && effectiveSkills.Count > 0)
            {
                var currentSkills = job.JobSkills?.ToList()
                    ?? (await _jobSkillRepository.GetAllAsync()).Where(s => s.JobId == job.Id).ToList();

                foreach (var skill in currentSkills)
                {
                    await _jobSkillRepository.DeleteAsync(skill);
                }

                foreach (var skill in effectiveSkills)
                {
                    if (!string.IsNullOrWhiteSpace(skill))
                    {
                        await _jobSkillRepository.AddAsync(
                            new JobSkill
                            {
                                JobId = job.Id,
                                SkillName = skill.Trim()
                            });
                    }
                }
            }

            // Formulate salary range string if still missing
            if (string.IsNullOrWhiteSpace(job.SalaryRange))
            {
                if (job.MinSalary.HasValue && job.MaxSalary.HasValue)
                    job.SalaryRange = $"₹{job.MinSalary:N0} - ₹{job.MaxSalary:N0}";
                else if (job.MinSalary.HasValue)
                    job.SalaryRange = $"₹{job.MinSalary:N0}+";
            }

            // Validation before going live to job seekers
            if (string.IsNullOrWhiteSpace(job.Title) || job.Title.Equals("Untitled Draft", StringComparison.OrdinalIgnoreCase))
                throw new Exception("Cannot publish: Job Title is required.");

            if (string.IsNullOrWhiteSpace(job.Location))
                throw new Exception("Cannot publish: Job Location is required.");

            if (string.IsNullOrWhiteSpace(job.JobDescription))
                throw new Exception("Cannot publish: Job Description is required.");

            if (string.IsNullOrWhiteSpace(job.Openings))
                throw new Exception("Cannot publish: Openings count is required.");

            // Activate and publish
            var repostDays = job.AutoRepostDays > 0 ? job.AutoRepostDays : 1;
            job.IsDraft = false;
            job.IsActive = true;
            job.PostedOn = DateTime.UtcNow;
            job.ExpiryDate = DateTime.UtcNow.AddDays(repostDays);
            job.ModifiedOn = DateTime.UtcNow;

            await _jobRepository.UpdateAsync(job);
            await _unitOfWork.SaveChangesAsync();

            // Broadcast push notifications to matching job seekers
            try
            {
                var allProfiles = await _unitOfWork.JobSeekerProfile.GetAllAsync();
                var allJobSkills = job.JobSkills?.Select(x => x.SkillName).ToList()
                    ?? effectiveSkills
                    ?? new List<string>();

                var matchingUserIds = new HashSet<Guid>();

                foreach (var profile in allProfiles)
                {
                    bool isMatch = false;

                    if (!string.IsNullOrWhiteSpace(profile.JobRole) &&
                        (job.Title.Contains(profile.JobRole, StringComparison.OrdinalIgnoreCase) ||
                         profile.JobRole.Contains(job.Title, StringComparison.OrdinalIgnoreCase)))
                    {
                        isMatch = true;
                    }

                    if (!isMatch && !string.IsNullOrWhiteSpace(profile.KeySkills) && allJobSkills.Any())
                    {
                        var candidateSkills = profile.KeySkills
                            .Split(new[] { ',', ';', '|', '/' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => s.Trim().ToLowerInvariant())
                            .ToList();

                        if (allJobSkills.Any(js => candidateSkills.Any(cs => cs.Contains(js.ToLowerInvariant()) || js.ToLowerInvariant().Contains(cs))))
                        {
                            isMatch = true;
                        }
                    }

                    if (isMatch)
                    {
                        matchingUserIds.Add(profile.Id);
                    }
                }

                if (matchingUserIds.Any())
                {
                    await _pushNotificationService.BroadcastToJobSeekersAsync(
                        title: $"🎯 New Job Match: {job.Title}",
                        message: $"{job.Company} in {job.Location} is hiring! This matches your profile.",
                        type: "NewJob",
                        targetUrl: $"/jobs/{job.Id}",
                        data: new Dictionary<string, string>
                        {
                            { "jobId", job.Id.ToString() },
                            { "type", "NewJob" }
                        },
                        targetUserIds: matchingUserIds);
                }
                else
                {
                    await _pushNotificationService.BroadcastToJobSeekersAsync(
                        title: $"💼 New Job Opening: {job.Title}",
                        message: $"{job.Company} is hiring for {job.Title} in {job.Location}. Tap to view and apply!",
                        type: "NewJob",
                        targetUrl: $"/jobs/{job.Id}",
                        data: new Dictionary<string, string>
                        {
                            { "jobId", job.Id.ToString() },
                            { "type", "NewJob" }
                        });
                }
            }
            catch
            {
                // Non-blocking
            }

            return new PublishJobResponse
            {
                Success = true,
                Message = "Job published successfully. Job seekers can now view and apply.",
                JobId = job.Id,
                IsDraft = false,
                IsActive = true,
                PostedOn = job.PostedOn,
                ExpiryDate = job.ExpiryDate
            };
        }
    }
}
