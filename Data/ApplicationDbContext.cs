using CourseConnect.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Category> Categories { get; set; }
    public DbSet<Course> Courses { get; set; }
    public DbSet<Enrollment> Enrollments { get; set; }
    public DbSet<Module> Modules { get; set; }
    public DbSet<Lesson> Lessons { get; set; }
    public DbSet<LessonProgress> LessonProgresses { get; set; }
    public DbSet<Quiz> Quizzes { get; set; }
    public DbSet<QuizQuestion> QuizQuestions { get; set; }
    public DbSet<QuizAttempt> QuizAttempts { get; set; }
    public DbSet<Assignment> Assignments { get; set; }
    public DbSet<AssignmentSubmission> AssignmentSubmissions { get; set; }
    public DbSet<Notification> Notifications { get; set; }
    public DbSet<PlatformSetting> PlatformSettings { get; set; }

protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
{
    base.ConfigureConventions(configurationBuilder);
    // SQLite has no native decimal type; store as REAL so SUM/AVG/MAX work.
    configurationBuilder.Properties<decimal>().HaveConversion<double>();
}

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<QuizQuestion>().HasKey(x => x.QuestionId);
        b.Entity<QuizAttempt>().HasKey(x => x.AttemptId);
        b.Entity<AssignmentSubmission>().HasKey(x => x.SubmissionId);

        b.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.FullName).IsRequired().HasMaxLength(100);
        });

        b.Entity<Category>(e =>
        {
            e.HasIndex(c => c.Name).IsUnique();
        });

        b.Entity<Course>(e =>
        {
            e.HasOne(c => c.Category).WithMany(c => c.Courses)
                .HasForeignKey(c => c.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Instructor).WithMany(u => u.CoursesTaught)
                .HasForeignKey(c => c.InstructorId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(c => c.IsPublished);
            e.HasIndex(c => c.InstructorId);
        });

        b.Entity<Enrollment>(e =>
        {
            e.Property(x => x.ProgressPercentage).HasPrecision(5, 2);
            e.HasOne(x => x.Student).WithMany(u => u.Enrollments)
                .HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Course).WithMany(c => c.Enrollments)
                .HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Cascade);
            // A student can enroll in a course only once.
            e.HasIndex(x => new { x.StudentId, x.CourseId }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_Enrollment_Progress",
                "[ProgressPercentage] >= 0 AND [ProgressPercentage] <= 100"));
        });

        b.Entity<Module>(e =>
        {
            e.HasOne(m => m.Course).WithMany(c => c.Modules)
                .HasForeignKey(m => m.CourseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Lesson>(e =>
        {
            e.HasOne(l => l.Module).WithMany(m => m.Lessons)
                .HasForeignKey(l => l.ModuleId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<LessonProgress>(e =>
        {
            e.HasOne(p => p.Student).WithMany()
                .HasForeignKey(p => p.StudentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.Lesson).WithMany(l => l.ProgressRecords)
                .HasForeignKey(p => p.LessonId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(p => new { p.StudentId, p.LessonId }).IsUnique();
        });

        b.Entity<Quiz>(e =>
        {
            e.HasOne(q => q.Course).WithMany(c => c.Quizzes)
                .HasForeignKey(q => q.CourseId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Quiz_Marks", "[PassingMarks] >= 0 AND [TotalMarks] >= 0");
                t.HasCheckConstraint("CK_Quiz_Attempts", "[MaximumAttempts] >= 1");
            });
        });

        b.Entity<QuizQuestion>(e =>
        {
            e.HasOne(q => q.Quiz).WithMany(z => z.Questions)
                .HasForeignKey(q => q.QuizId).OnDelete(DeleteBehavior.Cascade);
            e.Property(q => q.CorrectOption).HasMaxLength(1).IsUnicode(false);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_QuizQuestion_Marks", "[Marks] > 0");
                t.HasCheckConstraint("CK_QuizQuestion_Correct", "[CorrectOption] IN ('A','B','C','D')");
            });
        });

        b.Entity<QuizAttempt>(e =>
        {
            e.HasOne(a => a.Quiz).WithMany(q => q.Attempts)
                .HasForeignKey(a => a.QuizId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Student).WithMany()
                .HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(a => new { a.QuizId, a.StudentId });
            e.ToTable(t => t.HasCheckConstraint("CK_QuizAttempt_Score", "[Score] >= 0"));
        });

        b.Entity<Assignment>(e =>
        {
            e.Property(a => a.MaximumMarks).HasPrecision(6, 2);
            e.HasOne(a => a.Course).WithMany(c => c.Assignments)
                .HasForeignKey(a => a.CourseId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CK_Assignment_MaxMarks", "[MaximumMarks] > 0"));
        });

        b.Entity<AssignmentSubmission>(e =>
        {
            e.Property(s => s.MarksAwarded).HasPrecision(6, 2);
            e.HasOne(s => s.Assignment).WithMany(a => a.Submissions)
                .HasForeignKey(s => s.AssignmentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(s => s.Student).WithMany()
                .HasForeignKey(s => s.StudentId).OnDelete(DeleteBehavior.Restrict);
            // One submission per student per assignment (resubmitting replaces it until graded).
            e.HasIndex(s => new { s.AssignmentId, s.StudentId }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_Submission_Marks",
                "[MarksAwarded] IS NULL OR [MarksAwarded] >= 0"));
        });

        b.Entity<Notification>(e =>
        {
            e.HasOne(n => n.User).WithMany(u => u.Notifications)
                .HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(n => new { n.UserId, n.IsRead });
        });
    }
}
