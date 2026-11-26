using CourseConnect.Data;
using CourseConnect.Models;
using CourseConnect.Services;
using CourseConnect.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Controllers;

public class AccountController : AppController
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ApplicationDbContext _db;
    private readonly ISettingsService _settings;
    private readonly IFileStorageService _files;
    private readonly ILogger<AccountController> _logger;

    public AccountController(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext db, ISettingsService settings, IFileStorageService files, ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _db = db;
        _settings = settings;
        _files = files;
        _logger = logger;
    }

    // ------------------------------------------------------------ register
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Register(string role = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction(nameof(Dashboard));
        if (!await _settings.GetBoolAsync(SettingKeys.AllowPublicRegistration, true))
        {
            SetError("Registration is currently closed.");
            return RedirectToAction(nameof(Login));
        }
        return View(new RegisterViewModel { Role = AppRoles.SelfRegistrable.Contains(role) ? role : AppRoles.Student });
    }

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!await _settings.GetBoolAsync(SettingKeys.AllowPublicRegistration, true))
        {
            SetError("Registration is currently closed.");
            return RedirectToAction(nameof(Login));
        }

        // Admin can never be chosen here. Only Student / Instructor are accepted.
        if (!AppRoles.SelfRegistrable.Contains(model.Role))
            ModelState.AddModelError(nameof(model.Role), "Please choose Student or Instructor.");

        if (!ModelState.IsValid) return View(model);

        var email = model.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = model.FullName.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                // Hide "UserName already taken" duplicate; the e-mail message is enough.
                if (error.Code == "DuplicateUserName") continue;
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
        }

        await _userManager.AddToRoleAsync(user, model.Role);
        _logger.LogInformation("New {Role} registered: {Email}", model.Role, email);

        await _signInManager.SignInAsync(user, isPersistent: false);
        SetSuccess($"Welcome to CourseConnect, {user.FullName}!");
        return RedirectToAction(nameof(Dashboard));
    }

    // --------------------------------------------------------------- login
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction(nameof(Dashboard));
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        var result = await _signInManager.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Your account is temporarily locked (too many failed attempts or an administrator suspension). Please try again later.");
            return View(model);
        }
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }
        if (!user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "This account has been deactivated. Please contact an administrator.");
            return View(model);
        }

        await _signInManager.SignInAsync(user, model.RememberMe);
        _logger.LogInformation("User {Email} signed in", user.Email);

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return LocalRedirect(model.ReturnUrl);
        return RedirectToAction(nameof(Dashboard));
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied() => View();

    /// <summary>Sends each role to its own dashboard.</summary>
    [HttpGet, Authorize]
    public IActionResult Dashboard()
    {
        if (User.IsInRole(AppRoles.Admin)) return RedirectToAction("Dashboard", "Admin");
        if (User.IsInRole(AppRoles.Instructor)) return RedirectToAction("Dashboard", "Instructor");
        if (User.IsInRole(AppRoles.Student)) return RedirectToAction("Dashboard", "Student");
        return RedirectToAction("Index", "Home");
    }

    // ------------------------------------------------------------- profile
    [HttpGet, Authorize]
    public async Task<IActionResult> Profile()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();
        return View(await BuildProfileAsync(user));
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();

        if (!ModelState.IsValid)
        {
            var rebuilt = await BuildProfileAsync(user);
            rebuilt.FullName = model.FullName;
            rebuilt.PhoneNumber = model.PhoneNumber;
            return View(rebuilt);
        }

        if (model.ProfileImage != null && model.ProfileImage.Length > 0)
        {
            var saved = await _files.SaveAsync(model.ProfileImage, UploadKind.Image);
            if (!saved.Success)
            {
                ModelState.AddModelError(nameof(model.ProfileImage), saved.Error);
                return View(await BuildProfileAsync(user));
            }
            _files.Delete(user.ProfileImagePath);
            user.ProfileImagePath = saved.StoredPath;
        }

        user.FullName = model.FullName.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim();

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(await BuildProfileAsync(user));
        }

        SetSuccess("Your profile was updated.");
        return RedirectToAction(nameof(Profile));
    }

    private async Task<ProfileViewModel> BuildProfileAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        return new ProfileViewModel
        {
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            ProfileImagePath = user.ProfileImagePath,
            Role = roles.FirstOrDefault()
        };
    }

    [HttpGet, Authorize]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost, Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();

        var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(model);
        }

        await _signInManager.RefreshSignInAsync(user);
        SetSuccess("Your password was changed.");
        return RedirectToAction(nameof(Profile));
    }

    // ------------------------------------------------------- notifications
    [HttpGet, Authorize]
    public async Task<IActionResult> Notifications(int page = 1)
    {
        var uid = UserId;
        var list = await PaginatedList<Notification>.CreateAsync(
            _db.Notifications.AsNoTracking().Where(n => n.UserId == uid).OrderByDescending(n => n.CreatedAt), page, 15);
        return View(list);
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> MarkNotificationsRead()
    {
        var uid = UserId;
        var unread = await _db.Notifications.Where(n => n.UserId == uid && !n.IsRead).ToListAsync();
        foreach (var n in unread) n.IsRead = true;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Notifications));
    }
}
