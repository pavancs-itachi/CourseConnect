using System.ComponentModel.DataAnnotations;
using CourseConnect.Models;

namespace CourseConnect.ViewModels;

public class ActivityItem
{
    public DateTime When { get; set; }
    public string Icon { get; set; }
    public string Text { get; set; }
}

public class AdminDashboardViewModel
{
    public int TotalStudents { get; set; }
    public int TotalInstructors { get; set; }
    public int TotalCourses { get; set; }
    public int PublishedCourses { get; set; }
    public int TotalEnrollments { get; set; }
    public int PendingApprovals { get; set; }
    public ChartData EnrollmentsPerMonth { get; set; } = new();
    public ChartData CoursesByCategory { get; set; } = new();
    public List<ActivityItem> RecentActivity { get; set; } = new();
}

public class ReportsViewModel
{
    public ChartData EnrollmentsPerMonth { get; set; } = new();
    public ChartData NewUsersPerMonth { get; set; } = new();
    public ChartData CoursesByCategory { get; set; } = new();
    public ChartData CompletionByDifficulty { get; set; } = new();
    public List<CourseSummaryItem> TopCourses { get; set; } = new();
    public List<ActivityItem> RecentActivity { get; set; } = new();
    public int TotalCompletions { get; set; }
    public decimal AverageProgress { get; set; }
}

public class UserRow
{
    public string Id { get; set; }
    public string FullName { get; set; }
    public string Email { get; set; }
    public string Role { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsSelf { get; set; }
    public DateTimeOffset? LockoutEnd { get; set; }
    public bool IsSuspended => LockoutEnd.HasValue && LockoutEnd.Value > DateTimeOffset.UtcNow;
    public bool IsAdmin => Role == AppRoles.Admin;
}

public class UsersViewModel
{
    public PaginatedList<UserRow> Users { get; set; }
    public string Search { get; set; }
    public string Role { get; set; }
    public string Status { get; set; }
}

public class AdminCourseRow
{
    public int CourseId { get; set; }
    public string Title { get; set; }
    public string InstructorName { get; set; }
    public string CategoryName { get; set; }
    public CourseStatus Status { get; set; }
    public bool IsPublished { get; set; }
    public int Enrollments { get; set; }
    public int LessonCount { get; set; }
    public string ModerationNote { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AdminCoursesViewModel
{
    public PaginatedList<AdminCourseRow> Courses { get; set; }
    public string Search { get; set; }
    public string Status { get; set; }
    public bool ModerationEnabled { get; set; }
}

public class CategoryFormViewModel
{
    public int CategoryId { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; }

    [StringLength(500)]
    public string Description { get; set; }
}

public class CategoryRow
{
    public int CategoryId { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public int CourseCount { get; set; }
}

public class CategoriesViewModel
{
    public List<CategoryRow> Categories { get; set; } = new();
    public CategoryFormViewModel Form { get; set; } = new();
}

public class SettingsViewModel
{
    [Display(Name = "Require admin approval before courses are published")]
    public bool RequireCourseApproval { get; set; }

    [Display(Name = "Allow public registration")]
    public bool AllowPublicRegistration { get; set; }
}
