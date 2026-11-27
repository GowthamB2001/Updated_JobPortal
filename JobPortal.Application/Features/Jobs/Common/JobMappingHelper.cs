using JobPortal.Application.DTOs.Jobs;
using JobPortal.Domain.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace JobPortal.Application.Features.Jobs.Common
{
    public static class JobMappingHelper
    {
        public static bool IsSkillOrRoleMatch(Job job, JobSeekerProfile? profile)
        {
            if (profile == null) return false;

            var seekerSkills = (profile.KeySkills ?? "")
                .Split(new[] { ',', ';', '/', '|', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim().ToLower())
                .Where(s => s.Length > 1)
                .Distinct()
                .ToList();

            var seekerRole = (profile.JobRole ?? "").Trim().ToLower();

            if (seekerSkills.Count == 0 && string.IsNullOrWhiteSpace(seekerRole))
                return false;

            var jobSkills = (job.JobSkills ?? new List<JobSkill>())
                .Select(s => s.SkillName.Trim().ToLower())
                .Where(s => s.Length > 1)
                .Distinct()
                .ToList();

            var jobTitle = (job.Title ?? "").Trim().ToLower();
            var jobDesc = (job.JobDescription ?? "").Trim().ToLower();
            var aboutRole = (job.AboutTheRole ?? "").Trim().ToLower();

            // 1. Direct or partial skill overlap
            if (seekerSkills.Count > 0 && jobSkills.Count > 0)
            {
                bool hasSkillOverlap = jobSkills.Any(js =>
                    seekerSkills.Any(ss =>
                        js == ss ||
                        js.Contains(ss) ||
                        ss.Contains(js) ||
                        (js.Length >= 3 && ss.Length >= 3 && (js.StartsWith(ss) || ss.StartsWith(js)))));

                if (hasSkillOverlap) return true;

                // Word boundary check (e.g. "ui/ux design" vs "ui/ux")
                bool wordMatch = jobSkills.Any(js =>
                {
                    var jsWords = js.Split(new[] { ' ', '/', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
                    return seekerSkills.Any(ss =>
                    {
                        var ssWords = ss.Split(new[] { ' ', '/', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
                        return jsWords.Any(jw => ssWords.Any(sw => jw == sw || (jw.Length > 3 && sw.Length > 3 && (jw.Contains(sw) || sw.Contains(jw)))));
                    });
                });

                if (wordMatch) return true;
            }

            // 2. Seeker skill mentioned in Job Title or Job Description
            if (seekerSkills.Count > 0)
            {
                bool skillInText = seekerSkills.Any(ss =>
                    (!string.IsNullOrWhiteSpace(jobTitle) && (jobTitle.Contains(ss) || ss.Contains(jobTitle))) ||
                    (ss.Length >= 3 && (jobDesc.Contains(ss) || aboutRole.Contains(ss))));

                if (skillInText) return true;
            }

            // 3. Job skill mentioned in Seeker profile
            if (jobSkills.Count > 0)
            {
                var profileSkillsLower = (profile.KeySkills ?? "").ToLower();
                bool jobSkillInProfile = jobSkills.Any(js =>
                    (!string.IsNullOrWhiteSpace(profileSkillsLower) && profileSkillsLower.Contains(js)) ||
                    (!string.IsNullOrWhiteSpace(seekerRole) && (seekerRole.Contains(js) || js.Contains(seekerRole))));

                if (jobSkillInProfile) return true;
            }

            // 4. Seeker Role matches Job Title
            if (!string.IsNullOrWhiteSpace(seekerRole) && !string.IsNullOrWhiteSpace(jobTitle))
            {
                if (jobTitle == seekerRole || jobTitle.Contains(seekerRole) || seekerRole.Contains(jobTitle))
                    return true;

                var rWords = seekerRole.Split(new[] { ' ', '-', '/' }, StringSplitOptions.RemoveEmptyEntries)
                    .Where(w => w.Length > 2 && w != "developer" && w != "engineer" && w != "junior" && w != "senior")
                    .ToList();
                if (rWords.Count > 0 && rWords.Any(rw => jobTitle.Contains(rw)))
                    return true;
            }

            return false;
        }

        public static JobListDto MapToJobListDto(
            Job job,
            JobSeekerProfile? profile,
            IReadOnlyCollection<JobApplication> allApplications,
            IReadOnlyCollection<Guid>? savedJobIds = null)
        {
            var skills = job.JobSkills?.Select(x => x.SkillName).ToList() ?? new List<string>();

            // Calculate Match Percentage
            int matchPercentage = 50;
            string matchDescription = "General match based on active listings.";
            if (profile != null)
            {
                // Normalize seeker skills
                var seekerSkills = (profile.KeySkills ?? "")
                    .Split(new[] { ',', ';', '/', '|', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim().ToLower())
                    .Where(s => s.Length > 1)
                    .Distinct()
                    .ToList();

                var jobSkillsLower = skills
                    .Select(s => s.Trim().ToLower())
                    .Where(s => s.Length > 1)
                    .Distinct()
                    .ToList();

                var jobTitle = (job.Title ?? "").Trim().ToLower();
                var jobText = $"{jobTitle} {job.JobDescription} {job.AboutTheRole}".ToLower();

                // 1. Skill Match (Up to 60%)
                double skillScore = 0.0;
                if (seekerSkills.Count > 0)
                {
                    int seekerMatched = 0;
                    foreach (var ss in seekerSkills)
                    {
                        bool matched = false;

                        // Check against job skills
                        if (jobSkillsLower.Count > 0)
                        {
                            matched = jobSkillsLower.Any(js =>
                                js == ss ||
                                js.Contains(ss) ||
                                ss.Contains(js) ||
                                (js.Length >= 3 && ss.Length >= 3 && (js.StartsWith(ss) || ss.StartsWith(js))));

                            if (!matched)
                            {
                                var ssWords = ss.Split(new[] { ' ', '/', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
                                matched = jobSkillsLower.Any(js =>
                                {
                                    var jsWords = js.Split(new[] { ' ', '/', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
                                    return jsWords.Any(jw => ssWords.Any(sw => jw == sw || (jw.Length > 3 && sw.Length > 3 && (jw.Contains(sw) || sw.Contains(jw)))));
                                });
                            }
                        }

                        // Also check if seeker skill is in job title (e.g. "ios" in "iOS Developer") or job text
                        if (!matched)
                        {
                            if (!string.IsNullOrWhiteSpace(jobTitle) && (jobTitle.Contains(ss) || ss.Contains(jobTitle)))
                            {
                                matched = true;
                            }
                            else if (ss.Length >= 3 && jobText.Contains(ss))
                            {
                                matched = true;
                            }
                        }

                        if (matched)
                        {
                            seekerMatched++;
                        }
                    }

                    int jobSkillsMatched = 0;
                    if (jobSkillsLower.Count > 0)
                    {
                        foreach (var js in jobSkillsLower)
                        {
                            bool matched = seekerSkills.Any(ss =>
                                js == ss ||
                                js.Contains(ss) ||
                                ss.Contains(js) ||
                                (js.Length >= 3 && ss.Length >= 3 && (js.StartsWith(ss) || ss.StartsWith(js))));

                            if (!matched)
                            {
                                var jsWords = js.Split(new[] { ' ', '/', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
                                matched = seekerSkills.Any(ss =>
                                {
                                    var ssWords = ss.Split(new[] { ' ', '/', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
                                    return jsWords.Any(jw => ssWords.Any(sw => jw == sw || (jw.Length > 3 && sw.Length > 3 && (jw.Contains(sw) || sw.Contains(jw)))));
                                });
                            }

                            if (!matched && !string.IsNullOrWhiteSpace(profile.JobRole) && profile.JobRole.ToLower().Contains(js))
                            {
                                matched = true;
                            }

                            if (matched)
                            {
                                jobSkillsMatched++;
                            }
                        }
                    }

                    double seekerRatio = (double)seekerMatched / seekerSkills.Count;
                    double jobRatio = jobSkillsLower.Count > 0 ? (double)jobSkillsMatched / jobSkillsLower.Count : seekerRatio;
                    double combinedRatio = Math.Max(seekerRatio, (seekerRatio * 0.5) + (jobRatio * 0.5));
                    skillScore = combinedRatio * 60.0;
                }

                // 2. Role / Title Relevance (Up to 25%)
                double roleScore = 0.0;
                if (!string.IsNullOrWhiteSpace(profile.JobRole) && !string.IsNullOrWhiteSpace(job.Title))
                {
                    var pRole = profile.JobRole.Trim().ToLower();
                    var jTitle = job.Title.Trim().ToLower();

                    if (jTitle == pRole)
                    {
                        roleScore = 25.0;
                    }
                    else if (jTitle.Contains(pRole) || pRole.Contains(jTitle))
                    {
                        roleScore = 22.0;
                    }
                    else
                    {
                        var pWords = pRole.Split(new[] { ' ', '-', '/' }, StringSplitOptions.RemoveEmptyEntries)
                            .Where(w => w.Length > 2)
                            .ToList();
                        var jWords = jTitle.Split(new[] { ' ', '-', '/' }, StringSplitOptions.RemoveEmptyEntries)
                            .Where(w => w.Length > 2)
                            .ToList();

                        int common = pWords.Count(pw => jWords.Any(jw => jw == pw || jw.Contains(pw) || pw.Contains(jw)));
                        if (common > 0)
                        {
                            roleScore = Math.Min(18.0, ((double)common / Math.Max(pWords.Count, 1)) * 18.0);
                        }
                    }
                }

                // 3. Location & Work Mode Match (Up to 10%)
                double locationScore = 0.0;
                var workMode = job.WorkMode?.Trim().ToLower() ?? "";
                if (workMode.Contains("remote"))
                {
                    locationScore = 10.0;
                }
                else if (!string.IsNullOrWhiteSpace(job.Location))
                {
                    var jLoc = job.Location.Trim().ToLower();
                    var prefLoc = profile.PreferredLocation?.Trim().ToLower() ?? "";
                    var currLoc = profile.CurrentLocation?.Trim().ToLower() ?? "";

                    if ((!string.IsNullOrWhiteSpace(prefLoc) && (jLoc.Contains(prefLoc) || prefLoc.Contains(jLoc))) ||
                        (!string.IsNullOrWhiteSpace(currLoc) && (jLoc.Contains(currLoc) || currLoc.Contains(jLoc))))
                    {
                        locationScore = 10.0;
                    }
                    else if (workMode.Contains("hybrid"))
                    {
                        locationScore = 5.0;
                    }
                }

                // 4. Experience Match (Up to 5%)
                double expScore = 2.0;
                if (profile.YearsOfExperience.HasValue && !string.IsNullOrWhiteSpace(job.Experience))
                {
                    var jExp = job.Experience.ToLower();
                    var yoe = profile.YearsOfExperience.Value;
                    if ((yoe <= 2 && (jExp.Contains("0-") || jExp.Contains("1-") || jExp.Contains("entry") || jExp.Contains("fresher"))) ||
                        (yoe >= 2 && yoe <= 5 && (jExp.Contains("2-") || jExp.Contains("3-") || jExp.Contains("mid"))) ||
                        (yoe > 5 && (jExp.Contains("5+") || jExp.Contains("senior") || jExp.Contains("lead"))))
                    {
                        expScore = 5.0;
                    }
                }

                double total = skillScore + roleScore + locationScore + expScore;

                // Dynamic percentage: ranges from 10% to 98% based on real data
                matchPercentage = (int)Math.Clamp(Math.Round(total), 10, 98);

                // Meaningful match descriptions
                if (matchPercentage >= 80)
                    matchDescription = "Outstanding match! Your skills and role strongly align with this opportunity.";
                else if (matchPercentage >= 65)
                    matchDescription = "Great match based on your primary skills and job role.";
                else if (matchPercentage >= 45)
                    matchDescription = "Moderate match based on your experience and location.";
                else if (matchPercentage >= 25)
                    matchDescription = "Partial match. Consider learning additional required skills.";
                else
                    matchDescription = "Low match based on your current profile skills.";
            }

            // Expiry & Countdown
            var remainingSpan = job.ExpiryDate > DateTime.UtcNow
                ? job.ExpiryDate - DateTime.UtcNow
                : TimeSpan.Zero;

            double remainingSeconds = Math.Max(0, remainingSpan.TotalSeconds);
            int totalHoursInt = (int)Math.Max(0, Math.Floor(remainingSpan.TotalHours));
            int days = (int)Math.Max(0, remainingSpan.TotalDays);
            int hours = Math.Max(0, remainingSpan.Hours);
            int minutes = Math.Max(0, remainingSpan.Minutes);
            int seconds = Math.Max(0, remainingSpan.Seconds);

            string closesIn = remainingSpan.TotalHours >= 24
                ? $"{days}d {hours:D2}:{minutes:D2}:{seconds:D2}"
                : $"{totalHoursInt:D2}:{minutes:D2}:{seconds:D2}";

            // Applicants
            int applicantCount = allApplications?.Count(a => a.JobId == job.Id) ?? 0;

            bool hasApplied = profile != null && (allApplications?.Any(a => a.JobId == job.Id && a.JobSeekerId == profile.Id) ?? false);

            var companyOverview = !string.IsNullOrWhiteSpace(job.CompanyOverview)
                ? job.CompanyOverview
                : $"{job.Company} is a leading provider of enterprise software solutions, focusing on innovative technologies that drive business growth.";

            return new JobListDto
            {
                Id = job.Id,
                Title = job.Title,
                Company = job.Company,
                Location = job.Location,
                CompanyLogo = null,
                CompanyOverview = companyOverview,
                CompanyProfile = companyOverview,

                MatchPercentage = matchPercentage,
                ProfileMatchDescription = matchDescription,
                IsActiveRecruiter = true,
                FastReply = true,
                ReplyRate = "92% reply rate",
                IsActivelyHiring = true,
                IsBookmarked = savedJobIds != null && savedJobIds.Contains(job.Id),
                IsSaved = savedJobIds != null && savedJobIds.Contains(job.Id),

                SalaryRange = !string.IsNullOrWhiteSpace(job.SalaryRange)
                    ? job.SalaryRange
                    : (job.MinSalary.HasValue && job.MaxSalary.HasValue ? $"₹{Convert.ToInt64(job.MinSalary.Value):N0} - ₹{Convert.ToInt64(job.MaxSalary.Value):N0}" : "₹5,00,000 - ₹15,00,000"),
                MinSalary = job.MinSalary ?? 500000,
                MaxSalary = job.MaxSalary ?? 1500000,
                Currency = string.IsNullOrWhiteSpace(job.Currency) ? "INR" : job.Currency,
                Experience = !string.IsNullOrWhiteSpace(job.Experience) ? job.Experience : "1-3 Years",
                JobType = job.JobType,
                WorkMode = !string.IsNullOrWhiteSpace(job.WorkMode) ? job.WorkMode : "Hybrid",
                Openings = !string.IsNullOrWhiteSpace(job.Openings) ? job.Openings : "01",
                KeySkills = skills,

                ApplicantCount = applicantCount,
                PostedOn = job.PostedOn,
                ExpiryDate = job.ExpiryDate,
                ClosesIn = closesIn,
                RemainingSeconds = remainingSeconds,
                HasApplied = hasApplied,

                JobDescription = !string.IsNullOrWhiteSpace(job.JobDescription)
                    ? job.JobDescription
                    : "We are seeking a talented professional to join our dynamic team and build next-generation applications.",
            };
        }
    }
}
