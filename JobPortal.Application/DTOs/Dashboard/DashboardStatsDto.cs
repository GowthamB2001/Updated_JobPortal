using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JobPortal.Application.DTOs.Dashboard
{
    public class DashboardStatsDto
    {
        // Core Platform Stats
        public int TotalUsers { get; set; }

        public int TotalRecruiters { get; set; }

        public int TotalJobSeekers { get; set; }

        public int TotalJobs { get; set; }

        public int TotalApplications { get; set; }

        public int TotalSkills { get; set; }

        public int TotalResumes { get; set; }

        public int TotalJobRenewals { get; set; }

        public int TotalInterviews { get; set; }

        public int ScheduledInterviews { get; set; }

        public int AcceptedInterviews { get; set; }

        public int RejectedInterviews { get; set; }

        public int CompletedInterviews { get; set; }

        public int CancelledInterviews { get; set; }

        // Recruiter Dashboard Specific Properties & Aliases
        public int TotalApplicants { get; set; }

        public int RenewalJobs { get; set; }

        public int ActiveJobs { get; set; }

        public int ActiveJobPostings { get; set; }

        public int InProcess { get; set; }

        public int PendingApplications { get; set; }

        public int ShortlistedApplications { get; set; }

        public int HiredApplications { get; set; }

        public int RejectedApplications { get; set; }
    }
}
