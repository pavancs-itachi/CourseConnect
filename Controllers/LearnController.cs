using CourseConnect.Data;
using CourseConnect.Models;
using CourseConnect.Services;
using CourseConnect.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Controllers;

/// <summary>Everything an enrolled student does inside a course: lessons, quizzes and assignments.</summary>
[Authorize(Policy = AppPolicies.StudentOnly)]
public class LearnController : AppController
{
    private readonly ApplicationDbContext _db;
    private readonly IProgressService _progress;
    private readonly IQuizService _quizzes;
    private readonly IAnalyticsService _analytics;
    private readonly IFileStorageService _files;
    private readonly INotificationService _notifications;
    private readonly ILogger<LearnController> _logger;

    public LearnController(ApplicationDbContext db, IProgressService progress, IQuizService quizzes,
        IAnalyticsService analytics, IFileStorageService files, INotificationService notifications,
        ILogger<LearnController> logger)
    {
        _db = db;
        _progress = progress;
        _quizzes = quizzes;
        _analytics = analytics;
        _files = files;
        _notifications = notifications;
        _logger = logger;
    }

    // ----------------------------------------------------------- course page
    public async Task<IActionResult> Course(int id)
    {
        var uid = UserId;
        var enrollment = await _db.Enrollments.AsNoTracking()
            .Include(e => e.Course).ThenInclude(c => c.Instructor)
            .Include(e => e.Course).ThenInclude(c => c.Category)
            .FirstOrDefaultAsync(e => e.StudentId == uid && e.CourseId == id && e.Course.IsPublished);

        if (enrollment == null)
        {
            SetError("You need to enroll in this course first.");
            return RedirectToAction("Details", "Courses", new { id });
        }

        var modules = await _db.Modules.AsNoTracking()
            .Where(m => m.CourseId == id)
            .Include(m => m.Lessons.OrderBy(l => l.DisplayOrder))
            .OrderBy(m => m.DisplayOrder).ToListAsync();

        var completed = await _db.LessonProgresses.AsNoTracking()
            .Where(p => p.StudentId == uid && p.IsCompleted && p.Lesson.Module.CourseId == id)
            .Select(p => p.LessonId).ToListAsync();

        var quizzes = await _db.Quizzes.AsNoTracking()
            .Where(q => q.CourseId == id)
            .Select(q => new QuizListItem
            {
                QuizId = q.QuizId,
                Title = q.Title,
                Description = q.Description,
                TotalMarks = q.TotalMarks,
                PassingMarks = q.PassingMarks,
                MaximumAttempts = q.MaximumAttempts,
                AttemptsUsed = q.Attempts.Count(a => a.StudentId == uid),
                BestScore = q.Attempts.Where(a => a.StudentId == uid).Max(a => (int?)a.Score),
                Passed = q.Attempts.Any(a => a.StudentId == uid && a.IsPassed),
                Ready = q.Questions.Any() && q.PassingMarks <= q.TotalMarks
            }).ToListAsync();

        return View(new LearnCourseViewModel
        {
            Course = enrollment.Course,
            Enrollment = enrollment,
            Modules = modules,
            CompletedLessonIds = completed.ToHashSet(),
            Quizzes = quizzes,
            Assignments = await _analytics.GetAssignmentStatusesAsync(uid, id)
        });
    }

    // ---------------------------------------------------------------- lessons
    public async Task<IActionResult> Lesson(int id)
    {
        var uid = UserId;
        var lesson = await _db.Lessons.AsNoTracking()
            .Include(l => l.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(l => l.LessonId == id);
        if (lesson == null) return NotFound();

        var courseId = lesson.Module.CourseId;
        var enrollment = await _db.Enrollments.AsNoTracking()
            .FirstOrDefaultAsync(e => e.StudentId == uid && e.CourseId == courseId);
        if (enrollment == null || !lesson.Module.Course.IsPublished)
        {
            SetError("You need to enroll in this course first.");
            return RedirectToAction("Details", "Courses", new { id = courseId });
        }

        var ordered = await _db.Lessons.AsNoTracking()
            .Where(l => l.Module.CourseId == courseId)
            .OrderBy(l => l.Module.DisplayOrder).ThenBy(l => l.DisplayOrder).ThenBy(l => l.LessonId)
            .Select(l => new Lesson { LessonId = l.LessonId, Title = l.Title })
            .ToListAsync();
        var index = ordered.FindIndex(l => l.LessonId == id);

        var isCompleted = await _db.LessonProgresses
            .AnyAsync(p => p.StudentId == uid && p.LessonId == id && p.IsCompleted);

        var url = lesson.ResourcePathOrUrl;
        return View(new LessonViewModel
        {
            Lesson = lesson,
            Course = lesson.Module.Course,
            IsCompleted = isCompleted,
            Previous = index > 0 ? ordered[index - 1] : null,
            Next = index >= 0 && index < ordered.Count - 1 ? ordered[index + 1] : null,
            EmbedUrl = lesson.ContentType == LessonContentType.Video ? VideoEmbed.ToEmbedUrl(url) : null,
            IsExternalResource = VideoEmbed.IsSafeHttpUrl(url),
            CourseProgress = enrollment.ProgressPercentage
        });
    }

    [HttpPost]
    public async Task<IActionResult> SetLessonCompletion(int id, bool completed, int? nextLessonId)
    {
        var (success, courseId, progress) = await _progress.SetLessonCompletionAsync(UserId, id, completed);
        if (!success)
        {
            SetError("Could not update your progress for this lesson.");
            return RedirectToAction("Index", "Courses");
        }

        SetSuccess(completed ? $"Lesson marked as completed. Course progress: {progress:0.#}%." : "Lesson marked as not completed.");

        if (completed && nextLessonId.HasValue)
        {
            // Make sure the "next" lesson really belongs to the same course before redirecting to it.
            var valid = await _db.Lessons.AnyAsync(l => l.LessonId == nextLessonId.Value && l.Module.CourseId == courseId);
            if (valid) return RedirectToAction(nameof(Lesson), new { id = nextLessonId.Value });
        }
        return RedirectToAction(nameof(Lesson), new { id });
    }

    // ----------------------------------------------------------------- quizzes
    public async Task<IActionResult> Quiz(int id)
    {
        var (quiz, used, error) = await _quizzes.GetForTakingAsync(id, UserId);
        if (error != null)
        {
            SetError(error);
            var courseId = await _db.Quizzes.Where(q => q.QuizId == id).Select(q => (int?)q.CourseId).FirstOrDefaultAsync();
            return courseId.HasValue
                ? RedirectToAction(nameof(Course), new { id = courseId.Value })
                : RedirectToAction("MyCourses", "Student");
        }

        // Only what the student needs: no CorrectOption is ever sent to the browser.
        return View(new QuizTakeViewModel
        {
            QuizId = quiz.QuizId,
            CourseId = quiz.CourseId,
            Title = quiz.Title,
            Description = quiz.Description,
            TotalMarks = quiz.TotalMarks,
            PassingMarks = quiz.PassingMarks,
            MaximumAttempts = quiz.MaximumAttempts,
            AttemptsUsed = used,
            Questions = quiz.Questions.OrderBy(q => q.QuestionId).Select(q => new QuizQuestionItem
            {
                QuestionId = q.QuestionId,
                Text = q.QuestionText,
                OptionA = q.OptionA,
                OptionB = q.OptionB,
                OptionC = q.OptionC,
                OptionD = q.OptionD,
                Marks = q.Marks
            }).ToList()
        });
    }

    [HttpPost]
    public async Task<IActionResult> SubmitQuiz(int id)
    {
        // Answers arrive as form fields named q_<questionId> = A|B|C|D. Nothing else is trusted.
        var answers = new Dictionary<int, string>();
        foreach (var key in Request.Form.Keys)
        {
            if (key.StartsWith("q_") && int.TryParse(key.AsSpan(2), out var questionId))
                answers[questionId] = Request.Form[key].ToString();
        }

        var (success, error, attemptId) = await _quizzes.SubmitAsync(id, UserId, answers);
        if (!success)
        {
            SetError(error);
            return RedirectToAction("MyCourses", "Student");
        }
        return RedirectToAction(nameof(QuizResult), new { id = attemptId });
    }

    public async Task<IActionResult> QuizResult(int id)
    {
        var uid = UserId;
        var attempt = await _db.QuizAttempts.AsNoTracking()
            .Include(a => a.Quiz).ThenInclude(q => q.Course)
            .FirstOrDefaultAsync(a => a.AttemptId == id && a.StudentId == uid);
        if (attempt == null) return NotFound();

        var used = await _db.QuizAttempts.CountAsync(a => a.QuizId == attempt.QuizId && a.StudentId == uid);
        return View(new QuizResultViewModel
        {
            Attempt = attempt,
            Quiz = attempt.Quiz,
            AttemptsUsed = used,
            Percentage = attempt.TotalMarksAtAttempt == 0 ? 0 : Math.Round(attempt.Score * 100m / attempt.TotalMarksAtAttempt, 1)
        });
    }

    // ------------------------------------------------------------- assignments
    public async Task<IActionResult> Assignment(int id)
    {
        var vm = await BuildSubmitViewModelAsync(id);
        if (vm == null) return NotFound();
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> SubmitAssignment(AssignmentSubmitViewModel model)
    {
        var uid = UserId;
        var assignment = await _db.Assignments.Include(a => a.Course)
            .FirstOrDefaultAsync(a => a.AssignmentId == model.AssignmentId);
        if (assignment == null || !assignment.Course.IsPublished) return NotFound();

        var enrolled = await _db.Enrollments.AnyAsync(e => e.StudentId == uid && e.CourseId == assignment.CourseId);
        if (!enrolled)
        {
            SetError("You must be enrolled in this course to submit assignments.");
            return RedirectToAction("Details", "Courses", new { id = assignment.CourseId });
        }

        var existing = await _db.AssignmentSubmissions
            .FirstOrDefaultAsync(s => s.AssignmentId == assignment.AssignmentId && s.StudentId == uid);

        if (existing?.MarksAwarded != null)
        {
            SetError("This submission has already been graded and can no longer be changed.");
            return RedirectToAction(nameof(Assignment), new { id = assignment.AssignmentId });
        }

        var hasText = !string.IsNullOrWhiteSpace(model.SubmissionText);
        var hasFile = model.Attachment != null && model.Attachment.Length > 0;
        if (!hasText && !hasFile && string.IsNullOrEmpty(existing?.AttachmentPath))
            ModelState.AddModelError(nameof(model.SubmissionText), "Write your answer or attach a file.");

        string newPath = null;
        if (ModelState.IsValid && hasFile)
        {
            var saved = await _files.SaveAsync(model.Attachment, UploadKind.Submission);
            if (!saved.Success) ModelState.AddModelError(nameof(model.Attachment), saved.Error);
            else newPath = saved.StoredPath;
        }

        if (!ModelState.IsValid)
        {
            var vm = await BuildSubmitViewModelAsync(assignment.AssignmentId);
            vm.SubmissionText = model.SubmissionText;
            return View("Assignment", vm);
        }

        var now = DateTime.UtcNow;
        if (existing == null)
        {
            existing = new AssignmentSubmission { AssignmentId = assignment.AssignmentId, StudentId = uid };
            _db.AssignmentSubmissions.Add(existing);
        }

        existing.SubmissionText = hasText ? model.SubmissionText.Trim() : null;
        if (newPath != null)
        {
            _files.Delete(existing.AttachmentPath);
            existing.AttachmentPath = newPath;
        }
        existing.SubmittedAt = now;
        existing.IsLate = now > assignment.DueDate;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Submission conflict for assignment {Assignment} by {Student}", assignment.AssignmentId, uid);
            SetError("We could not save your submission. Please try again.");
            return RedirectToAction(nameof(Assignment), new { id = assignment.AssignmentId });
        }

        var student = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == uid);
        await _notifications.NotifyAsync(assignment.Course.InstructorId,
            $"{student?.FullName} submitted \"{assignment.Title}\"{(existing.IsLate ? " (late)" : string.Empty)}.");

        SetSuccess(existing.IsLate ? "Submission saved. It was recorded as late." : "Your assignment was submitted.");
        return RedirectToAction(nameof(Assignment), new { id = assignment.AssignmentId });
    }

    private async Task<AssignmentSubmitViewModel> BuildSubmitViewModelAsync(int assignmentId)
    {
        var uid = UserId;
        var assignment = await _db.Assignments.AsNoTracking().Include(a => a.Course)
            .FirstOrDefaultAsync(a => a.AssignmentId == assignmentId && a.Course.IsPublished &&
                                      a.Course.Enrollments.Any(e => e.StudentId == uid));
        if (assignment == null) return null;

        var existing = await _db.AssignmentSubmissions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.AssignmentId == assignmentId && s.StudentId == uid);

        return new AssignmentSubmitViewModel
        {
            AssignmentId = assignmentId,
            Assignment = assignment,
            Existing = existing,
            SubmissionText = existing?.SubmissionText
        };
    }
}
