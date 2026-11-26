using System.ComponentModel.DataAnnotations;

namespace CourseConnect.Models;

public class Notification
{
    public int NotificationId { get; set; }

    [Required]
    public string UserId { get; set; }
    public ApplicationUser User { get; set; }

    [Required, StringLength(300)]
    public string Message { get; set; }

    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class PlatformSetting
{
    [Key, StringLength(100)]
    public string Key { get; set; }

    [StringLength(500)]
    public string Value { get; set; }
}
