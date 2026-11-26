using System.ComponentModel.DataAnnotations;

namespace CourseConnect.Models;

public class Lesson
{
    public int LessonId { get; set; }

    public int ModuleId { get; set; }
    public Module Module { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; }

    /// <summary>Plain text body (rendered HTML-encoded, never as raw HTML).</summary>
    [StringLength(20000)]
    public string Content { get; set; }

    public LessonContentType ContentType { get; set; } = LessonContentType.Text;

    /// <summary>External http(s) URL, or a relative path to a private uploaded file.</summary>
    [StringLength(500)]
    public string ResourcePathOrUrl { get; set; }

    public int DisplayOrder { get; set; }

    public ICollection<LessonProgress> ProgressRecords { get; set; } = new List<LessonProgress>();
}
