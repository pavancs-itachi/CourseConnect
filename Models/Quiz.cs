using System.ComponentModel.DataAnnotations;

namespace CourseConnect.Models;

public class Quiz
{
    public int QuizId { get; set; }

    public int CourseId { get; set; }
    public Course Course { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; }

    [StringLength(1000)]
    public string Description { get; set; }

    public int PassingMarks { get; set; }

    /// <summary>Always recomputed by the server as the sum of question marks.</summary>
    public int TotalMarks { get; set; }

    public int MaximumAttempts { get; set; } = 1;

    public ICollection<QuizQuestion> Questions { get; set; } = new List<QuizQuestion>();
    public ICollection<QuizAttempt> Attempts { get; set; } = new List<QuizAttempt>();
}

public class QuizQuestion
{
    public int QuestionId { get; set; }

    public int QuizId { get; set; }
    public Quiz Quiz { get; set; }

    [Required, StringLength(1000)]
    public string QuestionText { get; set; }

    [Required, StringLength(500)] public string OptionA { get; set; }
    [Required, StringLength(500)] public string OptionB { get; set; }
    [Required, StringLength(500)] public string OptionC { get; set; }
    [Required, StringLength(500)] public string OptionD { get; set; }

    /// <summary>"A", "B", "C" or "D". Never sent to the browser before submission.</summary>
    [Required, StringLength(1)]
    public string CorrectOption { get; set; }

    public int Marks { get; set; } = 1;
}

public class QuizAttempt
{
    public int AttemptId { get; set; }

    public int QuizId { get; set; }
    public Quiz Quiz { get; set; }

    public string StudentId { get; set; }
    public ApplicationUser Student { get; set; }

    public int Score { get; set; }
    public int TotalMarksAtAttempt { get; set; }
    public DateTime AttemptedAt { get; set; } = DateTime.UtcNow;
    public bool IsPassed { get; set; }
}
