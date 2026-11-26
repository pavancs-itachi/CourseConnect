using CourseConnect.Data;
using CourseConnect.Models;
using CourseConnect.Services;
using CourseConnect.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CourseConnect.Controllers;

[Authorize(Policy = AppPolicies.StudentOnly)]
public class StudentController : AppController
{
    private readonly IAnalyticsService _analytics;
    private readonly ApplicationDbContext _db;

    public StudentController(IAnalyticsService analytics, ApplicationDbContext db)
    {
        _analytics = analytics;
        _db = db;
    }

    public async Task<IActionResult> Dashboard()
    {
        var name = User.Identity?.Name;
        var user = await _db.Users.FindAsync(UserId);
        return View(await _analytics.GetStudentDashboardAsync(UserId, user?.FullName ?? name));
    }

    public async Task<IActionResult> MyCourses() =>
        View(await _analytics.GetEnrolledCoursesAsync(UserId));

    public async Task<IActionResult> Progress() =>
        View(await _analytics.GetEnrolledCoursesAsync(UserId));

    public async Task<IActionResult> Assignments() =>
        View(await _analytics.GetAssignmentStatusesAsync(UserId));

    public async Task<IActionResult> Grades() =>
        View(await _analytics.GetGradesAsync(UserId));

    public async Task<IActionResult> History() =>
        View(await _analytics.GetHistoryAsync(UserId));
}
