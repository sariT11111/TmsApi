using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TmsApi.Infrastructure.Persistence;

namespace TmsApi.Controllers;

[ApiController]
[Route("api/performance")]
public class PerformanceController(TmsDbContext context) : ControllerBase
{
    [HttpGet("n-plus-one")]
    public async Task<IActionResult> NPlusOne(CancellationToken cancellationToken)
    {
        var students = await context.Students
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var result = new List<object>();

        foreach (var student in students)
        {
            var count = await context.Enrollments
                .AsNoTracking()
                .CountAsync(e => e.StudentId == student.Id, cancellationToken);

            result.Add(new
            {
                student.Name,
                EnrollmentCount = count
            });
        }

        return Ok(result);
    }

    [HttpGet("fixed")]
    public async Task<IActionResult> Fixed(CancellationToken cancellationToken)
    {
        var report = await context.Students
            .AsNoTracking()
            .Select(s => new
            {
                s.Name,
                EnrollmentCount = s.Enrollments.Count
            })
            .ToListAsync(cancellationToken);

        return Ok(report);
    }
    [HttpPost("archive-old-enrollments")]
public async Task<IActionResult> ArchiveOldEnrollments(CancellationToken cancellationToken)
{
    var cutoff = DateTime.UtcNow.AddDays(-30);

    var updated = await context.Enrollments
        .Where(e => e.EnrolledAt < cutoff)
        .ExecuteUpdateAsync(
            setters => setters.SetProperty(e => e.IsArchived, true),
            cancellationToken);

    return Ok(new { updated });
}
}

