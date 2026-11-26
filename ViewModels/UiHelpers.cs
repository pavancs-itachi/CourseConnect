using CourseConnect.Models;

namespace CourseConnect.ViewModels;

public static class UiHelpers
{
    public static string StatusBadge(CourseStatus s) => s switch
    {
        CourseStatus.Approved => "success",
        CourseStatus.PendingApproval => "warning",
        CourseStatus.Rejected => "danger",
        _ => "secondary"
    };

    public static string StatusText(CourseStatus s) => s switch
    {
        CourseStatus.Approved => "Published",
        CourseStatus.PendingApproval => "Pending approval",
        CourseStatus.Rejected => "Rejected",
        _ => "Draft"
    };

    public static string LevelBadge(DifficultyLevel l) => l switch
    {
        DifficultyLevel.Beginner => "success",
        DifficultyLevel.Intermediate => "primary",
        _ => "danger"
    };

    public static string Truncate(string text, int max) =>
        string.IsNullOrEmpty(text) || text.Length <= max ? text : text.Substring(0, max).TrimEnd() + "…";

    public static string Initials(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "?";
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 1 ? parts[0].Substring(0, 1).ToUpper() : (parts[0].Substring(0, 1) + parts[^1].Substring(0, 1)).ToUpper();
    }
}
