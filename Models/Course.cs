using System.ComponentModel.DataAnnotations;

namespace CourseConnect.Models;

public class Course
{
    public int CourseId { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; }

    [Required, StringLength(4000)]
    public string Description { get; set; }

    public int CategoryId { get; set; }
    public Category Category { get; set; }

    [Required]
    public string InstructorId { get; set; }
    public ApplicationUser Instructor { get; set; }

    public DifficultyLevel DifficultyLevel { get; set; } = DifficultyLevel.Beginner;

    [StringLength(260)]
    public string ThumbnailPath { get; set; }

    [StringLength(2000)]
    public string LearningObjectives { get; set; }

    public bool IsPublished { get; set; }

    /// <summary>Moderation workflow state (Draft -> PendingApproval -> Approved/Rejected).</summary>
    public CourseStatus Status { get; set; } = CourseStatus.Draft;

    [StringLength(500)]
    public string ModerationNote { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Module> Modules { get; set; } = new List<Module>();
    public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
    public ICollection<Quiz> Quizzes { get; set; } = new List<Quiz>();
    public ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();
}
