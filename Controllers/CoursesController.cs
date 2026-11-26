using CourseConnect.Data;
using CourseConnect.Models;
using CourseConnect.Services;
using CourseConnect.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Controllers;

public class CoursesController : AppController
{
    private const int PageSize = 9;
    private readonly ApplicationDbContext _db;
    private readonly IEnrollmentService _enrollments;

    public CoursesController(ApplicationDbContext db, IEnrollmentService enrollments)
    {
        _db = db;
        _enrollments = enrollments;
    }

    [AllowAnonymous]
    public async Task<IActionResult> Index(string search, int? categoryId, DifficultyLevel? difficulty, int page = 1)
    {
        var query = _db.Courses.AsNoTracking().Where(c => c.IsPublished);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c => c.Title.Contains(term) || c.Description.Contains(term));
        }
        if (categoryId.HasValue) query = query.Where(c => c.CategoryId == categoryId.Value);
        if (difficulty.HasValue) query = query.Where(c => c.DifficultyLevel == difficulty.Value);

        var vm = new CatalogViewModel
        {
            Search = search,
            CategoryId = categoryId,
            Difficulty = difficulty,
            Categories = await _db.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(),
            Courses = await PaginatedList<CourseCardItem>.CreateAsync(
                query.OrderByDescending(c => c.CreatedAt).ToCardItems(), page, PageSize)
        };
        return View(vm);
    }

    [AllowAnonymous]
    public async Task<IActionResult> Details(int id)
    {
        var course = await _db.Courses.AsNoTracking()
            .Include(c => c.Category)
            .Include(c => c.Instructor)
            .Include(c => c.Modules.OrderBy(m => m.DisplayOrder))
                .ThenInclude(m => m.Lessons.OrderBy(l => l.DisplayOrder))
            .FirstOrDefaultAsync(c => c.CourseId == id);

        if (course == null) return NotFound();

        var uid = UserId;
        var isOwnerOrAdmin = User.Identity?.IsAuthenticated == true &&
                             (User.IsInRole(AppRoles.Admin) || course.InstructorId == uid);

        // Unpublished courses are only visible to their owner and to administrators.
        if (!course.IsPublished && !isOwnerOrAdmin) return NotFound();

        var isStudent = User.IsInRole(AppRoles.Student);
        var isEnrolled = isStudent && await _enrollments.IsEnrolledAsync(uid, id);

        var vm = new CourseDetailsViewModel
        {
            Course = course,
            Modules = course.Modules.ToList(),
            Objectives = (course.LearningObjectives ?? string.Empty)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
            EnrollmentCount = await _db.Enrollments.CountAsync(e => e.CourseId == id),
            LessonCount = course.Modules.Sum(m => m.Lessons.Count),
            QuizCount = await _db.Quizzes.CountAsync(q => q.CourseId == id),
            AssignmentCount = await _db.Assignments.CountAsync(a => a.CourseId == id),
            IsEnrolled = isEnrolled,
            CanEnroll = course.IsPublished && isStudent && !isEnrolled,
            IsOwnerOrAdmin = isOwnerOrAdmin
        };
        return View(vm);
    }

    [HttpPost, Authorize(Policy = AppPolicies.StudentOnly)]
    public async Task<IActionResult> Enroll(int id)
    {
        var (success, message) = await _enrollments.EnrollAsync(UserId, id);
        if (success)
        {
            SetSuccess(message);
            return RedirectToAction("Course", "Learn", new { id });
        }
        SetError(message);
        return RedirectToAction(nameof(Details), new { id });
    }
}
