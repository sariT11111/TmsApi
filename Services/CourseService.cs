using Microsoft.EntityFrameworkCore;
using TmsApi.Data;
using TmsApi.Entities;

namespace TmsApi.Services;

public class CourseService : ICourseService
{
    private readonly TmsDbContext _context;
    private readonly ILogger<CourseService> _logger;

    public CourseService(
        TmsDbContext context,
        ILogger<CourseService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<List<Course>> GetAllAsync(CancellationToken ct)
    {
        return await _context.Courses
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task<Course?> GetByIdAsync(int id, CancellationToken ct)
    {
        return await _context.Courses
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    public async Task<Course> CreateAsync(Course course, CancellationToken ct)
    {
        _context.Courses.Add(course);

        await _context.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Created course {CourseId}",
            course.Id);

        return course;
    }
}