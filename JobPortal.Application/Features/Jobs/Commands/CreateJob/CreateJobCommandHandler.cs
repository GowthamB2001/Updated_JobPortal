using JobPortal.Application.Contracts.Infrastructure;
using JobPortal.Application.Contracts.Persistence;
using JobPortal.Domain.Domain.Entities;
using JobPortal.Domain.Domain.Enums;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace JobPortal.Application.Features.Jobs.Commands.CreateJob
{
    public class CreateJobHandler
           : IRequestHandler<CreateJobCommand, Guid>
    {
        private readonly IJobRepository _jobRepository;
        private readonly IJobSkillRepository _jobSkillRepository;
        private readonly IRecruiterRepository _recruiterRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPushNotificationService _pushNotificationService;

        public CreateJobHandler(
            IJobRepository jobRepository,
            IJobSkillRepository jobSkillRepository,
            IRecruiterRepository recruiterRepository,
            IUnitOfWork unitOfWork,
            IPushNotificationService pushNotificationService)
        {
            _jobRepository = jobRepository;
            _jobSkillRepository = jobSkillRepository;
            _recruiterRepository = recruiterRepository;
            _unitOfWork = unitOfWork;
            _pushNotificationService = pushNotificationService;
        }

        public async Task<Guid> Handle(
            CreateJobCommand request,
            CancellationToken cancellationToken)
        {
            var recruiter =
                await _recruiterRepository.GetByIdAsync(request.RecruiterId);

            if (recruiter == null)
                throw new Exception("Recruiter not found.");

            // If Company or CompanyOverview is empty, fallback to Recruiter's organization
            var company = string.IsNullOrWhiteSpace(request.Company)
                ? recruiter.OrganizationName
                : request.Company;

            var companyOverview = string.IsNullOrWhiteSpace(request.CompanyOverview)
                ? $"Leading organization in {recruiter.OrganizationType}"
                : request.CompanyOverview;

            // Formulate salary range string if not given
            var salaryRange = request.SalaryRange;
            if (string.IsNullOrWhiteSpace(salaryRange))
            {
                if (request.MinSalary.HasValue && request.MaxSalary.HasValue)
                {
                    salaryRange = $"₹{request.MinSalary:N0} - ₹{request.MaxSalary:N0}";
                }
                else if (request.MinSalary.HasValue)
                {
                    salaryRange = $"₹{request.MinSalary:N0}+";
                }
                else
                {
                    salaryRange = "Not Disclosed";
                }
            }

            var repostDays = request.AutoRepostDays > 0 ? request.AutoRepostDays : 1;
            var effectiveSkills = (request.Skills != null && request.Skills.Count > 0)
                ? request.Skills
                : request.KeySkills;

            var title = !string.IsNullOrWhiteSpace(request.Title)
                ? request.Title
                : (request.IsDraft ? "Untitled Draft" : string.Empty);

            // Check if this is an update to an existing draft / job
            var targetJobId = request.JobId ?? request.Id;
            Job? existingJob = null;
            if (targetJobId.HasValue && targetJobId.Value != Guid.Empty)
            {
                existingJob = await _jobRepository.GetJobByIdAndRecruiterAsync(targetJobId.Value, request.RecruiterId);
            }

            if (existingJob != null)
            {
                existingJob.Title = !string.IsNullOrWhiteSpace(title) ? title : existingJob.Title;
                existingJob.Company = !string.IsNullOrWhiteSpace(company) ? company : existingJob.Company;
                existingJob.Location = !string.IsNullOrWhiteSpace(request.Location) ? request.Location : existingJob.Location;
                existingJob.SalaryRange = salaryRange ?? existingJob.SalaryRange;
                if (request.MinSalary.HasValue) existingJob.MinSalary = request.MinSalary;
                if (request.MaxSalary.HasValue) existingJob.MaxSalary = request.MaxSalary;
                if (!string.IsNullOrWhiteSpace(request.Currency)) existingJob.Currency = request.Currency;
                if (!string.IsNullOrWhiteSpace(request.Experience)) existingJob.Experience = request.Experience;
                existingJob.JobType = request.JobType;
                if (!string.IsNullOrWhiteSpace(request.WorkMode)) existingJob.WorkMode = request.WorkMode;
                if (!string.IsNullOrWhiteSpace(request.JobDescription)) existingJob.JobDescription = request.JobDescription;
                if (!string.IsNullOrWhiteSpace(request.Openings)) existingJob.Openings = request.Openings;
                if (!string.IsNullOrWhiteSpace(companyOverview)) existingJob.CompanyOverview = companyOverview;
                if (request.AutoRepostDays > 0) existingJob.AutoRepostDays = request.AutoRepostDays;
                existingJob.IsDraft = request.IsDraft;
                existingJob.IsActive = !request.IsDraft;
                existingJob.ModifiedOn = DateTime.UtcNow;

                await _jobRepository.UpdateAsync(existingJob);

                if (effectiveSkills != null)
                {
                    var currentSkills = existingJob.JobSkills?.ToList()
                        ?? (await _jobSkillRepository.GetAllAsync()).Where(s => s.JobId == existingJob.Id).ToList();

                    foreach (var s in currentSkills)
                    {
                        await _jobSkillRepository.DeleteAsync(s);
                    }

                    foreach (var skill in effectiveSkills)
                    {
                        if (!string.IsNullOrWhiteSpace(skill))
                        {
                            await _jobSkillRepository.AddAsync(new JobSkill
                            {
                                JobId = existingJob.Id,
                                SkillName = skill.Trim()
                            });
                        }
                    }
                }

                await _unitOfWork.SaveChangesAsync();
                return existingJob.Id;
            }

            // Create new Job
            var job = new Job
            {
                RecruiterId = request.RecruiterId,
                Title = title,
                Company = company,
                Location = request.Location ?? string.Empty,
                SalaryRange = salaryRange,
                MinSalary = request.MinSalary,
                MaxSalary = request.MaxSalary,
                Currency = string.IsNullOrWhiteSpace(request.Currency) ? "INR" : request.Currency,
                Experience = request.Experience ?? string.Empty,
                JobType = request.JobType,
                WorkMode = request.WorkMode ?? string.Empty,
                JobDescription = request.JobDescription ?? string.Empty,
                Openings = request.Openings ?? string.Empty,
                CompanyOverview = companyOverview,
                AutoRepostDays = repostDays,
                IsDraft = request.IsDraft,

                PostedOn = DateTime.UtcNow,

                ExpiryDate = (request.ExpiryDate.HasValue && request.ExpiryDate.Value != default)
                    ? request.ExpiryDate.Value
                    : (request.IsDraft
                        ? DateTime.UtcNow.AddYears(1)
                        : DateTime.UtcNow.AddDays(repostDays)),

                IsActive = !request.IsDraft,

                RepostCount = 0
            };

            await _jobRepository.AddAsync(job);
            await _unitOfWork.SaveChangesAsync();

            if (effectiveSkills != null && effectiveSkills.Count > 0)
            {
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

                await _unitOfWork.SaveChangesAsync();
            }

            // Send Push Notification to Job Seekers only when publishing (not draft)
            if (!job.IsDraft)
            {
                try
                {
                    var allProfiles = await _unitOfWork.JobSeekerProfile.GetAllAsync();
                    var jobSkills = effectiveSkills ?? new List<string>();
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

                        if (!isMatch && !string.IsNullOrWhiteSpace(profile.KeySkills) && jobSkills.Any())
                        {
                            var candidateSkills = profile.KeySkills
                                .Split(new[] { ',', ';', '|', '/' }, StringSplitOptions.RemoveEmptyEntries)
                                .Select(s => s.Trim().ToLowerInvariant())
                                .ToList();

                            if (jobSkills.Any(js => candidateSkills.Any(cs => cs.Contains(js.ToLowerInvariant()) || js.ToLowerInvariant().Contains(cs))))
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
            }

            return job.Id;
        }
    }
}
