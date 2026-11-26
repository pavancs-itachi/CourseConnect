namespace CourseConnect.Models;

public class Enrollment
{
    public int EnrollmentId { get; set; }

    public string StudentId { get; set; }
    public ApplicationUser Student { get; set; }

    public int CourseId { get; set; }
    public Course Course { get; set; }

    public DateTime EnrollmentDate { get; set; } = DateTime.UtcNow;

    /// <summary>0 - 100, enforced by a database CHECK constraint.</summary>
    public decimal ProgressPercentage { get; set; }

    public bool IsCompleted { get; set; }
}
