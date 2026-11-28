using JobPortal.Application.Contracts.Infrastructure;
using JobPortal.Application.Contracts.Persistence;
using MediatR;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace JobPortal.Application.Features.JobApplications.Commands.UpdateApplicationStatus
{
    public class UpdateApplicationStatusCommandHandler
        : IRequestHandler<UpdateApplicationStatusCommand, bool>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPushNotificationService _pushNotificationService;

        public UpdateApplicationStatusCommandHandler(
            IUnitOfWork unitOfWork,
            IPushNotificationService pushNotificationService)
        {
            _unitOfWork = unitOfWork;
            _pushNotificationService = pushNotificationService;
        }

        public async Task<bool> Handle(
            UpdateApplicationStatusCommand request,
            CancellationToken cancellationToken)
        {
            var application = await _unitOfWork.JobApplications.GetByIdAsync(request.ApplicationId);

            if (application == null)
                return false;

            application.Status = request.Status;
            application.ModifiedOn = DateTime.UtcNow;

            await _unitOfWork.JobApplications.UpdateAsync(application);
            await _unitOfWork.SaveChangesAsync();

            // Send Push Notification to Job Seeker
            try
            {
                var job = await _unitOfWork.Jobs.GetByIdAsync(application.JobId);
                var jobTitle = job?.Title ?? "your application";
                var statusText = request.Status.ToString();

                await _pushNotificationService.SendNotificationToUserAsync(
                    application.JobSeekerId,
                    "Application Status Updated",
                    $"Your application for '{jobTitle}' is now {statusText}.",
                    type: "ApplicationStatus",
                    targetUrl: $"/applied-jobs",
                    data: new Dictionary<string, string>
                    {
                        { "applicationId", application.Id.ToString() },
                        { "status", statusText },
                        { "jobId", application.JobId.ToString() }
                    });
            }
            catch
            {
                // Non-blocking
            }

            return true;
        }
    }
}
