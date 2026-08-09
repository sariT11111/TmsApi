using System.ComponentModel.DataAnnotations;

namespace TmsApi.Domain.Entities;

public class Course
{
    public int Id { get; set; }

    [Required]
    [MaxLength(10)]
    public required string Code { get; set; }

    [Required]
    [MaxLength(200)]
    public required string Title { get; set; }

    public int MaxCapacity { get; set; }

    public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
}



