using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TmsApi.Infrastructure.Persistence;

namespace TmsApi.Controllers;

[ApiController]
[Route("api/archive")]
public class ArchiveController(TmsDbContext context) : ControllerBase
{
    [HttpPost("old-enrollments")]
    public async Task<IActionResult> ArchiveOldEnrollments(CancellationToken cancellationToken)
    {
        var cutoff = DateTime.UtcNow.AddDays(-30);

        var updated = await context.Enrollments
            .Where(e => e.EnrolledAt < cutoff)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(e => e.IsArchived, true),
                cancellationToken);

        return Ok(new
        {
            cutoff,
            updated
        });
    }

    [HttpGet("enrollments")]
    public async Task<IActionResult> GetEnrollments(CancellationToken cancellationToken)
    {
        var enrollments = await context.Enrollments
            .Select(e => new
            {
                e.Id,
                e.StudentId,
                e.CourseId,
                e.EnrolledAt,
                e.IsArchived
            })
            .ToListAsync(cancellationToken);

        return Ok(enrollments);
    }
}

