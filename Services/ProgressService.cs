using CourseConnect.Data;
using CourseConnect.Models;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Services;

public interface IProgressService
{
    Task<decimal> RecalculateAsync(string studentId, int courseId);
    Task<(bool Success, int CourseId, decimal Progress)> SetLessonCompletionAsync(string studentId, int lessonId, bool completed);
}

public class ProgressService : IProgressService
{
    private readonly ApplicationDbContext _db;
    private readonly INotificationService _notifications;
    private readonly ILogger<ProgressService> _logger;

    public ProgressService(ApplicationDbContext db, INotificationService notifications, ILogger<ProgressService> logger)
    {
        _db = db;
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<decimal> RecalculateAsync(string studentId, int courseId)
    {
        var enrollment = await _db.Enrollments
            .FirstOrDefaultAsync(e => e.StudentId == studentId && e.CourseId == courseId);
        if (enrollment == null) return 0;

        var total = await _db.Lessons.CountAsync(l => l.Module.CourseId == courseId);
        var done = await _db.LessonProgresses.CountAsync(p =>
            p.StudentId == studentId && p.IsCompleted && p.Lesson.Module.CourseId == courseId);

        var pct = total == 0 ? 0m : Math.Round(Math.Min(100m, done * 100m / total), 2);
        var wasCompleted = enrollment.IsCompleted;

        enrollment.ProgressPercentage = pct;
        enrollment.IsCompleted = total > 0 && done >= total;
        await _db.SaveChangesAsync();

        if (enrollment.IsCompleted && !wasCompleted)
        {
            var title = await _db.Courses.Where(c => c.CourseId == courseId).Select(c => c.Title).FirstOrDefaultAsync();
            await _notifications.NotifyAsync(studentId, $"Congratulations! You completed \"{title}\".");
        }
        return pct;
    }

    public async Task<(bool Success, int CourseId, decimal Progress)> SetLessonCompletionAsync(
        string studentId, int lessonId, bool completed)
    {
        var courseId = await _db.Lessons.Where(l => l.LessonId == lessonId)
            .Select(l => (int?)l.Module.CourseId).FirstOrDefaultAsync();
        if (courseId == null) return (false, 0, 0);

        var enrolled = await _db.Enrollments.AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId.Value);
        if (!enrolled) return (false, courseId.Value, 0);

        var record = await _db.LessonProgresses
            .FirstOrDefaultAsync(p => p.StudentId == studentId && p.LessonId == lessonId);

        if (record == null)
        {
            record = new LessonProgress { StudentId = studentId, LessonId = lessonId };
            _db.LessonProgresses.Add(record);
        }
        record.IsCompleted = completed;
        record.CompletedAt = completed ? DateTime.UtcNow : null;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Concurrent lesson progress update for {Student}/{Lesson}", studentId, lessonId);
        }

        var progress = await RecalculateAsync(studentId, courseId.Value);
        return (true, courseId.Value, progress);
    }
}
