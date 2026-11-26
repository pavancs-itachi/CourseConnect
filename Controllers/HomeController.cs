using System.Diagnostics;
using CourseConnect.Data;
using CourseConnect.Models;
using CourseConnect.Services;
using CourseConnect.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Controllers;

public class HomeController : AppController
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<HomeController> _logger;

    public HomeController(ApplicationDbContext db, ILogger<HomeController> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var featured = await _db.Courses.AsNoTracking()
            .Where(c => c.IsPublished)
            .OrderByDescending(c => c.Enrollments.Count())
            .ThenByDescending(c => c.CreatedAt)
            .Take(6)
            .ToCardItems()
            .ToListAsync();

        var categories = await _db.Categories.AsNoTracking()
            .Select(c => new CategoryTile
            {
                CategoryId = c.CategoryId,
                Name = c.Name,
                Description = c.Description,
                CourseCount = c.Courses.Count(x => x.IsPublished)
            })
            .OrderByDescending(c => c.CourseCount).ThenBy(c => c.Name)
            .Take(6).ToListAsync();

        async Task<int> CountRole(string role) =>
            await (from ur in _db.UserRoles join r in _db.Roles on ur.RoleId equals r.Id where r.Name == role select ur.UserId).CountAsync();

        var vm = new HomeViewModel
        {
            FeaturedCourses = featured,
            Categories = categories,
            TotalStudents = await CountRole(AppRoles.Student),
            TotalInstructors = await CountRole(AppRoles.Instructor),
            TotalCourses = await _db.Courses.CountAsync(c => c.IsPublished)
        };
        return View(vm);
    }

    public IActionResult About() => View();

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        var feature = HttpContext.Features.Get<IExceptionHandlerFeature>();
        if (feature?.Error != null)
            _logger.LogError(feature.Error, "Unhandled exception for {Path}", feature.Path);

        Response.StatusCode = 500;
        return View(new ErrorViewModel
        {
            Code = 500,
            Title = "Something went wrong",
            Message = "An unexpected error occurred. Our team has been notified. Please try again in a moment.",
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        });
    }

    [AllowAnonymous]
    public IActionResult HttpStatus(int code)
    {
        var (title, message) = code switch
        {
            400 => ("Bad request", "The request could not be understood."),
            401 => ("Sign in required", "Please sign in to continue."),
            403 => ("Access denied", "You do not have permission to view this page."),
            404 => ("Page not found", "The page you are looking for does not exist or has been moved."),
            _ => ("Unexpected error", "Something went wrong while processing your request.")
        };
        Response.StatusCode = code;
        return View("Error", new ErrorViewModel { Code = code, Title = title, Message = message, RequestId = HttpContext.TraceIdentifier });
    }
}
