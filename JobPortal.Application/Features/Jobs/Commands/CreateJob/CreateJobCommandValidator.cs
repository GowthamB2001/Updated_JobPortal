using FluentValidation;
using System.Linq;

namespace JobPortal.Application.Features.Jobs.Commands.CreateJob
{
    public class CreateJobValidator : AbstractValidator<CreateJobCommand>
    {
        public CreateJobValidator()
        {
            RuleFor(x => x.RecruiterId)
                .NotEmpty().WithMessage("Recruiter ID is required.");

            RuleFor(x => x.Title)
                .MaximumLength(150);

            // Mandatory only for live publishes (IsDraft == false)
            RuleFor(x => x.Title)
                .NotEmpty().WithMessage("Job Title is required.")
                .When(x => !x.IsDraft);

            RuleFor(x => x.Location)
                .NotEmpty().WithMessage("Job Location is required.")
                .When(x => !x.IsDraft);

            RuleFor(x => x.SalaryRange)
                .NotEmpty()
                .When(x => !x.IsDraft && !x.MinSalary.HasValue && !x.MaxSalary.HasValue)
                .WithMessage("Salary Range or Minimum/Maximum Salary is required.");

            RuleFor(x => x.Experience)
                .NotEmpty().WithMessage("Experience is required.")
                .When(x => !x.IsDraft);

            RuleFor(x => x.JobDescription)
                .NotEmpty().WithMessage("Job Description is required.")
                .When(x => !x.IsDraft);

            RuleFor(x => x.Openings)
                .NotEmpty().WithMessage("Openings count is required.")
                .When(x => !x.IsDraft);

            RuleFor(x => x.WorkMode)
                .NotEmpty().WithMessage("Work Mode is required.")
                .When(x => !x.IsDraft);

            RuleFor(x => x.JobType)
                .IsInEnum().WithMessage("A valid Job Type must be selected.")
                .When(x => !x.IsDraft);

            RuleFor(x => x.KeySkills)
                .NotEmpty()
                .When(x => !x.IsDraft && (x.Skills == null || !x.Skills.Any()))
                .WithMessage("At least one key skill is required.");
        }
    }
}
