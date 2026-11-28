using JobPortal.Application.Contracts.Infrastructure;
using JobPortal.Application.Contracts.Persistence;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JobPortal.Application.Features.Interviews.Commands.UpdateInterviewStatus
{
    public class UpdateInterviewStatusCommandHandler
         : IRequestHandler<
             UpdateInterviewStatusCommand,
             bool>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPushNotificationService _pushNotificationService;

        public UpdateInterviewStatusCommandHandler(
            IUnitOfWork unitOfWork,
            IPushNotificationService pushNotificationService)
        {
            _unitOfWork = unitOfWork;
            _pushNotificationService = pushNotificationService;
        }

        public async Task<bool> Handle(
            UpdateInterviewStatusCommand request,
            CancellationToken cancellationToken)
        {
            var interview =
                await _unitOfWork.Interviews
                    .GetByIdAsync(request.InterviewId);

            if (interview == null)
                throw new Exception("Interview not found");

            interview.Status = request.Status;

            await _unitOfWork.SaveChangesAsync();

            // Send Push Notification to Job Seeker
            try
            {
                var application = await _unitOfWork.JobApplications.GetByIdAsync(interview.JobApplicationId);
                if (application != null)
                {
                    var job = await _unitOfWork.Jobs.GetByIdAsync(application.JobId);
                    var jobTitle = job?.Title ?? "your application";

                    await _pushNotificationService.SendNotificationToUserAsync(
                        application.JobSeekerId,
                        "Interview Status Updated",
                        $"Your interview status for '{jobTitle}' is now '{request.Status}'.",
                        type: "InterviewStatus",
                        targetUrl: $"/interviews/{interview.Id}",
                        data: new Dictionary<string, string>
                        {
                            { "interviewId", interview.Id.ToString() },
                            { "status", request.Status.ToString() },
                            { "type", "InterviewStatus" }
                        });
                }
            }
            catch
            {
                // Non-blocking
            }

            return true;
        }
    }
}
