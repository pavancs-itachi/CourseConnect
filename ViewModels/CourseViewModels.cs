using CourseConnect.Models;

namespace CourseConnect.ViewModels;

public class CourseCardItem
{
    public int CourseId { get; set; }
    public string Title { get; set; }
    public string Description { get; set; }
    public string ThumbnailPath { get; set; }
    public string CategoryName { get; set; }
    public string InstructorName { get; set; }
    public DifficultyLevel DifficultyLevel { get; set; }
    public int EnrollmentCount { get; set; }
    public int LessonCount { get; set; }
}

public class CategoryTile
{
    public int CategoryId { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public int CourseCount { get; set; }
}

public class HomeViewModel
{
    public List<CourseCardItem> FeaturedCourses { get; set; } = new();
    public List<CategoryTile> Categories { get; set; } = new();
    public int TotalStudents { get; set; }
    public int TotalInstructors { get; set; }
    public int TotalCourses { get; set; }
}

public class CatalogViewModel
{
    public PaginatedList<CourseCardItem> Courses { get; set; }
    public string Search { get; set; }
    public int? CategoryId { get; set; }
    public DifficultyLevel? Difficulty { get; set; }
    public List<Category> Categories { get; set; } = new();
}

public class CourseDetailsViewModel
{
    public Course Course { get; set; }
    public List<Module> Modules { get; set; } = new();
    public List<string> Objectives { get; set; } = new();
    public int EnrollmentCount { get; set; }
    public int LessonCount { get; set; }
    public int QuizCount { get; set; }
    public int AssignmentCount { get; set; }
    public bool IsEnrolled { get; set; }
    public bool CanEnroll { get; set; }
    public bool IsOwnerOrAdmin { get; set; }
}
