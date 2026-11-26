using System.ComponentModel.DataAnnotations;

namespace CourseConnect.Models;

public class Assignment
{
    public int AssignmentId { get; set; }

    public int CourseId { get; set; }
    public Course Course { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; }

    [Required, StringLength(4000)]
    public string Description { get; set; }

    public DateTime DueDate { get; set; }

    public decimal MaximumMarks { get; set; } = 100;

    public ICollection<AssignmentSubmission> Submissions { get; set; } = new List<AssignmentSubmission>();
}

public class AssignmentSubmission
{
    public int SubmissionId { get; set; }

    public int AssignmentId { get; set; }
    public Assignment Assignment { get; set; }

    public string StudentId { get; set; }
    public ApplicationUser Student { get; set; }

    [StringLength(8000)]
    public string SubmissionText { get; set; }

    /// <summary>Relative path inside the private upload folder (never a public URL).</summary>
    [StringLength(260)]
    public string AttachmentPath { get; set; }

    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public bool IsLate { get; set; }

    public decimal? MarksAwarded { get; set; }

    [StringLength(2000)]
    public string Feedback { get; set; }

    public DateTime? GradedAt { get; set; }
}
