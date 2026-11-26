using CourseConnect.Data;
using CourseConnect.Models;
using CourseConnect.Services;
using CourseConnect.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Controllers;

/// <summary>Quizzes, assignments, submissions and grading for the instructor's own courses.</summary>
public class InstructorAssessmentController : InstructorBaseController
{
    private readonly IQuizService _quizService;
    private readonly INotificationService _notifications;
    private readonly IFileStorageService _files;

    public InstructorAssessmentController(ApplicationDbContext db, IQuizService quizService,
        INotificationService notifications, IFileStorageService files) : base(db)
    {
        _quizService = quizService;
        _notifications = notifications;
        _files = files;
    }

    // ================================================================= QUIZZES
    public async Task<IActionResult> Quizzes(int courseId)
    {
        var course = await GetOwnedCourseAsync(courseId);
        if (course == null) return NotFound();

        var quizzes = await Db.Quizzes.AsNoTracking().Where(q => q.CourseId == courseId)
            .Include(q => q.Questions).OrderBy(q => q.QuizId).ToListAsync();
        return View(new QuizzesViewModel { Course = course, Quizzes = quizzes });
    }

    [HttpGet]
    public async Task<IActionResult> CreateQuiz(int courseId)
    {
        var course = await GetOwnedCourseAsync(courseId);
        if (course == null) return NotFound();
        return View("QuizForm", new QuizFormViewModel { CourseId = courseId });
    }

    [HttpPost]
    public async Task<IActionResult> CreateQuiz(QuizFormViewModel model)
    {
        var course = await GetOwnedCourseAsync(model.CourseId);
        if (course == null) return NotFound();
        if (!ModelState.IsValid) return View("QuizForm", model);

        var quiz = new Quiz
        {
            CourseId = course.CourseId,
            Title = model.Title.Trim(),
            Description = model.Description?.Trim(),
            PassingMarks = model.PassingMarks,
            MaximumAttempts = model.MaximumAttempts,
            TotalMarks = 0
        };
        Db.Quizzes.Add(quiz);
        await Db.SaveChangesAsync();

        SetSuccess("Quiz created. Add questions to make it available to students.");
        return RedirectToAction(nameof(Questions), new { quizId = quiz.QuizId });
    }

    [HttpGet]
    public async Task<IActionResult> EditQuiz(int id)
    {
        var quiz = await GetOwnedQuizAsync(id);
        if (quiz == null) return NotFound();
        return View("QuizForm", new QuizFormViewModel
        {
            QuizId = quiz.QuizId,
            CourseId = quiz.CourseId,
            Title = quiz.Title,
            Description = quiz.Description,
            PassingMarks = quiz.PassingMarks,
            MaximumAttempts = quiz.MaximumAttempts,
            TotalMarks = quiz.TotalMarks
        });
    }

    [HttpPost]
    public async Task<IActionResult> EditQuiz(QuizFormViewModel model)
    {
        var quiz = await GetOwnedQuizAsync(model.QuizId);
        if (quiz == null) return NotFound();
        model.CourseId = quiz.CourseId;
        model.TotalMarks = quiz.TotalMarks;

        // TotalMarks is computed from the questions; passing marks may never exceed it.
        if (quiz.TotalMarks > 0 && model.PassingMarks > quiz.TotalMarks)
            ModelState.AddModelError(nameof(model.PassingMarks), $"Passing marks cannot exceed the quiz total ({quiz.TotalMarks}).");
        if (!ModelState.IsValid) return View("QuizForm", model);

        quiz.Title = model.Title.Trim();
        quiz.Description = model.Description?.Trim();
        quiz.PassingMarks = model.PassingMarks;
        quiz.MaximumAttempts = model.MaximumAttempts;
        await Db.SaveChangesAsync();

        SetSuccess("Quiz settings saved.");
        return RedirectToAction(nameof(Quizzes), new { courseId = quiz.CourseId });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteQuiz(int id)
    {
        var quiz = await GetOwnedQuizAsync(id);
        if (quiz == null) return NotFound();
        var courseId = quiz.CourseId;
        Db.Quizzes.Remove(quiz);
        await Db.SaveChangesAsync();
        SetSuccess("Quiz deleted.");
        return RedirectToAction(nameof(Quizzes), new { courseId });
    }

    // ----------------------------------------------------------- questions
    public async Task<IActionResult> Questions(int quizId)
    {
        var quiz = await Db.Quizzes.AsNoTracking().Include(q => q.Course).Include(q => q.Questions)
            .FirstOrDefaultAsync(q => q.QuizId == quizId && q.Course.InstructorId == UserId);
        if (quiz == null) return NotFound();

        return View(new QuestionsViewModel
        {
            Quiz = quiz,
            Course = quiz.Course,
            Questions = quiz.Questions.OrderBy(q => q.QuestionId).ToList(),
            Form = new QuestionFormViewModel { QuizId = quizId }
        });
    }

    [HttpPost]
    public async Task<IActionResult> AddQuestion(QuestionFormViewModel model)
    {
        var quiz = await GetOwnedQuizAsync(model.QuizId);
        if (quiz == null) return NotFound();

        if (!ModelState.IsValid)
        {
            SetError("The question was not saved: " + string.Join(" ", ModelState.Values
                .SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
            return RedirectToAction(nameof(Questions), new { quizId = quiz.QuizId });
        }

        Db.QuizQuestions.Add(new QuizQuestion
        {
            QuizId = quiz.QuizId,
            QuestionText = model.QuestionText.Trim(),
            OptionA = model.OptionA.Trim(),
            OptionB = model.OptionB.Trim(),
            OptionC = model.OptionC.Trim(),
            OptionD = model.OptionD.Trim(),
            CorrectOption = model.CorrectOption.Trim().ToUpperInvariant(),
            Marks = model.Marks
        });
        await Db.SaveChangesAsync();
        await _quizService.RecalculateTotalAsync(quiz.QuizId);

        SetSuccess("Question added.");
        return RedirectToAction(nameof(Questions), new { quizId = quiz.QuizId });
    }

    [HttpGet]
    public async Task<IActionResult> EditQuestion(int id)
    {
        var q = await GetOwnedQuestionAsync(id);
        if (q == null) return NotFound();
        return View("QuestionForm", new QuestionFormViewModel
        {
            QuestionId = q.QuestionId,
            QuizId = q.QuizId,
            QuestionText = q.QuestionText,
            OptionA = q.OptionA,
            OptionB = q.OptionB,
            OptionC = q.OptionC,
            OptionD = q.OptionD,
            CorrectOption = q.CorrectOption,
            Marks = q.Marks
        });
    }

    [HttpPost]
    public async Task<IActionResult> EditQuestion(QuestionFormViewModel model)
    {
        var q = await GetOwnedQuestionAsync(model.QuestionId);
        if (q == null) return NotFound();
        model.QuizId = q.QuizId;
        if (!ModelState.IsValid) return View("QuestionForm", model);

        q.QuestionText = model.QuestionText.Trim();
        q.OptionA = model.OptionA.Trim();
        q.OptionB = model.OptionB.Trim();
        q.OptionC = model.OptionC.Trim();
        q.OptionD = model.OptionD.Trim();
        q.CorrectOption = model.CorrectOption.Trim().ToUpperInvariant();
        q.Marks = model.Marks;
        await Db.SaveChangesAsync();
        await _quizService.RecalculateTotalAsync(q.QuizId);

        SetSuccess("Question updated.");
        return RedirectToAction(nameof(Questions), new { quizId = q.QuizId });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteQuestion(int id)
    {
        var q = await GetOwnedQuestionAsync(id);
        if (q == null) return NotFound();
        var quizId = q.QuizId;
        Db.QuizQuestions.Remove(q);
        await Db.SaveChangesAsync();
        await _quizService.RecalculateTotalAsync(quizId);
        SetSuccess("Question removed.");
        return RedirectToAction(nameof(Questions), new { quizId });
    }

    // ============================================================ ASSIGNMENTS
    public async Task<IActionResult> Assignments(int courseId)
    {
        var course = await GetOwnedCourseAsync(courseId);
        if (course == null) return NotFound();

        var rows = await Db.Assignments.AsNoTracking().Where(a => a.CourseId == courseId)
            .OrderBy(a => a.DueDate)
            .Select(a => new AssignmentRow
            {
                Assignment = a,
                SubmissionCount = a.Submissions.Count(),
                GradedCount = a.Submissions.Count(s => s.MarksAwarded != null)
            }).ToListAsync();

        return View(new AssignmentsViewModel { Course = course, Assignments = rows });
    }

    [HttpGet]
    public async Task<IActionResult> CreateAssignment(int courseId)
    {
        var course = await GetOwnedCourseAsync(courseId);
        if (course == null) return NotFound();
        return View("AssignmentForm", new AssignmentFormViewModel
        {
            CourseId = courseId,
            DueDate = DateTime.UtcNow.AddDays(7).Date.AddHours(23).AddMinutes(59)
        });
    }

    [HttpPost]
    public async Task<IActionResult> CreateAssignment(AssignmentFormViewModel model)
    {
        var course = await GetOwnedCourseAsync(model.CourseId);
        if (course == null) return NotFound();

        if (model.DueDate.HasValue && model.DueDate.Value <= DateTime.UtcNow)
            ModelState.AddModelError(nameof(model.DueDate), "The due date must be in the future.");
        if (!ModelState.IsValid) return View("AssignmentForm", model);

        Db.Assignments.Add(new Assignment
        {
            CourseId = course.CourseId,
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            DueDate = model.DueDate.Value,
            MaximumMarks = Math.Round(model.MaximumMarks, 2)
        });
        await Db.SaveChangesAsync();

        SetSuccess("Assignment created.");
        return RedirectToAction(nameof(Assignments), new { courseId = course.CourseId });
    }

    [HttpGet]
    public async Task<IActionResult> EditAssignment(int id)
    {
        var a = await GetOwnedAssignmentAsync(id);
        if (a == null) return NotFound();
        return View("AssignmentForm", new AssignmentFormViewModel
        {
            AssignmentId = a.AssignmentId,
            CourseId = a.CourseId,
            Title = a.Title,
            Description = a.Description,
            DueDate = a.DueDate,
            MaximumMarks = a.MaximumMarks
        });
    }

    [HttpPost]
    public async Task<IActionResult> EditAssignment(AssignmentFormViewModel model)
    {
        var a = await GetOwnedAssignmentAsync(model.AssignmentId);
        if (a == null) return NotFound();
        model.CourseId = a.CourseId;

        // Lowering the maximum below marks that were already awarded would corrupt grades.
        var highestAwarded = await Db.AssignmentSubmissions
            .Where(s => s.AssignmentId == a.AssignmentId && s.MarksAwarded != null)
            .MaxAsync(s => (decimal?)s.MarksAwarded);
        if (highestAwarded.HasValue && model.MaximumMarks < highestAwarded.Value)
            ModelState.AddModelError(nameof(model.MaximumMarks),
                $"Maximum marks cannot be lower than marks already awarded ({highestAwarded.Value:0.##}).");

        if (!ModelState.IsValid) return View("AssignmentForm", model);

        a.Title = model.Title.Trim();
        a.Description = model.Description.Trim();
        a.DueDate = model.DueDate.Value;
        a.MaximumMarks = Math.Round(model.MaximumMarks, 2);
        await Db.SaveChangesAsync();

        SetSuccess("Assignment updated.");
        return RedirectToAction(nameof(Assignments), new { courseId = a.CourseId });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteAssignment(int id)
    {
        var a = await GetOwnedAssignmentAsync(id);
        if (a == null) return NotFound();

        if (await Db.AssignmentSubmissions.AnyAsync(s => s.AssignmentId == id))
        {
            SetError("This assignment already has student submissions and cannot be deleted.");
            return RedirectToAction(nameof(Assignments), new { courseId = a.CourseId });
        }

        var courseId = a.CourseId;
        Db.Assignments.Remove(a);
        await Db.SaveChangesAsync();
        SetSuccess("Assignment deleted.");
        return RedirectToAction(nameof(Assignments), new { courseId });
    }

    // ============================================== SUBMISSIONS & GRADING
    public async Task<IActionResult> Submissions(int assignmentId)
    {
        var a = await Db.Assignments.AsNoTracking().Include(x => x.Course)
            .FirstOrDefaultAsync(x => x.AssignmentId == assignmentId && x.Course.InstructorId == UserId);
        if (a == null) return NotFound();

        var subs = await Db.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.AssignmentId == assignmentId)
            .Include(s => s.Student)
            .OrderBy(s => s.MarksAwarded != null).ThenBy(s => s.SubmittedAt)
            .ToListAsync();

        return View(new SubmissionsViewModel
        {
            Assignment = a,
            Course = a.Course,
            Submissions = subs,
            EnrolledCount = await Db.Enrollments.CountAsync(e => e.CourseId == a.CourseId)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Grade(int id)
    {
        var s = await GetOwnedSubmissionAsync(id);
        if (s == null) return NotFound();
        return View(new GradeViewModel
        {
            SubmissionId = s.SubmissionId,
            MarksAwarded = s.MarksAwarded,
            Feedback = s.Feedback,
            Submission = s
        });
    }

    [HttpPost]
    public async Task<IActionResult> Grade(GradeViewModel model)
    {
        var s = await GetOwnedSubmissionAsync(model.SubmissionId);
        if (s == null) return NotFound();

        var max = s.Assignment.MaximumMarks;
        if (model.MarksAwarded.HasValue && (model.MarksAwarded < 0 || model.MarksAwarded > max))
            ModelState.AddModelError(nameof(model.MarksAwarded), $"Marks must be between 0 and {max:0.##}.");

        if (!ModelState.IsValid)
        {
            model.Submission = s;
            return View(model);
        }

        s.MarksAwarded = Math.Round(model.MarksAwarded.Value, 2);
        s.Feedback = string.IsNullOrWhiteSpace(model.Feedback) ? null : model.Feedback.Trim();
        s.GradedAt = DateTime.UtcNow;
        await Db.SaveChangesAsync();

        await _notifications.NotifyAsync(s.StudentId,
            $"Your submission for \"{s.Assignment.Title}\" was graded: {s.MarksAwarded:0.##}/{max:0.##}.");

        SetSuccess("Grade and feedback saved.");
        return RedirectToAction(nameof(Submissions), new { assignmentId = s.AssignmentId });
    }

    // ================================================================ helpers
    private Task<Quiz> GetOwnedQuizAsync(int id)
    {
        var uid = UserId;
        return Db.Quizzes.Include(q => q.Course).FirstOrDefaultAsync(q => q.QuizId == id && q.Course.InstructorId == uid);
    }

    private Task<QuizQuestion> GetOwnedQuestionAsync(int id)
    {
        var uid = UserId;
        return Db.QuizQuestions.Include(q => q.Quiz).ThenInclude(z => z.Course)
            .FirstOrDefaultAsync(q => q.QuestionId == id && q.Quiz.Course.InstructorId == uid);
    }

    private Task<Assignment> GetOwnedAssignmentAsync(int id)
    {
        var uid = UserId;
        return Db.Assignments.Include(a => a.Course).FirstOrDefaultAsync(a => a.AssignmentId == id && a.Course.InstructorId == uid);
    }

    private Task<AssignmentSubmission> GetOwnedSubmissionAsync(int id)
    {
        var uid = UserId;
        return Db.AssignmentSubmissions
            .Include(s => s.Student)
            .Include(s => s.Assignment).ThenInclude(a => a.Course)
            .FirstOrDefaultAsync(s => s.SubmissionId == id && s.Assignment.Course.InstructorId == uid);
    }
}
