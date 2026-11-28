using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JobPortal.Application.Features.Jobs.Commands.UpdateJob
{
    public class UpdateJobValidator
            : AbstractValidator<UpdateJobCommand>
    {
        public UpdateJobValidator()
        {
            RuleFor(x => x.JobId)
                .NotEmpty();

            RuleFor(x => x.Title)
                .MaximumLength(150)
                .When(x => !string.IsNullOrEmpty(x.Title));

            RuleFor(x => x.JobType)
                .IsInEnum()
                .When(x => x.JobType.HasValue);
        }
    }
}
