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
                var companyName = !string.IsNullOrWhiteSpace(job?.Company) ? $" at {job.Company}" : "";
                var statusText = request.Status.ToString();

                string title;
                string message;

                switch (request.Status)
                {
                    case Domain.Domain.Enums.ApplicationStatus.Hired:
                        title = "🎉 Congratulations! You are HIRED!";
                        message = $"Congratulations! You have been selected and HIRED for '{jobTitle}'{companyName}! 🎊";
                        break;
                    case Domain.Domain.Enums.ApplicationStatus.Shortlisted:
                        title = "🌟 Application Shortlisted!";
                        message = $"Great news! Your application for '{jobTitle}'{companyName} has been shortlisted by the recruiter.";
                        break;
                    case Domain.Domain.Enums.ApplicationStatus.Rejected:
                        title = "Application Status Update";
                        message = $"Thank you for your application for '{jobTitle}'{companyName}. The recruiter has closed this application.";
                        break;
                    case Domain.Domain.Enums.ApplicationStatus.Viewed:
                        title = "👀 Application Viewed";
                        message = $"The recruiter{companyName} just viewed your application for '{jobTitle}'.";
                        break;
                    default:
                        title = "Application Status Updated";
                        message = $"Your application status for '{jobTitle}'{companyName} is now '{statusText}'.";
                        break;
                }

                await _pushNotificationService.SendNotificationToUserAsync(
                    application.JobSeekerId,
                    title,
                    message,
                    type: "ApplicationStatus",
                    targetUrl: $"/applied-jobs",
                    data: new Dictionary<string, string>
                    {
                        { "applicationId", application.Id.ToString() },
                        { "status", statusText },
                        { "jobId", application.JobId.ToString() },
                        { "type", "ApplicationStatus" }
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
