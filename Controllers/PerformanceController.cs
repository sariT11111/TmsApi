using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TmsApi.Data;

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
}