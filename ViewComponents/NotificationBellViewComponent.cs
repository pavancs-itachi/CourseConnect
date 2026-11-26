using System.Security.Claims;
using CourseConnect.Data;
using CourseConnect.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CourseConnect.ViewComponents;

public class NotificationBellModel
{
    public int Unread { get; set; }
    public List<Notification> Recent { get; set; } = new();
}

public class NotificationBellViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _db;

    public NotificationBellViewComponent(ApplicationDbContext db) => _db = db;

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var uid = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (uid == null) return Content(string.Empty);

        var model = new NotificationBellModel
        {
            Unread = await _db.Notifications.CountAsync(n => n.UserId == uid && !n.IsRead),
            Recent = await _db.Notifications.AsNoTracking().Where(n => n.UserId == uid)
                .OrderByDescending(n => n.CreatedAt).Take(5).ToListAsync()
        };
        return View(model);
    }
}
