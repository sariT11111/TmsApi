using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TmsApi.Infrastructure.Persistence;

namespace TmsApi.Controllers;

[ApiController]
[Route("api/soft-delete")]
public class SoftDeleteController(TmsDbContext context) : ControllerBase
{
    [HttpGet("students")]
    public async Task<IActionResult> GetNormalStudents(CancellationToken cancellationToken)
    {
        var students = await context.Students
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.RegistrationNumber,
                s.IsDeleted
            })
            .ToListAsync(cancellationToken);

        return Ok(students);
    }

    [HttpGet("students-admin")]
    public async Task<IActionResult> GetAllStudentsForAdmin(CancellationToken cancellationToken)
    {
        var students = await context.Students
            .IgnoreQueryFilters()
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.RegistrationNumber,
                s.IsDeleted
            })
            .ToListAsync(cancellationToken);

        return Ok(students);
    }

    [HttpPost("students/{id}/delete")]
    public async Task<IActionResult> SoftDeleteStudent(int id, CancellationToken cancellationToken)
    {
        var student = await context.Students
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (student is null)
        {
            return NotFound();
        }

        student.IsDeleted = true;

        await context.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            student.Id,
            student.Name,
            student.IsDeleted
        });
    }

    [HttpPost("students/{id}/restore")]
    public async Task<IActionResult> RestoreStudent(int id, CancellationToken cancellationToken)
    {
        var student = await context.Students
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (student is null)
        {
            return NotFound();
        }

        student.IsDeleted = false;

        await context.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            student.Id,
            student.Name,
            student.IsDeleted
        });
    }
}

