using CourseConnect.Data;
using CourseConnect.Models;
using CourseConnect.Services;
using CourseConnect.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Controllers;

/// <summary>Modules and lessons of the instructor's own courses.</summary>
public class InstructorContentController : InstructorBaseController
{
    private readonly IFileStorageService _files;
    private readonly ICourseService _courses;

    public InstructorContentController(ApplicationDbContext db, IFileStorageService files, ICourseService courses) : base(db)
    {
        _files = files;
        _courses = courses;
    }

    // Manage Modules and Lessons page
    public async Task<IActionResult> Index(int courseId)
    {
        var course = await GetOwnedCourseAsync(courseId);
        if (course == null) return NotFound();

        var modules = await Db.Modules.AsNoTracking()
            .Where(m => m.CourseId == courseId)
            .Include(m => m.Lessons.OrderBy(l => l.DisplayOrder))
            .OrderBy(m => m.DisplayOrder).ToListAsync();

        return View(new ContentManageViewModel
        {
            Course = course,
            Modules = modules,
            NewModule = new ModuleFormViewModel { CourseId = courseId, DisplayOrder = modules.Count + 1 }
        });
    }

    // ---------------------------------------------------------------- modules
    [HttpPost]
    public async Task<IActionResult> CreateModule(ModuleFormViewModel model)
    {
        var course = await GetOwnedCourseAsync(model.CourseId);
        if (course == null) return NotFound();

        if (!ModelState.IsValid)
        {
            SetError("Please fix the module form: " + string.Join(" ", ModelState.Values
                .SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
            return RedirectToAction(nameof(Index), new { courseId = model.CourseId });
        }

        Db.Modules.Add(new Module
        {
            CourseId = course.CourseId,
            Title = model.Title.Trim(),
            Description = model.Description?.Trim(),
            DisplayOrder = model.DisplayOrder
        });
        await Db.SaveChangesAsync();
        SetSuccess("Module added.");
        return RedirectToAction(nameof(Index), new { courseId = course.CourseId });
    }

    [HttpGet]
    public async Task<IActionResult> EditModule(int id)
    {
        var module = await GetOwnedModuleAsync(id);
        if (module == null) return NotFound();
        return View("ModuleForm", new ModuleFormViewModel
        {
            ModuleId = module.ModuleId,
            CourseId = module.CourseId,
            Title = module.Title,
            Description = module.Description,
            DisplayOrder = module.DisplayOrder
        });
    }

    [HttpPost]
    public async Task<IActionResult> EditModule(ModuleFormViewModel model)
    {
        var module = await GetOwnedModuleAsync(model.ModuleId);
        if (module == null) return NotFound();
        model.CourseId = module.CourseId;
        if (!ModelState.IsValid) return View("ModuleForm", model);

        module.Title = model.Title.Trim();
        module.Description = model.Description?.Trim();
        module.DisplayOrder = model.DisplayOrder;
        await Db.SaveChangesAsync();
        SetSuccess("Module updated.");
        return RedirectToAction(nameof(Index), new { courseId = module.CourseId });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteModule(int id)
    {
        var module = await GetOwnedModuleAsync(id);
        if (module == null) return NotFound();

        var courseId = module.CourseId;
        var resources = await Db.Lessons.Where(l => l.ModuleId == id && l.ResourcePathOrUrl != null)
            .Select(l => l.ResourcePathOrUrl).ToListAsync();

        Db.Modules.Remove(module);
        await Db.SaveChangesAsync();
        foreach (var r in resources.Where(r => !r.StartsWith("http", StringComparison.OrdinalIgnoreCase))) _files.Delete(r);

        await _courses.RecalculateProgressAsync(courseId);
        SetSuccess("Module and its lessons were deleted.");
        return RedirectToAction(nameof(Index), new { courseId });
    }

    // ---------------------------------------------------------------- lessons
    [HttpGet]
    public async Task<IActionResult> CreateLesson(int moduleId)
    {
        var module = await GetOwnedModuleAsync(moduleId);
        if (module == null) return NotFound();

        var count = await Db.Lessons.CountAsync(l => l.ModuleId == moduleId);
        return View("LessonForm", new LessonFormViewModel
        {
            ModuleId = moduleId,
            CourseId = module.CourseId,
            ModuleTitle = module.Title,
            DisplayOrder = count + 1
        });
    }

    [HttpPost]
    public async Task<IActionResult> CreateLesson(LessonFormViewModel model)
    {
        var module = await GetOwnedModuleAsync(model.ModuleId);
        if (module == null) return NotFound();
        model.CourseId = module.CourseId;
        model.ModuleTitle = module.Title;
        model.LessonId = 0;

        ValidateLessonRules(model, existingResource: null);

        string resource = null;
        if (ModelState.IsValid) resource = await ResolveResourceAsync(model, null);

        if (!ModelState.IsValid) return View("LessonForm", model);

        Db.Lessons.Add(new Lesson
        {
            ModuleId = model.ModuleId,
            Title = model.Title.Trim(),
            ContentType = model.ContentType,
            Content = string.IsNullOrWhiteSpace(model.Content) ? null : model.Content,
            ResourcePathOrUrl = resource,
            DisplayOrder = model.DisplayOrder
        });
        await Db.SaveChangesAsync();
        await _courses.RecalculateProgressAsync(module.CourseId);

        SetSuccess("Lesson added.");
        return RedirectToAction(nameof(Index), new { courseId = module.CourseId });
    }

    [HttpGet]
    public async Task<IActionResult> EditLesson(int id)
    {
        var lesson = await GetOwnedLessonAsync(id);
        if (lesson == null) return NotFound();

        return View("LessonForm", new LessonFormViewModel
        {
            LessonId = lesson.LessonId,
            ModuleId = lesson.ModuleId,
            CourseId = lesson.Module.CourseId,
            ModuleTitle = lesson.Module.Title,
            Title = lesson.Title,
            ContentType = lesson.ContentType,
            Content = lesson.Content,
            ResourceUrl = VideoEmbed.IsSafeHttpUrl(lesson.ResourcePathOrUrl) ? lesson.ResourcePathOrUrl : null,
            ExistingResource = lesson.ResourcePathOrUrl,
            DisplayOrder = lesson.DisplayOrder
        });
    }

    [HttpPost]
    public async Task<IActionResult> EditLesson(LessonFormViewModel model)
    {
        var lesson = await GetOwnedLessonAsync(model.LessonId);
        if (lesson == null) return NotFound();

        // Never trust posted ids/paths: take them from the database record.
        model.ModuleId = lesson.ModuleId;
        model.CourseId = lesson.Module.CourseId;
        model.ModuleTitle = lesson.Module.Title;
        model.ExistingResource = lesson.ResourcePathOrUrl;

        ValidateLessonRules(model, lesson.ResourcePathOrUrl);

        string resource = null;
        if (ModelState.IsValid) resource = await ResolveResourceAsync(model, lesson.ResourcePathOrUrl);

        if (!ModelState.IsValid) return View("LessonForm", model);

        lesson.Title = model.Title.Trim();
        lesson.ContentType = model.ContentType;
        lesson.Content = string.IsNullOrWhiteSpace(model.Content) ? null : model.Content;
        lesson.ResourcePathOrUrl = resource;
        lesson.DisplayOrder = model.DisplayOrder;
        await Db.SaveChangesAsync();

        SetSuccess("Lesson updated.");
        return RedirectToAction(nameof(Index), new { courseId = lesson.Module.CourseId });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteLesson(int id)
    {
        var lesson = await GetOwnedLessonAsync(id);
        if (lesson == null) return NotFound();

        var courseId = lesson.Module.CourseId;
        var resource = lesson.ResourcePathOrUrl;
        Db.Lessons.Remove(lesson);
        await Db.SaveChangesAsync();

        if (!string.IsNullOrEmpty(resource) && !resource.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            _files.Delete(resource);

        await _courses.RecalculateProgressAsync(courseId);
        SetSuccess("Lesson deleted.");
        return RedirectToAction(nameof(Index), new { courseId });
    }

    // ---------------------------------------------------------------- helpers
    private Task<Module> GetOwnedModuleAsync(int moduleId)
    {
        var uid = UserId;
        return Db.Modules.Include(m => m.Course)
            .FirstOrDefaultAsync(m => m.ModuleId == moduleId && m.Course.InstructorId == uid);
    }

    private Task<Lesson> GetOwnedLessonAsync(int lessonId)
    {
        var uid = UserId;
        return Db.Lessons.Include(l => l.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(l => l.LessonId == lessonId && l.Module.Course.InstructorId == uid);
    }

    private void ValidateLessonRules(LessonFormViewModel model, string existingResource)
    {
        if (!Enum.IsDefined(typeof(LessonContentType), model.ContentType))
        {
            ModelState.AddModelError(nameof(model.ContentType), "Invalid content type.");
            return;
        }

        var hasUrl = !string.IsNullOrWhiteSpace(model.ResourceUrl);
        var hasFile = model.MaterialFile != null && model.MaterialFile.Length > 0;

        switch (model.ContentType)
        {
            case LessonContentType.Text:
                if (string.IsNullOrWhiteSpace(model.Content))
                    ModelState.AddModelError(nameof(model.Content), "Lesson text is required for a text lesson.");
                break;

            case LessonContentType.Video:
                if (!hasUrl || !VideoEmbed.IsSafeHttpUrl(model.ResourceUrl.Trim()))
                    ModelState.AddModelError(nameof(model.ResourceUrl), "Enter a valid video URL starting with http:// or https://.");
                break;

            case LessonContentType.Pdf:
            case LessonContentType.File:
                if (hasUrl && !VideoEmbed.IsSafeHttpUrl(model.ResourceUrl.Trim()))
                    ModelState.AddModelError(nameof(model.ResourceUrl), "The link must start with http:// or https://.");
                if (!hasUrl && !hasFile && string.IsNullOrWhiteSpace(existingResource))
                    ModelState.AddModelError(nameof(model.MaterialFile), "Upload a study material file or provide a link.");
                break;
        }
    }

    /// <summary>Works out the final ResourcePathOrUrl, saving an upload when needed and cleaning up replaced files.</summary>
    private async Task<string> ResolveResourceAsync(LessonFormViewModel model, string existingResource)
    {
        var existingIsPrivateFile = !string.IsNullOrEmpty(existingResource) &&
                                    !existingResource.StartsWith("http", StringComparison.OrdinalIgnoreCase);
        string result = null;

        switch (model.ContentType)
        {
            case LessonContentType.Video:
                result = model.ResourceUrl.Trim();
                break;

            case LessonContentType.Pdf:
            case LessonContentType.File:
                if (model.MaterialFile != null && model.MaterialFile.Length > 0)
                {
                    var saved = await _files.SaveAsync(model.MaterialFile, UploadKind.LessonMaterial);
                    if (!saved.Success)
                    {
                        ModelState.AddModelError(nameof(model.MaterialFile), saved.Error);
                        return null;
                    }
                    result = saved.StoredPath;
                }
                else if (!string.IsNullOrWhiteSpace(model.ResourceUrl))
                {
                    result = model.ResourceUrl.Trim();
                }
                else
                {
                    result = existingResource; // keep what is already there
                }
                break;
        }

        if (existingIsPrivateFile && result != existingResource) _files.Delete(existingResource);
        return result;
    }
}
