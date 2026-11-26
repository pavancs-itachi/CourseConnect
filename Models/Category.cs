using System.ComponentModel.DataAnnotations;

namespace CourseConnect.Models;

public class Category
{
    public int CategoryId { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; }

    [StringLength(500)]
    public string Description { get; set; }

    public ICollection<Course> Courses { get; set; } = new List<Course>();
}
