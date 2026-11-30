using JobPortal.Domain.Domain.Enums;
using MediatR;
using System;
using System.Collections.Generic;

namespace JobPortal.Application.Features.Jobs.Commands.PublishJob
{
    public class PublishJobResponse
    {
        public bool Success { get; set; } = true;
        public string Message { get; set; } = "Job published successfully.";
        public Guid JobId { get; set; }
        public bool IsDraft { get; set; } = false;
        public bool IsActive { get; set; } = true;
        public DateTime PostedOn { get; set; }
        public DateTime ExpiryDate { get; set; }
    }

    public class PublishJobCommand : IRequest<PublishJobResponse>
    {
        public Guid JobId { get; set; }
        public Guid RecruiterId { get; set; }

        public string? Title { get; set; }
        public string? Company { get; set; }
        public string? Location { get; set; }
        public List<string>? Skills { get; set; }
        public List<string>? KeySkills { get; set; }
        public string? SalaryRange { get; set; }
        public decimal? MinSalary { get; set; }
        public decimal? MaxSalary { get; set; }
        public string? Currency { get; set; }
        public string? Experience { get; set; }
        public JobType? JobType { get; set; }
        public string? WorkMode { get; set; }
        public string? JobDescription { get; set; }
        public string? Openings { get; set; }
        public string? CompanyOverview { get; set; }
        public int? AutoRepostDays { get; set; }
    }
}
