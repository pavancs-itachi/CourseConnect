using System.ComponentModel.DataAnnotations;
using CourseConnect.Models;

namespace CourseConnect.ViewModels;

public class EnrolledCourseItem
{
    public int CourseId { get; set; }
    public string Title { get; set; }
    public string ThumbnailPath { get; set; }
    public string InstructorName { get; set; }
    public string CategoryName { get; set; }
    public decimal Progress { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime EnrollmentDate { get; set; }
    public int CompletedLessons { get; set; }
    public int TotalLessons { get; set; }
    public int QuizzesPassed { get; set; }
    public int TotalQuizzes { get; set; }
    public int AssignmentsSubmitted { get; set; }
    public int TotalAssignments { get; set; }
}

public class AssignmentStatusItem
{
    public int AssignmentId { get; set; }
    public int CourseId { get; set; }
    public string CourseTitle { get; set; }
    public string Title { get; set; }
    public DateTime DueDate { get; set; }
    public decimal MaximumMarks { get; set; }
    public int? SubmissionId { get; set; }
    public decimal? MarksAwarded { get; set; }
    public bool IsLate { get; set; }
    public bool IsGraded => MarksAwarded.HasValue;
    public bool IsSubmitted => SubmissionId.HasValue;
    public bool IsOverdue => !IsSubmitted && DueDate < DateTime.UtcNow;
    public string StatusText => IsGraded ? "Graded" : IsSubmitted ? (IsLate ? "Submitted (late)" : "Submitted") : IsOverdue ? "Overdue" : "Pending";
    public string StatusBadge => IsGraded ? "success" : IsSubmitted ? "primary" : IsOverdue ? "danger" : "warning";
}

public class GradeItem
{
    public string Kind { get; set; }
    public string CourseTitle { get; set; }
    public string Title { get; set; }
    public decimal Score { get; set; }
    public decimal Max { get; set; }
    public string Feedback { get; set; }
    public DateTime Date { get; set; }
    public bool? Passed { get; set; }
    public int? SubmissionId { get; set; }
    public int? AttemptId { get; set; }
    public decimal Percentage => Max > 0 ? Math.Round(Score * 100m / Max, 1) : 0;
}

public class HistoryItem
{
    public DateTime When { get; set; }
    public string Icon { get; set; }
    public string Text { get; set; }
    public string CourseTitle { get; set; }
}

public class StudentDashboardViewModel
{
    public string FullName { get; set; }
    public int TotalEnrolled { get; set; }
    public int CompletedCourses { get; set; }
    public decimal OverallProgress { get; set; }
    public int PendingAssignments { get; set; }
    public int QuizzesPassed { get; set; }
    public List<EnrolledCourseItem> Courses { get; set; } = new();
    public List<AssignmentStatusItem> Upcoming { get; set; } = new();
    public List<GradeItem> RecentGrades { get; set; } = new();
    public ChartData ProgressChart { get; set; } = new();
}

public class LearnCourseViewModel
{
    public Course Course { get; set; }
    public Enrollment Enrollment { get; set; }
    public List<Module> Modules { get; set; } = new();
    public HashSet<int> CompletedLessonIds { get; set; } = new();
    public List<QuizListItem> Quizzes { get; set; } = new();
    public List<AssignmentStatusItem> Assignments { get; set; } = new();
}

public class QuizListItem
{
    public int QuizId { get; set; }
    public string Title { get; set; }
    public string Description { get; set; }
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public int MaximumAttempts { get; set; }
    public int AttemptsUsed { get; set; }
    public int? BestScore { get; set; }
    public bool Passed { get; set; }
    public bool Ready { get; set; }
    public bool CanAttempt => Ready && AttemptsUsed < MaximumAttempts;
}

public class LessonViewModel
{
    public Lesson Lesson { get; set; }
    public Course Course { get; set; }
    public bool IsCompleted { get; set; }
    public Lesson Previous { get; set; }
    public Lesson Next { get; set; }
    public string EmbedUrl { get; set; }
    public bool IsExternalResource { get; set; }
    public decimal CourseProgress { get; set; }
}

public class QuizQuestionItem
{
    public int QuestionId { get; set; }
    public string Text { get; set; }
    public string OptionA { get; set; }
    public string OptionB { get; set; }
    public string OptionC { get; set; }
    public string OptionD { get; set; }
    public int Marks { get; set; }
}

/// <summary>Deliberately contains no correct answers.</summary>
public class QuizTakeViewModel
{
    public int QuizId { get; set; }
    public int CourseId { get; set; }
    public string Title { get; set; }
    public string Description { get; set; }
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public int MaximumAttempts { get; set; }
    public int AttemptsUsed { get; set; }
    public List<QuizQuestionItem> Questions { get; set; } = new();
}

public class QuizResultViewModel
{
    public QuizAttempt Attempt { get; set; }
    public Quiz Quiz { get; set; }
    public decimal Percentage { get; set; }
    public int AttemptsUsed { get; set; }
    public bool CanRetry => AttemptsUsed < Quiz.MaximumAttempts;
}

public class AssignmentSubmitViewModel
{
    public int AssignmentId { get; set; }

    [StringLength(8000), Display(Name = "Your answer")]
    public string SubmissionText { get; set; }

    [Display(Name = "Attachment (optional)")]
    public IFormFile Attachment { get; set; }

    public Assignment Assignment { get; set; }
    public AssignmentSubmission Existing { get; set; }
    public bool IsPastDue => Assignment != null && Assignment.DueDate < DateTime.UtcNow;
    public bool CanSubmit => Existing == null || Existing.MarksAwarded == null;
}
