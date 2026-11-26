using System.ComponentModel.DataAnnotations;

namespace CourseConnect.Models;

public class Module
{
    public int ModuleId { get; set; }

    public int CourseId { get; set; }
    public Course Course { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; }

    [StringLength(1000)]
    public string Description { get; set; }

    public int DisplayOrder { get; set; }

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}
