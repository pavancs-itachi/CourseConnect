using CourseConnect.Data;
using CourseConnect.Models;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Services;

public interface IEnrollmentService
{
    Task<(bool Success, string Message)> EnrollAsync(string studentId, int courseId);
    Task<bool> IsEnrolledAsync(string studentId, int courseId);
}

public class EnrollmentService : IEnrollmentService
{
    private readonly ApplicationDbContext _db;
    private readonly INotificationService _notifications;
    private readonly ILogger<EnrollmentService> _logger;

    public EnrollmentService(ApplicationDbContext db, INotificationService notifications, ILogger<EnrollmentService> logger)
    {
        _db = db;
        _notifications = notifications;
        _logger = logger;
    }

    public Task<bool> IsEnrolledAsync(string studentId, int courseId) =>
        _db.Enrollments.AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId);

    public async Task<(bool Success, string Message)> EnrollAsync(string studentId, int courseId)
    {
        var course = await _db.Courses.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CourseId == courseId && c.IsPublished);
        if (course == null) return (false, "This course is not available for enrollment.");

        if (course.InstructorId == studentId) return (false, "You cannot enroll in your own course.");

        if (await IsEnrolledAsync(studentId, courseId)) return (false, "You are already enrolled in this course.");

        var student = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == studentId);
        if (student == null || !student.IsActive) return (false, "Your account cannot enroll in courses.");

        _db.Enrollments.Add(new Enrollment
        {
            StudentId = studentId,
            CourseId = courseId,
            EnrollmentDate = DateTime.UtcNow,
            ProgressPercentage = 0,
            IsCompleted = false
        });

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // The unique index (StudentId, CourseId) protects against double-clicks / concurrent requests.
            _logger.LogInformation(ex, "Duplicate enrollment blocked for {Student} in {Course}", studentId, courseId);
            return (false, "You are already enrolled in this course.");
        }

        await _notifications.NotifyAsync(course.InstructorId, $"{student.FullName} enrolled in \"{course.Title}\".");
        return (true, $"You are now enrolled in \"{course.Title}\".");
    }
}
