using JobPortal.Application.Contracts.Infrastructure;
using JobPortal.Application.Contracts.Persistence;
using MediatR;

namespace JobPortal.Application.Features.RegisterJobSeeker.Command.UpdateJobSeekerProfile
{
    public class UpdateJobSeekerProfileCommandHandler
        : IRequestHandler<UpdateJobSeekerProfileCommand>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IFileService _fileService;

        public UpdateJobSeekerProfileCommandHandler(
            IUnitOfWork unitOfWork,
            IFileService fileService)
        {
            _unitOfWork = unitOfWork;
            _fileService = fileService;
        }

        public async Task Handle(
            UpdateJobSeekerProfileCommand request,
            CancellationToken cancellationToken)
        {
            var profile = await _unitOfWork.JobSeekerProfile.GetByIdAsync(request.Id);

            if (profile == null)
                throw new Exception("Job Seeker not found.");

            // Fallbacks for backward compatibility
            var yearsOfExp = request.YearsOfExperience;
            if (!yearsOfExp.HasValue && (request.TotalExperienceYears.HasValue || request.TotalExperienceMonths.HasValue))
            {
                yearsOfExp = (request.TotalExperienceYears ?? 0) + Math.Round((request.TotalExperienceMonths ?? 0) / 12.0m, 2);
            }

            var lastMonthSal = request.LastMonthSalary;
            if (!lastMonthSal.HasValue && request.LastCompanySalary.HasValue)
            {
                lastMonthSal = Math.Round(request.LastCompanySalary.Value / 12.0m, 2);
            }

            var lastRoleDesig = request.LastRoleDesignation;
            if (string.IsNullOrWhiteSpace(lastRoleDesig) && request.Companies != null && request.Companies.Any())
            {
                lastRoleDesig = request.Companies.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.Designation))?.Designation;
            }

            if (!string.IsNullOrWhiteSpace(request.MobileNo))
            {
                var mobileExists = await _unitOfWork.JobSeekerProfile.GetByMobileNoAsync(request.MobileNo);
                if (mobileExists != null && mobileExists.Id != profile.Id)
                {
                    throw new Exception("Mobile number already registered to another account.");
                }
                profile.MobileNo = request.MobileNo;
            }

            profile.Name = request.Name;
            profile.Gender = request.Gender;
            profile.Education = request.Education;
            profile.Language = request.Language;
            profile.KeySkills = request.KeySkills;
            profile.WorkExperience = request.WorkExperience;
            profile.YearsOfExperience = yearsOfExp ?? profile.YearsOfExperience;
            profile.LastRoleDesignation = lastRoleDesig ?? profile.LastRoleDesignation;
            profile.LastMonthSalary = lastMonthSal ?? profile.LastMonthSalary;
            profile.PreferredLocation = request.PreferredLocation;
            profile.JobRole = request.JobRole;
            profile.LookingFor = request.LookingFor;

            // Mobile UI Registration Fields
            if (request.CurrentLocation != null) profile.CurrentLocation = request.CurrentLocation;
            if (request.EmploymentStatus != null) profile.EmploymentStatus = request.EmploymentStatus;
            if (request.NoticePeriod != null) profile.NoticePeriod = request.NoticePeriod;
            if (request.TotalExperienceYears != null) profile.TotalExperienceYears = request.TotalExperienceYears;
            if (request.TotalExperienceMonths != null) profile.TotalExperienceMonths = request.TotalExperienceMonths;
            if (request.TotalCompaniesWorked != null) profile.TotalCompaniesWorked = request.TotalCompaniesWorked;
            if (request.LastCompanySalary != null) profile.LastCompanySalary = request.LastCompanySalary;

            if (request.Companies != null && request.Companies.Any())
            {
                profile.CompaniesWorkedJson = System.Text.Json.JsonSerializer.Serialize(request.Companies);
            }
            else if (request.CompaniesWorkedJson != null)
            {
                profile.CompaniesWorkedJson = request.CompaniesWorkedJson;
            }

            if (!string.IsNullOrWhiteSpace(request.Email))
            {
                profile.Email = request.Email;
            }


            if (request.Resume != null && request.Resume.Length > 0)
            {
                profile.ResumeUrl = await _fileService.UploadResumeAsync(request.Resume);
            }

            await _unitOfWork.JobSeekerProfile.UpdateAsync(profile);

            await _unitOfWork.SaveChangesAsync();
        }
    }
}