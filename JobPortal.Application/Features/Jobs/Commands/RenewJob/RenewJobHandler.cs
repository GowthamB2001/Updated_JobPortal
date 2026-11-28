using JobPortal.Application.Contracts.Infrastructure;
using JobPortal.Application.Contracts.Persistence;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JobPortal.Application.Features.Jobs.Commands.RenewJob
{
    public class RenewJobHandler
       : IRequestHandler<RenewJobCommand, Unit>
    {
        private readonly IJobRepository _jobRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPushNotificationService _pushNotificationService;

        public RenewJobHandler(
            IJobRepository jobRepository,
            IUnitOfWork unitOfWork,
            IPushNotificationService pushNotificationService)
        {
            _jobRepository = jobRepository;
            _unitOfWork = unitOfWork;
            _pushNotificationService = pushNotificationService;
        }

        public async Task<Unit> Handle(
            RenewJobCommand request,
            CancellationToken cancellationToken)
        {
            var job = await _jobRepository
                .GetJobByIdAndRecruiterAsync(
                    request.JobId,
                    request.RecruiterId);

            if (job == null)
                throw new Exception("Job not found.");
            if (job.ExpiryDate > DateTime.UtcNow)
            {
                throw new Exception("Only expired jobs can be renewed.");
            }

            job.PostedOn = DateTime.UtcNow;

            job.ExpiryDate = DateTime.UtcNow.AddHours(24);

            job.RepostCount++;

            job.IsActive = true;

            await _jobRepository.UpdateAsync(job);

            await _unitOfWork.SaveChangesAsync();

            // Send Push Notification to Job Seekers about renewed job
            try
            {
                var savedJobUserIds = (await _unitOfWork.SavedJobs.GetAllAsync())
                    .Where(s => s.JobId == job.Id)
                    .Select(s => s.JobSeekerProfileId)
                    .Distinct()
                    .ToList();

                if (savedJobUserIds.Any())
                {
                    await _pushNotificationService.SendNotificationToUsersAsync(
                        savedJobUserIds,
                        $"🔄 Job Reopened: {job.Title}",
                        $"{job.Company} has renewed openings for '{job.Title}'. Apply now before it closes!",
                        type: "JobRenewed",
                        targetUrl: $"/jobs/{job.Id}",
                        data: new Dictionary<string, string>
                        {
                            { "jobId", job.Id.ToString() },
                            { "type", "JobRenewed" }
                        });
                }
                else
                {
                    await _pushNotificationService.BroadcastToJobSeekersAsync(
                        $"🔄 Openings Renewed: {job.Title}",
                        $"{job.Company} in {job.Location} has renewed openings for '{job.Title}'. Immediate hiring!",
                        type: "JobRenewed",
                        targetUrl: $"/jobs/{job.Id}",
                        data: new Dictionary<string, string>
                        {
                            { "jobId", job.Id.ToString() },
                            { "type", "JobRenewed" }
                        });
                }
            }
            catch
            {
                // Non-blocking
            }

            return Unit.Value;
        }
    }
}
