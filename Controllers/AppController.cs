using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace CourseConnect.Controllers;

public abstract class AppController : Controller
{
    protected string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    protected void SetSuccess(string message) => TempData["Success"] = message;
    protected void SetError(string message) => TempData["Error"] = message;
}
