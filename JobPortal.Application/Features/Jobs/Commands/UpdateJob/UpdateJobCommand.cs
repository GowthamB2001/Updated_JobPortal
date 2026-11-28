using JobPortal.Domain.Domain.Enums;
using MediatR;
using System;
using System.Collections.Generic;

namespace JobPortal.Application.Features.Jobs.Commands.UpdateJob
{
    public class UpdateJobCommand : IRequest<Unit>
    {
        public Guid? Id { get; set; }

        public Guid JobId
        {
            get => _jobId != Guid.Empty ? _jobId : (Id ?? Guid.Empty);
            set => _jobId = value;
        }
        private Guid _jobId;

        public Guid RecruiterId { get; set; }

        public string? RecruiterType { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Company { get; set; } = string.Empty;

        public string Location { get; set; } = string.Empty;

        /// <summary>
        /// Matches "skills": [...] in GET /api/Jobs/my-jobs/{id}
        /// </summary>
        public List<string>? Skills { get; set; }

        /// <summary>
        /// Also accepts "keySkills": [...] for backward compatibility
        /// </summary>
        public List<string>? KeySkills { get; set; }

        public string? SalaryRange { get; set; }

        public decimal? MinSalary { get; set; }

        public decimal? MaxSalary { get; set; }

        public string Currency { get; set; } = "INR";

        public string Experience { get; set; } = string.Empty;

        public JobType? JobType { get; set; }

        public string WorkMode { get; set; } = string.Empty;

        public string JobDescription { get; set; } = string.Empty;

        public string Openings { get; set; } = string.Empty;

        public string CompanyOverview { get; set; } = string.Empty;

        public int? AutoRepostDays { get; set; }

        public bool? IsDraft { get; set; }

        public bool? IsActive { get; set; }

        public DateTime? PostedOn { get; set; }

        public DateTime? ExpiryDate { get; set; }
    }
}
