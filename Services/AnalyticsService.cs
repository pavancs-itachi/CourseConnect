using CourseConnect.Data;
using CourseConnect.Models;
using CourseConnect.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Services;

public interface IAnalyticsService
{
    Task<StudentDashboardViewModel> GetStudentDashboardAsync(string studentId, string fullName);
    Task<List<EnrolledCourseItem>> GetEnrolledCoursesAsync(string studentId);
    Task<List<AssignmentStatusItem>> GetAssignmentStatusesAsync(string studentId, int? courseId = null);
    Task<List<GradeItem>> GetGradesAsync(string studentId);
    Task<List<HistoryItem>> GetHistoryAsync(string studentId);
    Task<InstructorDashboardViewModel> GetInstructorDashboardAsync(string instructorId);
    Task<CourseAnalyticsViewModel> GetCourseAnalyticsAsync(Course course);
    Task<AdminDashboardViewModel> GetAdminDashboardAsync();
    Task<ReportsViewModel> GetReportsAsync();
}

public class AnalyticsService : IAnalyticsService
{
    private readonly ApplicationDbContext _db;

    public AnalyticsService(ApplicationDbContext db) => _db = db;

    // ------------------------------------------------------------------ student
    public async Task<List<EnrolledCourseItem>> GetEnrolledCoursesAsync(string studentId)
    {
        var items = await _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId && e.Course.IsPublished)
            .OrderByDescending(e => e.EnrollmentDate)
            .Select(e => new EnrolledCourseItem
            {
                CourseId = e.CourseId,
                Title = e.Course.Title,
                ThumbnailPath = e.Course.ThumbnailPath,
                InstructorName = e.Course.Instructor.FullName,
                CategoryName = e.Course.Category.Name,
                Progress = e.ProgressPercentage,
                IsCompleted = e.IsCompleted,
                EnrollmentDate = e.EnrollmentDate
            }).ToListAsync();

        if (items.Count == 0) return items;
        var ids = items.Select(i => i.CourseId).ToList();

        var lessonTotals = await _db.Lessons.AsNoTracking()
            .Where(l => ids.Contains(l.Module.CourseId))
            .GroupBy(l => l.Module.CourseId)
            .Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count);

        var lessonsDone = await _db.LessonProgresses.AsNoTracking()
            .Where(p => p.StudentId == studentId && p.IsCompleted && ids.Contains(p.Lesson.Module.CourseId))
            .GroupBy(p => p.Lesson.Module.CourseId)
            .Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count);

        var quizTotals = await _db.Quizzes.AsNoTracking()
            .Where(q => ids.Contains(q.CourseId))
            .GroupBy(q => q.CourseId)
            .Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count);

        var quizzesPassed = (await _db.QuizAttempts.AsNoTracking()
                .Where(a => a.StudentId == studentId && a.IsPassed && ids.Contains(a.Quiz.CourseId))
                .Select(a => new { a.QuizId, a.Quiz.CourseId }).Distinct().ToListAsync())
            .GroupBy(x => x.CourseId).ToDictionary(g => g.Key, g => g.Count());

        var assignmentTotals = await _db.Assignments.AsNoTracking()
            .Where(a => ids.Contains(a.CourseId))
            .GroupBy(a => a.CourseId)
            .Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count);

        var submitted = (await _db.AssignmentSubmissions.AsNoTracking()
                .Where(s => s.StudentId == studentId && ids.Contains(s.Assignment.CourseId))
                .Select(s => s.Assignment.CourseId).ToListAsync())
            .GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());

        foreach (var i in items)
        {
            i.TotalLessons = lessonTotals.GetValueOrDefault(i.CourseId);
            i.CompletedLessons = lessonsDone.GetValueOrDefault(i.CourseId);
            i.TotalQuizzes = quizTotals.GetValueOrDefault(i.CourseId);
            i.QuizzesPassed = quizzesPassed.GetValueOrDefault(i.CourseId);
            i.TotalAssignments = assignmentTotals.GetValueOrDefault(i.CourseId);
            i.AssignmentsSubmitted = submitted.GetValueOrDefault(i.CourseId);
        }
        return items;
    }

    public async Task<List<AssignmentStatusItem>> GetAssignmentStatusesAsync(string studentId, int? courseId = null)
    {
        var q = _db.Assignments.AsNoTracking()
            .Where(a => a.Course.IsPublished && a.Course.Enrollments.Any(e => e.StudentId == studentId));
        if (courseId.HasValue) q = q.Where(a => a.CourseId == courseId.Value);

        var rows = await q.OrderBy(a => a.DueDate).Select(a => new
        {
            a.AssignmentId,
            a.CourseId,
            CourseTitle = a.Course.Title,
            a.Title,
            a.DueDate,
            a.MaximumMarks,
            Sub = a.Submissions.Where(s => s.StudentId == studentId)
                .Select(s => new { s.SubmissionId, s.MarksAwarded, s.IsLate }).FirstOrDefault()
        }).ToListAsync();

        return rows.Select(r => new AssignmentStatusItem
        {
            AssignmentId = r.AssignmentId,
            CourseId = r.CourseId,
            CourseTitle = r.CourseTitle,
            Title = r.Title,
            DueDate = r.DueDate,
            MaximumMarks = r.MaximumMarks,
            SubmissionId = r.Sub?.SubmissionId,
            MarksAwarded = r.Sub?.MarksAwarded,
            IsLate = r.Sub != null && r.Sub.IsLate
        }).ToList();
    }

    public async Task<List<GradeItem>> GetGradesAsync(string studentId)
    {
        var assignmentGrades = await _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.StudentId == studentId && s.MarksAwarded != null)
            .Select(s => new GradeItem
            {
                Kind = "Assignment",
                CourseTitle = s.Assignment.Course.Title,
                Title = s.Assignment.Title,
                Score = s.MarksAwarded.Value,
                Max = s.Assignment.MaximumMarks,
                Feedback = s.Feedback,
                Date = s.GradedAt ?? s.SubmittedAt,
                SubmissionId = s.SubmissionId
            }).ToListAsync();

        var quizGrades = await _db.QuizAttempts.AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .Select(a => new GradeItem
            {
                Kind = "Quiz",
                CourseTitle = a.Quiz.Course.Title,
                Title = a.Quiz.Title,
                Score = a.Score,
                Max = a.TotalMarksAtAttempt,
                Date = a.AttemptedAt,
                Passed = a.IsPassed,
                AttemptId = a.AttemptId
            }).ToListAsync();

        return assignmentGrades.Concat(quizGrades).OrderByDescending(g => g.Date).ToList();
    }

    public async Task<List<HistoryItem>> GetHistoryAsync(string studentId)
    {
        var enrolls = await _db.Enrollments.AsNoTracking().Where(e => e.StudentId == studentId)
            .OrderByDescending(e => e.EnrollmentDate).Take(30)
            .Select(e => new HistoryItem { When = e.EnrollmentDate, Icon = "bi-journal-plus", Text = "Enrolled in the course", CourseTitle = e.Course.Title })
            .ToListAsync();

        var lessons = await _db.LessonProgresses.AsNoTracking()
            .Where(p => p.StudentId == studentId && p.IsCompleted && p.CompletedAt != null)
            .OrderByDescending(p => p.CompletedAt).Take(30)
            .Select(p => new HistoryItem { When = p.CompletedAt.Value, Icon = "bi-check-circle", Text = "Completed lesson: " + p.Lesson.Title, CourseTitle = p.Lesson.Module.Course.Title })
            .ToListAsync();

        var quizRows = await _db.QuizAttempts.AsNoTracking().Where(a => a.StudentId == studentId)
            .OrderByDescending(a => a.AttemptedAt).Take(30)
            .Select(a => new { a.AttemptedAt, a.Score, a.TotalMarksAtAttempt, a.IsPassed, QuizTitle = a.Quiz.Title, CourseTitle = a.Quiz.Course.Title })
            .ToListAsync();
        var quizzes = quizRows.Select(a => new HistoryItem
        {
            When = a.AttemptedAt,
            Icon = "bi-patch-question",
            Text = $"Quiz \"{a.QuizTitle}\": {a.Score}/{a.TotalMarksAtAttempt}" + (a.IsPassed ? " (passed)" : " (not passed)"),
            CourseTitle = a.CourseTitle
        }).ToList();

        var submissions = await _db.AssignmentSubmissions.AsNoTracking().Where(s => s.StudentId == studentId)
            .OrderByDescending(s => s.SubmittedAt).Take(30)
            .Select(s => new HistoryItem { When = s.SubmittedAt, Icon = "bi-upload", Text = "Submitted assignment: " + s.Assignment.Title, CourseTitle = s.Assignment.Course.Title })
            .ToListAsync();

        return enrolls.Concat(lessons).Concat(quizzes).Concat(submissions)
            .OrderByDescending(h => h.When).Take(60).ToList();
    }

    public async Task<StudentDashboardViewModel> GetStudentDashboardAsync(string studentId, string fullName)
    {
        var courses = await GetEnrolledCoursesAsync(studentId);
        var assignments = await GetAssignmentStatusesAsync(studentId);
        var grades = await GetGradesAsync(studentId);

        return new StudentDashboardViewModel
        {
            FullName = fullName,
            TotalEnrolled = courses.Count,
            CompletedCourses = courses.Count(c => c.IsCompleted),
            OverallProgress = courses.Count == 0 ? 0 : Math.Round(courses.Average(c => c.Progress), 1),
            PendingAssignments = assignments.Count(a => !a.IsSubmitted),
            QuizzesPassed = courses.Sum(c => c.QuizzesPassed),
            Courses = courses.Where(c => !c.IsCompleted).Take(4).ToList(),
            Upcoming = assignments.Where(a => !a.IsSubmitted).OrderBy(a => a.DueDate).Take(5).ToList(),
            RecentGrades = grades.Take(5).ToList(),
            ProgressChart = new ChartData
            {
                Labels = courses.Select(c => c.Title).ToList(),
                Values = courses.Select(c => c.Progress).ToList()
            }
        };
    }

    // --------------------------------------------------------------- instructor
    public async Task<InstructorDashboardViewModel> GetInstructorDashboardAsync(string instructorId)
    {
        var courses = await _db.Courses.AsNoTracking()
            .Where(c => c.InstructorId == instructorId)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new CourseSummaryItem
            {
                CourseId = c.CourseId,
                Title = c.Title,
                ThumbnailPath = c.ThumbnailPath,
                Status = c.Status,
                IsPublished = c.IsPublished,
                CategoryName = c.Category.Name,
                Enrollments = c.Enrollments.Count(),
                AverageProgress = c.Enrollments.Average(e => (decimal?)e.ProgressPercentage) ?? 0m,
                CreatedAt = c.CreatedAt
            }).ToListAsync();

        var totalStudents = await _db.Enrollments
            .Where(e => e.Course.InstructorId == instructorId)
            .Select(e => e.StudentId).Distinct().CountAsync();

        var pendingQuery = _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.Assignment.Course.InstructorId == instructorId && s.MarksAwarded == null);

        var pendingCount = await pendingQuery.CountAsync();
        var pending = await pendingQuery.OrderBy(s => s.SubmittedAt).Take(8)
            .Select(s => new PendingSubmissionItem
            {
                SubmissionId = s.SubmissionId,
                AssignmentTitle = s.Assignment.Title,
                CourseTitle = s.Assignment.Course.Title,
                StudentName = s.Student.FullName,
                SubmittedAt = s.SubmittedAt,
                IsLate = s.IsLate
            }).ToListAsync();

        var top = courses.OrderByDescending(c => c.Enrollments).Take(8).ToList();

        return new InstructorDashboardViewModel
        {
            TotalCourses = courses.Count,
            PublishedCourses = courses.Count(c => c.IsPublished),
            TotalStudents = totalStudents,
            PendingGrading = pendingCount,
            Courses = courses.Take(6).ToList(),
            PendingSubmissions = pending,
            EnrollmentsByCourse = new ChartData
            {
                Labels = top.Select(c => c.Title).ToList(),
                Values = top.Select(c => (decimal)c.Enrollments).ToList()
            }
        };
    }

    public async Task<CourseAnalyticsViewModel> GetCourseAnalyticsAsync(Course course)
    {
        var enrollments = await _db.Enrollments.AsNoTracking()
            .Where(e => e.CourseId == course.CourseId)
            .Select(e => new StudentProgressItem
            {
                StudentId = e.StudentId,
                FullName = e.Student.FullName,
                Email = e.Student.Email,
                EnrollmentDate = e.EnrollmentDate,
                Progress = e.ProgressPercentage,
                IsCompleted = e.IsCompleted
            }).ToListAsync();

        var vm = new CourseAnalyticsViewModel
        {
            Course = course,
            EnrollmentCount = enrollments.Count,
            CompletedCount = enrollments.Count(e => e.IsCompleted),
            AverageProgress = enrollments.Count == 0 ? 0 : Math.Round(enrollments.Average(e => e.Progress), 1),
            EnrollmentTrend = MonthlySeries(enrollments.Select(e => e.EnrollmentDate), 6),
            TopStudents = enrollments.OrderByDescending(e => e.Progress).Take(10).ToList()
        };

        var buckets = new (string Label, Func<decimal, bool> Match)[]
        {
            ("0%", p => p == 0),
            ("1-25%", p => p > 0 && p <= 25),
            ("26-50%", p => p > 25 && p <= 50),
            ("51-75%", p => p > 50 && p <= 75),
            ("76-99%", p => p > 75 && p < 100),
            ("100%", p => p >= 100)
        };
        foreach (var b in buckets)
        {
            vm.ProgressBuckets.Labels.Add(b.Label);
            vm.ProgressBuckets.Values.Add(enrollments.Count(e => b.Match(e.Progress)));
        }

        var quizzes = await _db.Quizzes.AsNoTracking().Where(q => q.CourseId == course.CourseId)
            .Select(q => new
            {
                q.Title,
                Attempts = q.Attempts.Select(a => new { a.Score, a.TotalMarksAtAttempt, a.IsPassed }).ToList()
            }).ToListAsync();

        vm.Quizzes = quizzes.Select(q => new QuizStat
        {
            Title = q.Title,
            Attempts = q.Attempts.Count,
            AveragePercentage = q.Attempts.Count == 0 ? 0 :
                Math.Round(q.Attempts.Average(a => a.TotalMarksAtAttempt == 0 ? 0m : a.Score * 100m / a.TotalMarksAtAttempt), 1),
            PassRate = q.Attempts.Count == 0 ? 0 : Math.Round(q.Attempts.Count(a => a.IsPassed) * 100m / q.Attempts.Count, 1)
        }).ToList();

        var assignments = await _db.Assignments.AsNoTracking().Where(a => a.CourseId == course.CourseId)
            .Select(a => new
            {
                a.Title,
                a.MaximumMarks,
                Marks = a.Submissions.Select(s => s.MarksAwarded).ToList()
            }).ToListAsync();

        vm.Assignments = assignments.Select(a =>
        {
            var graded = a.Marks.Where(m => m.HasValue).Select(m => m.Value).ToList();
            return new AssignmentStat
            {
                Title = a.Title,
                Submissions = a.Marks.Count,
                Graded = graded.Count,
                AveragePercentage = graded.Count == 0 ? 0 : Math.Round(graded.Average() * 100m / a.MaximumMarks, 1)
            };
        }).ToList();

        return vm;
    }

    // -------------------------------------------------------------------- admin
    private async Task<int> CountInRoleAsync(string role) =>
        await (from ur in _db.UserRoles
               join r in _db.Roles on ur.RoleId equals r.Id
               where r.Name == role
               select ur.UserId).CountAsync();

    public async Task<AdminDashboardViewModel> GetAdminDashboardAsync()
    {
        var since = DateTime.UtcNow.AddMonths(-6);
        var enrollDates = await _db.Enrollments.AsNoTracking()
            .Where(e => e.EnrollmentDate >= since).Select(e => e.EnrollmentDate).ToListAsync();

        return new AdminDashboardViewModel
        {
            TotalStudents = await CountInRoleAsync(AppRoles.Student),
            TotalInstructors = await CountInRoleAsync(AppRoles.Instructor),
            TotalCourses = await _db.Courses.CountAsync(),
            PublishedCourses = await _db.Courses.CountAsync(c => c.IsPublished),
            TotalEnrollments = await _db.Enrollments.CountAsync(),
            PendingApprovals = await _db.Courses.CountAsync(c => c.Status == CourseStatus.PendingApproval),
            EnrollmentsPerMonth = MonthlySeries(enrollDates, 6),
            CoursesByCategory = await CoursesByCategoryAsync(),
            RecentActivity = await RecentActivityAsync(10)
        };
    }

    public async Task<ReportsViewModel> GetReportsAsync()
    {
        var since = DateTime.UtcNow.AddMonths(-12);
        var enrollDates = await _db.Enrollments.AsNoTracking()
            .Where(e => e.EnrollmentDate >= since).Select(e => e.EnrollmentDate).ToListAsync();
        var userDates = await _db.Users.AsNoTracking()
            .Where(u => u.CreatedAt >= since).Select(u => u.CreatedAt).ToListAsync();

        var byDifficulty = await _db.Enrollments.AsNoTracking()
            .GroupBy(e => e.Course.DifficultyLevel)
            .Select(g => new { Level = g.Key, Total = g.Count(), Done = g.Count(x => x.IsCompleted) })
            .ToListAsync();

        var completion = new ChartData();
        foreach (var level in Enum.GetValues<DifficultyLevel>())
        {
            var row = byDifficulty.FirstOrDefault(x => x.Level == level);
            completion.Labels.Add(level.ToString());
            completion.Values.Add(row == null || row.Total == 0 ? 0 : Math.Round(row.Done * 100m / row.Total, 1));
        }

        var top = await _db.Courses.AsNoTracking()
            .Where(c => c.IsPublished)
            .OrderByDescending(c => c.Enrollments.Count())
            .Take(10)
            .Select(c => new CourseSummaryItem
            {
                CourseId = c.CourseId,
                Title = c.Title,
                CategoryName = c.Category.Name,
                Status = c.Status,
                IsPublished = c.IsPublished,
                Enrollments = c.Enrollments.Count(),
                AverageProgress = c.Enrollments.Average(e => (decimal?)e.ProgressPercentage) ?? 0m,
                CreatedAt = c.CreatedAt
            }).ToListAsync();

        return new ReportsViewModel
        {
            EnrollmentsPerMonth = MonthlySeries(enrollDates, 12),
            NewUsersPerMonth = MonthlySeries(userDates, 12),
            CoursesByCategory = await CoursesByCategoryAsync(),
            CompletionByDifficulty = completion,
            TopCourses = top,
            RecentActivity = await RecentActivityAsync(20),
            TotalCompletions = await _db.Enrollments.CountAsync(e => e.IsCompleted),
            AverageProgress = Math.Round(await _db.Enrollments.AverageAsync(e => (decimal?)e.ProgressPercentage) ?? 0m, 1)
        };
    }

    private async Task<ChartData> CoursesByCategoryAsync()
    {
        var rows = await _db.Categories.AsNoTracking()
            .Select(c => new { c.Name, Count = c.Courses.Count() })
            .OrderByDescending(x => x.Count).Take(8).ToListAsync();
        return new ChartData
        {
            Labels = rows.Select(r => r.Name).ToList(),
            Values = rows.Select(r => (decimal)r.Count).ToList()
        };
    }

    private async Task<List<ActivityItem>> RecentActivityAsync(int take)
    {
        var enrolls = await _db.Enrollments.AsNoTracking().OrderByDescending(e => e.EnrollmentDate).Take(take)
            .Select(e => new ActivityItem { When = e.EnrollmentDate, Icon = "bi-journal-plus", Text = e.Student.FullName + " enrolled in " + e.Course.Title })
            .ToListAsync();
        var users = await _db.Users.AsNoTracking().OrderByDescending(u => u.CreatedAt).Take(take)
            .Select(u => new ActivityItem { When = u.CreatedAt, Icon = "bi-person-plus", Text = u.FullName + " joined the platform" })
            .ToListAsync();
        var subs = await _db.AssignmentSubmissions.AsNoTracking().OrderByDescending(s => s.SubmittedAt).Take(take)
            .Select(s => new ActivityItem { When = s.SubmittedAt, Icon = "bi-upload", Text = s.Student.FullName + " submitted " + s.Assignment.Title })
            .ToListAsync();
        var courses = await _db.Courses.AsNoTracking().OrderByDescending(c => c.CreatedAt).Take(take)
            .Select(c => new ActivityItem { When = c.CreatedAt, Icon = "bi-journal-text", Text = "New course created: " + c.Title })
            .ToListAsync();

        return enrolls.Concat(users).Concat(subs).Concat(courses).OrderByDescending(a => a.When).Take(take).ToList();
    }

    private static ChartData MonthlySeries(IEnumerable<DateTime> dates, int months)
    {
        var now = DateTime.UtcNow;
        var start = new DateTime(now.Year, now.Month, 1).AddMonths(-(months - 1));
        var counts = dates.Where(d => d >= start)
            .GroupBy(d => new DateTime(d.Year, d.Month, 1))
            .ToDictionary(g => g.Key, g => g.Count());

        var chart = new ChartData();
        for (var i = 0; i < months; i++)
        {
            var m = start.AddMonths(i);
            chart.Labels.Add(m.ToString("MMM yyyy"));
            chart.Values.Add(counts.TryGetValue(m, out var c) ? c : 0);
        }
        return chart;
    }
}
