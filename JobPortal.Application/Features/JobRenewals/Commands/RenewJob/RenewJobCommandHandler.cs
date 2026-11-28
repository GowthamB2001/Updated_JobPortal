using JobPortal.Application.Contracts.Infrastructure;
using JobPortal.Application.Contracts.Persistence;
using JobPortal.Domain.Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JobPortal.Application.Features.JobRenewals.Commands.RenewJob
{
    public class RenewJobCommandHandler
         : IRequestHandler<RenewJobCommand, Guid>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPushNotificationService _pushNotificationService;

        public RenewJobCommandHandler(
            IUnitOfWork unitOfWork,
            IPushNotificationService pushNotificationService)
        {
            _unitOfWork = unitOfWork;
            _pushNotificationService = pushNotificationService;
        }

        public async Task<Guid> Handle(
            RenewJobCommand request,
            CancellationToken cancellationToken)
        {
            // 1. Update the actual Job's expiry date and reactivate it
            var job = await _unitOfWork.Jobs.GetByIdAsync(request.JobId);
            if (job == null)
                throw new Exception("Job not found.");

            job.PostedOn = DateTime.UtcNow;
            job.ExpiryDate = DateTime.UtcNow.AddDays(request.RenewalDays);
            job.RepostCount++;
            job.IsActive = true;
            job.ModifiedOn = DateTime.UtcNow;

            await _unitOfWork.Jobs.UpdateAsync(job);

            // 2. Track the renewal record
            var existingRenewal =
                await _unitOfWork.JobRenewals
                    .GetByJobIdAsync(request.JobId);

            Guid resultId;
            if (existingRenewal == null)
            {
                var renewal = new JobRenewal
                {
                    JobId = request.JobId,
                    IsAutoRenewEnabled = true,
                    RenewalDays = request.RenewalDays,
                    RenewalEndDate = DateTime.UtcNow.AddDays(request.RenewalDays),
                    RenewedCount = 1
                };

                await _unitOfWork.JobRenewals
                    .AddAsync(renewal);

                await _unitOfWork.SaveChangesAsync();
                resultId = renewal.Id;
            }
            else
            {
                existingRenewal.RenewalDays = request.RenewalDays;
                existingRenewal.RenewalEndDate =
                    DateTime.UtcNow.AddDays(request.RenewalDays);
                existingRenewal.RenewedCount++;

                await _unitOfWork.JobRenewals
                    .UpdateAsync(existingRenewal);

                await _unitOfWork.SaveChangesAsync();
                resultId = existingRenewal.Id;
            }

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

            return resultId;
        }
    }
}
