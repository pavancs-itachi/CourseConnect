using System.ComponentModel.DataAnnotations;
using CourseConnect.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CourseConnect.ViewModels;

public class CourseFormViewModel
{
    public int CourseId { get; set; }

    [Required, StringLength(150, MinimumLength = 5)]
    public string Title { get; set; }

    [Required, StringLength(4000, MinimumLength = 20)]
    public string Description { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Please select a category.")]
    [Display(Name = "Category")]
    public int CategoryId { get; set; }

    [Display(Name = "Difficulty level")]
    public DifficultyLevel DifficultyLevel { get; set; } = DifficultyLevel.Beginner;

    [StringLength(2000), Display(Name = "Learning objectives (one per line)")]
    public string LearningObjectives { get; set; }

    [Display(Name = "Thumbnail image")]
    public IFormFile Thumbnail { get; set; }

    public string ExistingThumbnailPath { get; set; }
    public IEnumerable<SelectListItem> Categories { get; set; } = new List<SelectListItem>();
}

public class ModuleFormViewModel
{
    public int ModuleId { get; set; }
    public int CourseId { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; }

    [StringLength(1000)]
    public string Description { get; set; }

    [Range(0, 1000), Display(Name = "Display order")]
    public int DisplayOrder { get; set; }
}

public class LessonFormViewModel
{
    public int LessonId { get; set; }
    public int ModuleId { get; set; }
    public int CourseId { get; set; }
    public string ModuleTitle { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; }

    [Display(Name = "Content type")]
    public LessonContentType ContentType { get; set; } = LessonContentType.Text;

    [StringLength(20000), Display(Name = "Lesson text")]
    public string Content { get; set; }

    [StringLength(500), Display(Name = "Video / external resource URL")]
    public string ResourceUrl { get; set; }

    [Display(Name = "Study material file")]
    public IFormFile MaterialFile { get; set; }

    public string ExistingResource { get; set; }

    [Range(0, 1000), Display(Name = "Display order")]
    public int DisplayOrder { get; set; }
}

public class ContentManageViewModel
{
    public Course Course { get; set; }
    public List<Module> Modules { get; set; } = new();
    public ModuleFormViewModel NewModule { get; set; } = new();
}

public class QuizFormViewModel
{
    public int QuizId { get; set; }
    public int CourseId { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; }

    [StringLength(1000)]
    public string Description { get; set; }

    [Range(0, 10000), Display(Name = "Passing marks")]
    public int PassingMarks { get; set; }

    [Range(1, 20), Display(Name = "Maximum attempts")]
    public int MaximumAttempts { get; set; } = 1;

    public int TotalMarks { get; set; }
}

public class QuestionFormViewModel
{
    public int QuestionId { get; set; }
    public int QuizId { get; set; }

    [Required, StringLength(1000), Display(Name = "Question")]
    public string QuestionText { get; set; }

    [Required, StringLength(500), Display(Name = "Option A")] public string OptionA { get; set; }
    [Required, StringLength(500), Display(Name = "Option B")] public string OptionB { get; set; }
    [Required, StringLength(500), Display(Name = "Option C")] public string OptionC { get; set; }
    [Required, StringLength(500), Display(Name = "Option D")] public string OptionD { get; set; }

    [Required, RegularExpression("^[A-Da-d]$", ErrorMessage = "Choose the correct option (A-D).")]
    [Display(Name = "Correct option")]
    public string CorrectOption { get; set; }

    [Range(1, 100)]
    public int Marks { get; set; } = 1;
}

public class QuizzesViewModel
{
    public Course Course { get; set; }
    public List<Quiz> Quizzes { get; set; } = new();
}

public class QuestionsViewModel
{
    public Quiz Quiz { get; set; }
    public Course Course { get; set; }
    public List<QuizQuestion> Questions { get; set; } = new();
    public QuestionFormViewModel Form { get; set; } = new();
}

public class AssignmentFormViewModel
{
    public int AssignmentId { get; set; }
    public int CourseId { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; }

    [Required, StringLength(4000, MinimumLength = 10)]
    public string Description { get; set; }

    [Required, Display(Name = "Due date (UTC)")]
    public DateTime? DueDate { get; set; }

    [Range(1, 1000), Display(Name = "Maximum marks")]
    public decimal MaximumMarks { get; set; } = 100;
}

public class AssignmentRow
{
    public Assignment Assignment { get; set; }
    public int SubmissionCount { get; set; }
    public int GradedCount { get; set; }
}

public class AssignmentsViewModel
{
    public Course Course { get; set; }
    public List<AssignmentRow> Assignments { get; set; } = new();
}

public class SubmissionsViewModel
{
    public Assignment Assignment { get; set; }
    public Course Course { get; set; }
    public List<AssignmentSubmission> Submissions { get; set; } = new();
    public int EnrolledCount { get; set; }
}

public class GradeViewModel
{
    public int SubmissionId { get; set; }

    [Required, Range(0, 1000), Display(Name = "Marks awarded")]
    public decimal? MarksAwarded { get; set; }

    [StringLength(2000)]
    public string Feedback { get; set; }

    // display only
    public AssignmentSubmission Submission { get; set; }
}

public class StudentProgressItem
{
    public string StudentId { get; set; }
    public string FullName { get; set; }
    public string Email { get; set; }
    public DateTime EnrollmentDate { get; set; }
    public decimal Progress { get; set; }
    public bool IsCompleted { get; set; }
}

public class InstructorEnrollmentsViewModel
{
    public Course Course { get; set; }
    public PaginatedList<StudentProgressItem> Students { get; set; }
}

public class CourseSummaryItem
{
    public int CourseId { get; set; }
    public string Title { get; set; }
    public string ThumbnailPath { get; set; }
    public CourseStatus Status { get; set; }
    public bool IsPublished { get; set; }
    public string CategoryName { get; set; }
    public int Enrollments { get; set; }
    public decimal AverageProgress { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class PendingSubmissionItem
{
    public int SubmissionId { get; set; }
    public string AssignmentTitle { get; set; }
    public string CourseTitle { get; set; }
    public string StudentName { get; set; }
    public DateTime SubmittedAt { get; set; }
    public bool IsLate { get; set; }
}

public class InstructorDashboardViewModel
{
    public int TotalCourses { get; set; }
    public int PublishedCourses { get; set; }
    public int TotalStudents { get; set; }
    public int PendingGrading { get; set; }
    public List<CourseSummaryItem> Courses { get; set; } = new();
    public List<PendingSubmissionItem> PendingSubmissions { get; set; } = new();
    public ChartData EnrollmentsByCourse { get; set; } = new();
}

public class QuizStat
{
    public string Title { get; set; }
    public int Attempts { get; set; }
    public decimal AveragePercentage { get; set; }
    public decimal PassRate { get; set; }
}

public class AssignmentStat
{
    public string Title { get; set; }
    public int Submissions { get; set; }
    public int Graded { get; set; }
    public decimal AveragePercentage { get; set; }
}

public class CourseAnalyticsViewModel
{
    public Course Course { get; set; }
    public int EnrollmentCount { get; set; }
    public int CompletedCount { get; set; }
    public decimal AverageProgress { get; set; }
    public ChartData EnrollmentTrend { get; set; } = new();
    public ChartData ProgressBuckets { get; set; } = new();
    public List<QuizStat> Quizzes { get; set; } = new();
    public List<AssignmentStat> Assignments { get; set; } = new();
    public List<StudentProgressItem> TopStudents { get; set; } = new();
}
