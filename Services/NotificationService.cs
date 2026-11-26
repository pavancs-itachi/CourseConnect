using CourseConnect.Data;
using CourseConnect.Models;

namespace CourseConnect.Services;

public interface INotificationService
{
    Task NotifyAsync(string userId, string message);
}

public class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(ApplicationDbContext db, ILogger<NotificationService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task NotifyAsync(string userId, string message)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(message)) return;
        try
        {
            _db.Notifications.Add(new Notification
            {
                UserId = userId,
                Message = message.Length > 300 ? message.Substring(0, 300) : message
            });
            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // A failed notification must never break the main workflow.
            _logger.LogWarning(ex, "Failed to create notification for {UserId}", userId);
        }
    }
}
