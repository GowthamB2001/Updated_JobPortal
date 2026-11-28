using JobPortal.Application.Contracts.Infrastructure;
using JobPortal.Application.Contracts.Persistence;
using JobPortal.Domain.Domain.Enums;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JobPortal.Application.Features.Interviews.Commands.RejectInterview
{
    public class RejectInterviewCommandHandler
         : IRequestHandler<RejectInterviewCommand, bool>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPushNotificationService _pushNotificationService;

        public RejectInterviewCommandHandler(
            IUnitOfWork unitOfWork,
            IPushNotificationService pushNotificationService)
        {
            _unitOfWork = unitOfWork;
            _pushNotificationService = pushNotificationService;
        }

        public async Task<bool> Handle(
            RejectInterviewCommand request,
            CancellationToken cancellationToken)
        {
            var interview =
                await _unitOfWork.Interviews
                    .GetByIdAsync(request.InterviewId);

            if (interview == null)
                throw new Exception("Interview not found");

            interview.Status =
                InterviewStatus.Rejected;

            await _unitOfWork.SaveChangesAsync();

            // Send Push Notification to Recruiter
            try
            {
                var application = await _unitOfWork.JobApplications.GetByIdAsync(interview.JobApplicationId);
                if (application != null)
                {
                    var job = await _unitOfWork.Jobs.GetByIdAsync(application.JobId);
                    if (job != null)
                    {
                        await _pushNotificationService.SendNotificationToUserAsync(
                            job.RecruiterId,
                            "❌ Interview Declined",
                            $"{application.Name} has DECLINED the interview invitation for '{job.Title}'.",
                            type: "InterviewDeclined",
                            targetUrl: $"/recruiter/interviews",
                            data: new Dictionary<string, string>
                            {
                                { "interviewId", interview.Id.ToString() },
                                { "applicationId", application.Id.ToString() },
                                { "candidateName", application.Name },
                                { "type", "InterviewDeclined" }
                            });
                    }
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
