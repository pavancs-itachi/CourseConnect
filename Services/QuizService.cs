using CourseConnect.Data;
using CourseConnect.Models;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Services;

public interface IQuizService
{
    /// <summary>Loads a quiz for a student if (and only if) they may take it right now.</summary>
    Task<(Quiz Quiz, int AttemptsUsed, string Error)> GetForTakingAsync(int quizId, string studentId);

    /// <summary>Scores the answers on the server and stores the attempt.</summary>
    Task<(bool Success, string Error, int AttemptId)> SubmitAsync(int quizId, string studentId, IDictionary<int, string> answers);

    /// <summary>Recomputes Quiz.TotalMarks from its questions.</summary>
    Task RecalculateTotalAsync(int quizId);
}

public class QuizService : IQuizService
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<QuizService> _logger;

    public QuizService(ApplicationDbContext db, ILogger<QuizService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<(Quiz Quiz, int AttemptsUsed, string Error)> GetForTakingAsync(int quizId, string studentId)
    {
        var quiz = await _db.Quizzes.AsNoTracking()
            .Include(q => q.Course)
            .Include(q => q.Questions)
            .FirstOrDefaultAsync(q => q.QuizId == quizId);

        if (quiz == null || !quiz.Course.IsPublished) return (null, 0, "This quiz is not available.");

        var enrolled = await _db.Enrollments.AnyAsync(e => e.StudentId == studentId && e.CourseId == quiz.CourseId);
        if (!enrolled) return (null, 0, "You must be enrolled in this course to take the quiz.");

        if (quiz.Questions.Count == 0 || quiz.PassingMarks > quiz.TotalMarks)
            return (null, 0, "This quiz is not ready yet. Please check back later.");

        var used = await _db.QuizAttempts.CountAsync(a => a.QuizId == quizId && a.StudentId == studentId);
        if (used >= quiz.MaximumAttempts)
            return (null, used, "You have used all available attempts for this quiz.");

        return (quiz, used, null);
    }

    public async Task<(bool Success, string Error, int AttemptId)> SubmitAsync(
        int quizId, string studentId, IDictionary<int, string> answers)
    {
        var (quiz, used, error) = await GetForTakingAsync(quizId, studentId);
        if (error != null) return (false, error, 0);

        // The score is computed here from the database. Nothing about the score comes from the client.
        var score = 0;
        foreach (var q in quiz.Questions)
        {
            if (answers != null && answers.TryGetValue(q.QuestionId, out var selected) &&
                string.Equals(selected?.Trim(), q.CorrectOption, StringComparison.OrdinalIgnoreCase))
            {
                score += q.Marks;
            }
        }

        var total = quiz.Questions.Sum(q => q.Marks);
        var attempt = new QuizAttempt
        {
            QuizId = quizId,
            StudentId = studentId,
            Score = score,
            TotalMarksAtAttempt = total,
            AttemptedAt = DateTime.UtcNow,
            IsPassed = score >= quiz.PassingMarks
        };

        _db.QuizAttempts.Add(attempt);
        await _db.SaveChangesAsync();
        _logger.LogInformation("Quiz {Quiz} attempt {Attempt} by {Student}: {Score}/{Total}", quizId, attempt.AttemptId, studentId, score, total);
        return (true, null, attempt.AttemptId);
    }

    public async Task RecalculateTotalAsync(int quizId)
    {
        var quiz = await _db.Quizzes.FirstOrDefaultAsync(q => q.QuizId == quizId);
        if (quiz == null) return;
        quiz.TotalMarks = await _db.QuizQuestions.Where(q => q.QuizId == quizId).SumAsync(q => (int?)q.Marks) ?? 0;
        await _db.SaveChangesAsync();
    }
}
