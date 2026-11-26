using CourseConnect.Data;
using CourseConnect.Models;
using CourseConnect.Services;
using CourseConnect.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Controllers;

/// <summary>Shared helpers for every instructor controller. Ownership is always checked against the signed-in user.</summary>
[Authorize(Policy = AppPolicies.InstructorOnly)]
public abstract class InstructorBaseController : AppController
{
    protected readonly ApplicationDbContext Db;

    protected InstructorBaseController(ApplicationDbContext db) => Db = db;

    /// <summary>Returns the course only if it belongs to the current instructor, otherwise null.</summary>
    protected Task<Course> GetOwnedCourseAsync(int courseId)
    {
        var uid = UserId;
        return Db.Courses.FirstOrDefaultAsync(c => c.CourseId == courseId && c.InstructorId == uid);
    }
}

public class InstructorController : InstructorBaseController
{
    private readonly IAnalyticsService _analytics;
    private readonly ICourseService _courses;
    private readonly IFileStorageService _files;
    private readonly ILogger<InstructorController> _logger;

    public InstructorController(ApplicationDbContext db, IAnalyticsService analytics, ICourseService courses,
        IFileStorageService files, ILogger<InstructorController> logger) : base(db)
    {
        _analytics = analytics;
        _courses = courses;
        _files = files;
        _logger = logger;
    }

    public async Task<IActionResult> Dashboard() =>
        View(await _analytics.GetInstructorDashboardAsync(UserId));

    // ----------------------------------------------------------------- courses
    public async Task<IActionResult> Courses(string search, int page = 1)
    {
        var uid = UserId;
        var query = Db.Courses.AsNoTracking().Where(c => c.InstructorId == uid);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c => c.Title.Contains(term));
        }

        var list = await PaginatedList<CourseSummaryItem>.CreateAsync(
            query.OrderByDescending(c => c.CreatedAt).Select(c => new CourseSummaryItem
            {
                CourseId = c.CourseId,
                Title = c.Title,
                ThumbnailPath = c.ThumbnailPath,
                Status = c.Status,
                IsPublished = c.IsPublished,
                CategoryName = c.Category.Name,
                Enrollments = c.Enrollments.Count(),
                AverageProgress = c.Enrollments.Average(e => (decimal?)e.ProgressPercentage) ?? 0m,
                CreatedAt = c.CreatedAt
            }), page, 8);

        ViewData["Search"] = search;
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> CreateCourse()
    {
        var model = new CourseFormViewModel();
        await PopulateCategoriesAsync(model);
        return View("CourseForm", model);
    }

    [HttpPost]
    public async Task<IActionResult> CreateCourse(CourseFormViewModel model)
    {
        model.CourseId = 0;
        await ValidateCourseFormAsync(model);

        string thumbnail = null;
        if (ModelState.IsValid && model.Thumbnail != null && model.Thumbnail.Length > 0)
        {
            var saved = await _files.SaveAsync(model.Thumbnail, UploadKind.Image);
            if (!saved.Success) ModelState.AddModelError(nameof(model.Thumbnail), saved.Error);
            else thumbnail = saved.StoredPath;
        }

        if (!ModelState.IsValid)
        {
            await PopulateCategoriesAsync(model);
            return View("CourseForm", model);
        }

        var course = new Course
        {
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            CategoryId = model.CategoryId,
            InstructorId = UserId,           // always the signed-in instructor, never a posted value
            DifficultyLevel = model.DifficultyLevel,
            LearningObjectives = NormalizeObjectives(model.LearningObjectives),
            ThumbnailPath = thumbnail,
            IsPublished = false,
            Status = CourseStatus.Draft
        };
        Db.Courses.Add(course);
        await Db.SaveChangesAsync();

        SetSuccess("Course created. Now add modules and lessons.");
        return RedirectToAction("Index", "InstructorContent", new { courseId = course.CourseId });
    }

    [HttpGet]
    public async Task<IActionResult> EditCourse(int id)
    {
        var course = await GetOwnedCourseAsync(id);
        if (course == null) return NotFound();

        var model = new CourseFormViewModel
        {
            CourseId = course.CourseId,
            Title = course.Title,
            Description = course.Description,
            CategoryId = course.CategoryId,
            DifficultyLevel = course.DifficultyLevel,
            LearningObjectives = course.LearningObjectives,
            ExistingThumbnailPath = course.ThumbnailPath
        };
        await PopulateCategoriesAsync(model);
        return View("CourseForm", model);
    }

    [HttpPost]
    public async Task<IActionResult> EditCourse(CourseFormViewModel model)
    {
        var course = await GetOwnedCourseAsync(model.CourseId);
        if (course == null) return NotFound();

        await ValidateCourseFormAsync(model);

        string newThumbnail = null;
        if (ModelState.IsValid && model.Thumbnail != null && model.Thumbnail.Length > 0)
        {
            var saved = await _files.SaveAsync(model.Thumbnail, UploadKind.Image);
            if (!saved.Success) ModelState.AddModelError(nameof(model.Thumbnail), saved.Error);
            else newThumbnail = saved.StoredPath;
        }

        if (!ModelState.IsValid)
        {
            model.ExistingThumbnailPath = course.ThumbnailPath;
            await PopulateCategoriesAsync(model);
            return View("CourseForm", model);
        }

        course.Title = model.Title.Trim();
        course.Description = model.Description.Trim();
        course.CategoryId = model.CategoryId;
        course.DifficultyLevel = model.DifficultyLevel;
        course.LearningObjectives = NormalizeObjectives(model.LearningObjectives);
        if (newThumbnail != null)
        {
            _files.Delete(course.ThumbnailPath);
            course.ThumbnailPath = newThumbnail;
        }
        await Db.SaveChangesAsync();

        SetSuccess("Course details saved.");
        return RedirectToAction(nameof(Courses));
    }

    [HttpPost]
    public async Task<IActionResult> Publish(int id)
    {
        var (ok, message) = await _courses.RequestPublishAsync(id, UserId);
        if (ok) SetSuccess(message); else SetError(message);
        return RedirectToAction(nameof(Courses));
    }

    [HttpPost]
    public async Task<IActionResult> Unpublish(int id)
    {
        var (ok, message) = await _courses.UnpublishAsync(id, UserId);
        if (ok) SetSuccess(message); else SetError(message);
        return RedirectToAction(nameof(Courses));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteCourse(int id)
    {
        var (ok, message) = await _courses.DeleteAsync(id, UserId);
        if (ok) SetSuccess(message); else SetError(message);
        return RedirectToAction(nameof(Courses));
    }

    // ------------------------------------------------------ students/analytics
    public async Task<IActionResult> Enrollments(int id, string search, int page = 1)
    {
        var course = await GetOwnedCourseAsync(id);
        if (course == null) return NotFound();

        var query = Db.Enrollments.AsNoTracking().Where(e => e.CourseId == id);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e => e.Student.FullName.Contains(term) || e.Student.Email.Contains(term));
        }

        var students = await PaginatedList<StudentProgressItem>.CreateAsync(
            query.OrderByDescending(e => e.EnrollmentDate).Select(e => new StudentProgressItem
            {
                StudentId = e.StudentId,
                FullName = e.Student.FullName,
                Email = e.Student.Email,
                EnrollmentDate = e.EnrollmentDate,
                Progress = e.ProgressPercentage,
                IsCompleted = e.IsCompleted
            }), page, 15);

        ViewData["Search"] = search;
        return View(new InstructorEnrollmentsViewModel { Course = course, Students = students });
    }

    public async Task<IActionResult> Analytics(int id)
    {
        var course = await GetOwnedCourseAsync(id);
        if (course == null) return NotFound();
        return View(await _analytics.GetCourseAnalyticsAsync(course));
    }

    // ----------------------------------------------------------------- helpers
    private async Task PopulateCategoriesAsync(CourseFormViewModel model)
    {
        model.Categories = await Db.Categories.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new SelectListItem(c.Name, c.CategoryId.ToString())).ToListAsync();
    }

    private async Task ValidateCourseFormAsync(CourseFormViewModel model)
    {
        if (!await Db.Categories.AnyAsync(c => c.CategoryId == model.CategoryId))
            ModelState.AddModelError(nameof(model.CategoryId), "Please select a valid category.");
        if (!Enum.IsDefined(typeof(DifficultyLevel), model.DifficultyLevel))
            ModelState.AddModelError(nameof(model.DifficultyLevel), "Please select a valid difficulty level.");
    }

    private static string NormalizeObjectives(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return lines.Length == 0 ? null : string.Join("\n", lines);
    }
}
