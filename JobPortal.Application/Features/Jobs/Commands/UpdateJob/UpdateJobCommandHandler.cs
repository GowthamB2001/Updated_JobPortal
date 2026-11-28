using JobPortal.Application.Contracts.Persistence;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace JobPortal.Application.Features.Jobs.Commands.UpdateJob
{
    public class UpdateJobHandler
            : IRequestHandler<UpdateJobCommand, Unit>
    {
        private readonly IJobRepository _jobRepository;
        private readonly IJobSkillRepository _jobSkillRepository;
        private readonly IUnitOfWork _unitOfWork;

        public UpdateJobHandler(
            IJobRepository jobRepository,
            IJobSkillRepository jobSkillRepository,
            IUnitOfWork unitOfWork)
        {
            _jobRepository = jobRepository;
            _jobSkillRepository = jobSkillRepository;
            _unitOfWork = unitOfWork;
        }

        public async Task<Unit> Handle(
            UpdateJobCommand request,
            CancellationToken cancellationToken)
        {
            var job = await _jobRepository
                .GetJobByIdAndRecruiterAsync(
                    request.JobId,
                    request.RecruiterId);

            if (job == null)
            {
                var existingJob = await _jobRepository.GetJobByIdWithDetailsAsync(request.JobId);
                if (existingJob == null)
                    throw new Exception("Job not found.");

                if (request.RecruiterId != Guid.Empty && existingJob.RecruiterId != request.RecruiterId)
                    throw new Exception("You are not authorized to update this job.");

                job = existingJob;
            }

            // Formulate salary range if needed
            var salaryRange = request.SalaryRange;
            if (string.IsNullOrWhiteSpace(salaryRange))
            {
                if (request.MinSalary.HasValue && request.MaxSalary.HasValue)
                    salaryRange = $"₹{request.MinSalary:N0} - ₹{request.MaxSalary:N0}";
                else if (request.MinSalary.HasValue)
                    salaryRange = $"₹{request.MinSalary:N0}+";
            }

            if (!string.IsNullOrWhiteSpace(request.Title))
                job.Title = request.Title;

            if (!string.IsNullOrWhiteSpace(request.Company))
                job.Company = request.Company;

            if (!string.IsNullOrWhiteSpace(request.Location))
                job.Location = request.Location;

            if (!string.IsNullOrWhiteSpace(salaryRange))
                job.SalaryRange = salaryRange;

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

            if (request.IsDraft.HasValue)
                job.IsDraft = request.IsDraft.Value;

            if (request.IsActive.HasValue)
            {
                job.IsActive = request.IsActive.Value;
            }
            else if (request.IsDraft.HasValue)
            {
                job.IsActive = !request.IsDraft.Value;
            }

            if (request.ExpiryDate.HasValue && request.ExpiryDate.Value != default)
            {
                job.ExpiryDate = request.ExpiryDate.Value;
            }

            if (request.PostedOn.HasValue && request.PostedOn.Value != default)
            {
                job.PostedOn = request.PostedOn.Value;
            }

            job.ModifiedOn = DateTime.UtcNow;

            await _jobRepository.UpdateAsync(job);

            // Determine incoming skills list (accepts "skills" or "keySkills")
            var incomingSkills = (request.Skills != null && request.Skills.Count > 0)
                ? request.Skills
                : request.KeySkills;

            if (incomingSkills != null)
            {
                // Remove old skills
                var currentSkills = job.JobSkills?.ToList()
                    ?? (await _jobSkillRepository.GetAllAsync()).Where(s => s.JobId == job.Id).ToList();

                foreach (var skill in currentSkills)
                {
                    await _jobSkillRepository.DeleteAsync(skill);
                }

                // Add new skills
                foreach (var skill in incomingSkills)
                {
                    if (!string.IsNullOrWhiteSpace(skill))
                    {
                        await _jobSkillRepository.AddAsync(
                            new JobPortal.Domain.Domain.Entities.JobSkill
                            {
                                JobId = job.Id,
                                SkillName = skill.Trim()
                            });
                    }
                }
            }

            await _unitOfWork.SaveChangesAsync();

            return Unit.Value;
        }
    }
}
