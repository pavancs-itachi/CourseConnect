using CourseConnect.Data;
using CourseConnect.Models;
using CourseConnect.Services;
using CourseConnect.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Controllers;

[Authorize(Policy = AppPolicies.AdminOnly)]
public class AdminController : AppController
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAnalyticsService _analytics;
    private readonly ISettingsService _settings;
    private readonly ICourseService _courses;
    private readonly INotificationService _notifications;
    private readonly ILogger<AdminController> _logger;

    public AdminController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IAnalyticsService analytics,
        ISettingsService settings, ICourseService courses, INotificationService notifications, ILogger<AdminController> logger)
    {
        _db = db;
        _userManager = userManager;
        _analytics = analytics;
        _settings = settings;
        _courses = courses;
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<IActionResult> Dashboard() => View(await _analytics.GetAdminDashboardAsync());

    public async Task<IActionResult> Reports() => View(await _analytics.GetReportsAsync());

    // =================================================================== USERS
    public async Task<IActionResult> Users(string search, string role, string status, int page = 1)
    {
        var query = _db.Users.AsNoTracking().Select(u => new UserRow
        {
            Id = u.Id,
            FullName = u.FullName,
            Email = u.Email,
            IsActive = u.IsActive,
            CreatedAt = u.CreatedAt,
            LockoutEnd = u.LockoutEnd,
            Role = (from ur in _db.UserRoles
                    join r in _db.Roles on ur.RoleId equals r.Id
                    where ur.UserId == u.Id
                    select r.Name).FirstOrDefault()
        });

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u => u.FullName.Contains(term) || u.Email.Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(role) && AppRoles.All.Contains(role)) query = query.Where(u => u.Role == role);
        if (status == "active") query = query.Where(u => u.IsActive);
        if (status == "inactive") query = query.Where(u => !u.IsActive);

        var users = await PaginatedList<UserRow>.CreateAsync(query.OrderByDescending(u => u.CreatedAt), page, 12);
        var me = UserId;
        foreach (var u in users) u.IsSelf = u.Id == me;

        return View(new UsersViewModel { Users = users, Search = search, Role = role, Status = status });
    }

    [HttpPost]
    public async Task<IActionResult> SetActive(string id, bool active)
    {
        var user = await GetManageableUserAsync(id);
        if (user == null) return RedirectToAction(nameof(Users));

        user.IsActive = active;
        await _userManager.UpdateAsync(user);
        await _userManager.UpdateSecurityStampAsync(user);
        _logger.LogInformation("Admin {Admin} set {User} active={Active}", UserId, user.Email, active);
        SetSuccess($"{user.FullName} was {(active ? "activated" : "deactivated")}.");
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    public async Task<IActionResult> Suspend(string id, int days)
    {
        var user = await GetManageableUserAsync(id);
        if (user == null) return RedirectToAction(nameof(Users));
        if (days < 1 || days > 365)
        {
            SetError("Suspension length must be between 1 and 365 days.");
            return RedirectToAction(nameof(Users));
        }

        await _userManager.SetLockoutEnabledAsync(user, true);
        await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddDays(days));
        _logger.LogInformation("Admin {Admin} suspended {User} for {Days} days", UserId, user.Email, days);
        SetSuccess($"{user.FullName} is suspended for {days} day(s).");
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    public async Task<IActionResult> Unsuspend(string id)
    {
        var user = await GetManageableUserAsync(id);
        if (user == null) return RedirectToAction(nameof(Users));

        await _userManager.SetLockoutEndDateAsync(user, null);
        await _userManager.ResetAccessFailedCountAsync(user);
        SetSuccess($"{user.FullName}'s suspension was lifted.");
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    public async Task<IActionResult> ChangeRole(string id, string role)
    {
        // Only Student <-> Instructor can be assigned here. Admin accounts are provisioned through configuration.
        if (!AppRoles.SelfRegistrable.Contains(role))
        {
            SetError("That role cannot be assigned from this page.");
            return RedirectToAction(nameof(Users));
        }

        var user = await GetManageableUserAsync(id);
        if (user == null) return RedirectToAction(nameof(Users));

        var current = (await _userManager.GetRolesAsync(user)).ToList();
        if (current.Contains(role))
        {
            SetError($"{user.FullName} already has the {role} role.");
            return RedirectToAction(nameof(Users));
        }

        if (current.Contains(AppRoles.Instructor) && await _db.Courses.AnyAsync(c => c.InstructorId == user.Id))
        {
            SetError("This instructor still owns courses. Delete or reassign them before changing the role.");
            return RedirectToAction(nameof(Users));
        }

        if (current.Any()) await _userManager.RemoveFromRolesAsync(user, current);
        await _userManager.AddToRoleAsync(user, role);
        await _userManager.UpdateSecurityStampAsync(user);
        _logger.LogInformation("Admin {Admin} changed role of {User} to {Role}", UserId, user.Email, role);
        SetSuccess($"{user.FullName} is now a {role}.");
        return RedirectToAction(nameof(Users));
    }

    /// <summary>Loads a user the admin may manage: not themselves and not another administrator.</summary>
    private async Task<ApplicationUser> GetManageableUserAsync(string id)
    {
        if (string.IsNullOrEmpty(id)) { SetError("User not found."); return null; }
        if (id == UserId) { SetError("You cannot change your own account here."); return null; }

        var user = await _userManager.FindByIdAsync(id);
        if (user == null) { SetError("User not found."); return null; }
        if (await _userManager.IsInRoleAsync(user, AppRoles.Admin))
        {
            SetError("Administrator accounts cannot be modified from this page.");
            return null;
        }
        return user;
    }

    // ================================================================= COURSES
    public async Task<IActionResult> Courses(string search, string status, int page = 1)
    {
        var query = _db.Courses.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c => c.Title.Contains(term) || c.Instructor.FullName.Contains(term));
        }
        if (Enum.TryParse<CourseStatus>(status, out var st)) query = query.Where(c => c.Status == st);

        var courses = await PaginatedList<AdminCourseRow>.CreateAsync(
            query.OrderByDescending(c => c.CreatedAt).Select(ToRow), page, 12);
        return View(new AdminCoursesViewModel { Courses = courses, Search = search, Status = status });
    }

    public async Task<IActionResult> CourseApproval(int page = 1)
    {
        var query = _db.Courses.AsNoTracking()
            .Where(c => c.Status == CourseStatus.PendingApproval || c.Status == CourseStatus.Rejected)
            .OrderBy(c => c.Status).ThenBy(c => c.CreatedAt)
            .Select(ToRow);
        var vm = new AdminCoursesViewModel
        {
            Courses = await PaginatedList<AdminCourseRow>.CreateAsync(query, page, 10),
            ModerationEnabled = await _settings.GetBoolAsync(SettingKeys.RequireCourseApproval, false)
        };
        return View(vm);
    }

    private static readonly System.Linq.Expressions.Expression<Func<Course, AdminCourseRow>> ToRow = c => new AdminCourseRow
    {
        CourseId = c.CourseId,
        Title = c.Title,
        InstructorName = c.Instructor.FullName,
        CategoryName = c.Category.Name,
        Status = c.Status,
        IsPublished = c.IsPublished,
        Enrollments = c.Enrollments.Count(),
        LessonCount = c.Modules.SelectMany(m => m.Lessons).Count(),
        ModerationNote = c.ModerationNote,
        CreatedAt = c.CreatedAt
    };

    [HttpPost]
    public async Task<IActionResult> Approve(int id, string returnTo)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.CourseId == id);
        if (course == null) return NotFound();
        if (course.Status != CourseStatus.PendingApproval)
        {
            SetError("Only courses waiting for approval can be approved.");
            return RedirectBack(returnTo);
        }

        course.Status = CourseStatus.Approved;
        course.IsPublished = true;
        course.ModerationNote = null;
        await _db.SaveChangesAsync();
        await _notifications.NotifyAsync(course.InstructorId, $"Your course \"{course.Title}\" was approved and is now published.");
        SetSuccess($"\"{course.Title}\" approved and published.");
        return RedirectBack(returnTo);
    }

    [HttpPost]
    public async Task<IActionResult> Reject(int id, string note, string returnTo)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.CourseId == id);
        if (course == null) return NotFound();
        if (string.IsNullOrWhiteSpace(note) || note.Length > 500)
        {
            SetError("Please give a short reason (up to 500 characters) when rejecting a course.");
            return RedirectBack(returnTo);
        }

        course.Status = CourseStatus.Rejected;
        course.IsPublished = false;
        course.ModerationNote = note.Trim();
        await _db.SaveChangesAsync();
        await _notifications.NotifyAsync(course.InstructorId, $"Your course \"{course.Title}\" was rejected: {course.ModerationNote}");
        SetSuccess($"\"{course.Title}\" was rejected.");
        return RedirectBack(returnTo);
    }

    [HttpPost]
    public async Task<IActionResult> Publish(int id)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.CourseId == id);
        if (course == null) return NotFound();
        if (!await _db.Lessons.AnyAsync(l => l.Module.CourseId == id))
        {
            SetError("A course needs at least one lesson before it can be published.");
            return RedirectToAction(nameof(Courses));
        }

        course.Status = CourseStatus.Approved;
        course.IsPublished = true;
        course.ModerationNote = null;
        await _db.SaveChangesAsync();
        await _notifications.NotifyAsync(course.InstructorId, $"Your course \"{course.Title}\" was published by an administrator.");
        SetSuccess($"\"{course.Title}\" is now published.");
        return RedirectToAction(nameof(Courses));
    }

    [HttpPost]
    public async Task<IActionResult> Unpublish(int id)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.CourseId == id);
        if (course == null) return NotFound();

        course.IsPublished = false;
        course.Status = CourseStatus.Draft;
        await _db.SaveChangesAsync();
        await _notifications.NotifyAsync(course.InstructorId, $"Your course \"{course.Title}\" was unpublished by an administrator.");
        SetSuccess($"\"{course.Title}\" was unpublished.");
        return RedirectToAction(nameof(Courses));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteCourse(int id)
    {
        var (ok, message) = await _courses.DeleteAsync(id, ownerId: null);
        if (ok) SetSuccess(message); else SetError(message);
        return RedirectToAction(nameof(Courses));
    }

    private IActionResult RedirectBack(string returnTo) =>
        returnTo == "courses" ? RedirectToAction(nameof(Courses)) : RedirectToAction(nameof(CourseApproval));

    // =============================================================== CATEGORIES
    public async Task<IActionResult> Categories() => View(await BuildCategoriesAsync(new CategoryFormViewModel()));

    [HttpPost]
    public async Task<IActionResult> CreateCategory(CategoryFormViewModel model)
    {
        var name = model.Name?.Trim();
        if (!string.IsNullOrEmpty(name) && await _db.Categories.AnyAsync(c => c.Name == name))
            ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");

        if (!ModelState.IsValid) return View("Categories", await BuildCategoriesAsync(model));

        _db.Categories.Add(new Category { Name = name, Description = model.Description?.Trim() });
        await _db.SaveChangesAsync();
        SetSuccess("Category created.");
        return RedirectToAction(nameof(Categories));
    }

    [HttpGet]
    public async Task<IActionResult> EditCategory(int id)
    {
        var c = await _db.Categories.AsNoTracking().FirstOrDefaultAsync(x => x.CategoryId == id);
        if (c == null) return NotFound();
        return View("CategoryEdit", new CategoryFormViewModel { CategoryId = c.CategoryId, Name = c.Name, Description = c.Description });
    }

    [HttpPost]
    public async Task<IActionResult> EditCategory(CategoryFormViewModel model)
    {
        var c = await _db.Categories.FirstOrDefaultAsync(x => x.CategoryId == model.CategoryId);
        if (c == null) return NotFound();

        var name = model.Name?.Trim();
        if (!string.IsNullOrEmpty(name) && await _db.Categories.AnyAsync(x => x.Name == name && x.CategoryId != c.CategoryId))
            ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");
        if (!ModelState.IsValid) return View("CategoryEdit", model);

        c.Name = name;
        c.Description = model.Description?.Trim();
        await _db.SaveChangesAsync();
        SetSuccess("Category updated.");
        return RedirectToAction(nameof(Categories));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var c = await _db.Categories.FirstOrDefaultAsync(x => x.CategoryId == id);
        if (c == null) return NotFound();
        if (await _db.Courses.AnyAsync(x => x.CategoryId == id))
        {
            SetError("This category still has courses. Move or delete them first.");
            return RedirectToAction(nameof(Categories));
        }
        _db.Categories.Remove(c);
        await _db.SaveChangesAsync();
        SetSuccess("Category deleted.");
        return RedirectToAction(nameof(Categories));
    }

    private async Task<CategoriesViewModel> BuildCategoriesAsync(CategoryFormViewModel form) => new()
    {
        Form = form,
        Categories = await _db.Categories.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new CategoryRow { CategoryId = c.CategoryId, Name = c.Name, Description = c.Description, CourseCount = c.Courses.Count() })
            .ToListAsync()
    };

    // ================================================================ SETTINGS
    [HttpGet]
    public async Task<IActionResult> Settings() => View(new SettingsViewModel
    {
        RequireCourseApproval = await _settings.GetBoolAsync(SettingKeys.RequireCourseApproval, false),
        AllowPublicRegistration = await _settings.GetBoolAsync(SettingKeys.AllowPublicRegistration, true)
    });

    [HttpPost]
    public async Task<IActionResult> Settings(SettingsViewModel model)
    {
        await _settings.SetBoolAsync(SettingKeys.RequireCourseApproval, model.RequireCourseApproval);
        await _settings.SetBoolAsync(SettingKeys.AllowPublicRegistration, model.AllowPublicRegistration);
        SetSuccess("Platform settings saved.");
        return RedirectToAction(nameof(Settings));
    }
}
