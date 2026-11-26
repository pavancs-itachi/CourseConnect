namespace CourseConnect.Models;

public enum DifficultyLevel { Beginner = 1, Intermediate = 2, Advanced = 3 }

public enum LessonContentType { Text = 1, Video = 2, Pdf = 3, File = 4 }

public enum CourseStatus { Draft = 0, PendingApproval = 1, Approved = 2, Rejected = 3 }

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Instructor = "Instructor";
    public const string Student = "Student";

    public static readonly string[] All = { Admin, Instructor, Student };

    /// <summary>Roles a user may choose at public registration. Admin is never self-service.</summary>
    public static readonly string[] SelfRegistrable = { Student, Instructor };
}

public static class AppPolicies
{
    public const string AdminOnly = "AdminOnly";
    public const string InstructorOnly = "InstructorOnly";
    public const string StudentOnly = "StudentOnly";
}

public static class SettingKeys
{
    public const string RequireCourseApproval = "RequireCourseApproval";
    public const string AllowPublicRegistration = "AllowPublicRegistration";
}
