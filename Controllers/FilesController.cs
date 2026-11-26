using CourseConnect.Data;
using CourseConnect.Models;
using CourseConnect.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Controllers;

/// <summary>
/// Serves private uploads (study materials and assignment submissions) after an authorisation check.
/// These files live in App_Data and have no public URL.
/// </summary>
[Authorize]
public class FilesController : AppController
{
    private readonly ApplicationDbContext _db;
    private readonly IFileStorageService _files;

    public FilesController(ApplicationDbContext db, IFileStorageService files)
    {
        _db = db;
        _files = files;
    }

    [HttpGet]
    public async Task<IActionResult> Material(int id)
    {
        var lesson = await _db.Lessons.AsNoTracking()
            .Include(l => l.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(l => l.LessonId == id);
        if (lesson == null || string.IsNullOrWhiteSpace(lesson.ResourcePathOrUrl)) return NotFound();

        var course = lesson.Module.Course;
        var uid = UserId;
        var allowed = User.IsInRole(AppRoles.Admin) || course.InstructorId == uid;
        if (!allowed && User.IsInRole(AppRoles.Student) && course.IsPublished)
            allowed = await _db.Enrollments.AnyAsync(e => e.StudentId == uid && e.CourseId == course.CourseId);
        if (!allowed) return Forbid();

        var path = _files.GetPrivateFullPath(lesson.ResourcePathOrUrl);
        if (path == null) return NotFound();

        var ext = Path.GetExtension(path);
        var safeTitle = new string(lesson.Title.Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-').ToArray()).Trim();
        if (string.IsNullOrEmpty(safeTitle)) safeTitle = "material";
        return Serve(path, safeTitle + ext);
    }

    [HttpGet]
    public async Task<IActionResult> Submission(int id)
    {
        var submission = await _db.AssignmentSubmissions.AsNoTracking()
            .Include(s => s.Assignment).ThenInclude(a => a.Course)
            .FirstOrDefaultAsync(s => s.SubmissionId == id);
        if (submission == null || string.IsNullOrWhiteSpace(submission.AttachmentPath)) return NotFound();

        var uid = UserId;
        var allowed = submission.StudentId == uid ||
                      submission.Assignment.Course.InstructorId == uid ||
                      User.IsInRole(AppRoles.Admin);
        if (!allowed) return Forbid();

        var path = _files.GetPrivateFullPath(submission.AttachmentPath);
        if (path == null) return NotFound();

        return Serve(path, $"submission-{id}{Path.GetExtension(path)}");
    }

    private IActionResult Serve(string physicalPath, string downloadName)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, no-store";
        // Passing a download name forces "Content-Disposition: attachment", so uploads are never rendered inline.
        return PhysicalFile(physicalPath, _files.GetContentType(physicalPath), downloadName);
    }
}
