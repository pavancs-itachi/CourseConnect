using CourseConnect.Data;
using CourseConnect.Models;
using CourseConnect.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Services;

public static class CourseQueryExtensions
{
    public static IQueryable<CourseCardItem> ToCardItems(this IQueryable<Course> query) =>
        query.Select(c => new CourseCardItem
        {
            CourseId = c.CourseId,
            Title = c.Title,
            Description = c.Description,
            ThumbnailPath = c.ThumbnailPath,
            CategoryName = c.Category.Name,
            InstructorName = c.Instructor.FullName,
            DifficultyLevel = c.DifficultyLevel,
            EnrollmentCount = c.Enrollments.Count(),
            LessonCount = c.Modules.SelectMany(m => m.Lessons).Count()
        });
}

public interface ICourseService
{
    Task<(bool Success, string Message)> RequestPublishAsync(int courseId, string instructorId);
    Task<(bool Success, string Message)> UnpublishAsync(int courseId, string instructorId);
    /// <summary>Deletes a course (only when nobody is enrolled). ownerId = null means "admin, skip owner check".</summary>
    Task<(bool Success, string Message)> DeleteAsync(int courseId, string ownerId);
    Task RecalculateProgressAsync(int courseId);
}

public class CourseService : ICourseService
{
    private readonly ApplicationDbContext _db;
    private readonly ISettingsService _settings;
    private readonly INotificationService _notifications;
    private readonly IProgressService _progress;
    private readonly IFileStorageService _files;
    private readonly ILogger<CourseService> _logger;

    public CourseService(ApplicationDbContext db, ISettingsService settings, INotificationService notifications,
        IProgressService progress, IFileStorageService files, ILogger<CourseService> logger)
    {
        _db = db;
        _settings = settings;
        _notifications = notifications;
        _progress = progress;
        _files = files;
        _logger = logger;
    }

    public async Task<(bool Success, string Message)> RequestPublishAsync(int courseId, string instructorId)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.CourseId == courseId && c.InstructorId == instructorId);
        if (course == null) return (false, "Course not found.");

        var lessonCount = await _db.Lessons.CountAsync(l => l.Module.CourseId == courseId);
        if (lessonCount == 0)
            return (false, "Add at least one module with one lesson before publishing the course.");

        var requireApproval = await _settings.GetBoolAsync(SettingKeys.RequireCourseApproval, false);
        if (requireApproval)
        {
            course.Status = CourseStatus.PendingApproval;
            course.IsPublished = false;
            course.ModerationNote = null;
            await _db.SaveChangesAsync();

            var adminIds = await (from ur in _db.UserRoles
                                  join r in _db.Roles on ur.RoleId equals r.Id
                                  where r.Name == AppRoles.Admin
                                  select ur.UserId).ToListAsync();
            foreach (var id in adminIds)
                await _notifications.NotifyAsync(id, $"Course \"{course.Title}\" is waiting for approval.");

            return (true, "Your course was submitted for admin approval. You will be notified once it is reviewed.");
        }

        course.Status = CourseStatus.Approved;
        course.IsPublished = true;
        course.ModerationNote = null;
        await _db.SaveChangesAsync();
        return (true, "Your course is now published.");
    }

    public async Task<(bool Success, string Message)> UnpublishAsync(int courseId, string instructorId)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.CourseId == courseId && c.InstructorId == instructorId);
        if (course == null) return (false, "Course not found.");
        course.IsPublished = false;
        course.Status = CourseStatus.Draft;
        await _db.SaveChangesAsync();
        return (true, "The course was unpublished and is hidden from students.");
    }

    public async Task<(bool Success, string Message)> DeleteAsync(int courseId, string ownerId)
    {
        var query = _db.Courses.Where(c => c.CourseId == courseId);
        if (ownerId != null) query = query.Where(c => c.InstructorId == ownerId);
        var course = await query.FirstOrDefaultAsync();
        if (course == null) return (false, "Course not found.");

        if (await _db.Enrollments.AnyAsync(e => e.CourseId == courseId))
            return (false, "This course has enrolled students and cannot be deleted. Unpublish it instead.");

        var resources = await _db.Lessons.Where(l => l.Module.CourseId == courseId && l.ResourcePathOrUrl != null)
            .Select(l => l.ResourcePathOrUrl).ToListAsync();
        var thumbnail = course.ThumbnailPath;

        _db.Courses.Remove(course);
        await _db.SaveChangesAsync();

        foreach (var r in resources.Where(r => !r.StartsWith("http", StringComparison.OrdinalIgnoreCase))) _files.Delete(r);
        _files.Delete(thumbnail);
        _logger.LogInformation("Course {CourseId} deleted", courseId);
        return (true, "The course was deleted.");
    }

    public async Task RecalculateProgressAsync(int courseId)
    {
        var students = await _db.Enrollments.Where(e => e.CourseId == courseId).Select(e => e.StudentId).ToListAsync();
        foreach (var s in students) await _progress.RecalculateAsync(s, courseId);
    }
}
