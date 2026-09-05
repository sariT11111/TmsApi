using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using TmsApi.Api.Hubs;
using TmsApi.Domain.Entities;
using TmsApi.Infrastructure.Persistence;

namespace TmsApi.Api.Controllers.v1;

[ApiController]
[Route("api/v{version:apiVersion}/enrollments")]
[ApiVersion("1.0")]
public class EnrollmentsController(
    TmsDbContext context,
    IHubContext<EnrollmentHub> hubContext) : ControllerBase
{
    // ============================================
    // GET ALL ENROLLMENTS
    // GET /api/v1/enrollments
    // ============================================

    [HttpGet]
    public async Task<IActionResult> GetEnrollments(
        CancellationToken ct = default)
    {
        var enrollments = await context.Enrollments
            .AsNoTracking()
            .Include(e => e.Student)
            .Include(e => e.Course)
            .Select(e => new
            {
                e.Id,
                e.StudentId,
                StudentName = e.Student.Name,
                e.CourseId,
                CourseCode = e.Course.Code,
                CourseName = e.Course.Title,
                e.Grade,
                e.EnrolledAt,
                e.IsArchived
            })
            .ToListAsync(ct);

        return Ok(enrollments);
    }

    // ============================================
    // GET ONE ENROLLMENT
    // GET /api/v1/enrollments/{id}
    // ============================================

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetEnrollment(
        int id,
        CancellationToken ct = default)
    {
        var enrollment = await context.Enrollments
            .AsNoTracking()
            .Include(e => e.Student)
            .Include(e => e.Course)
            .Where(e => e.Id == id)
            .Select(e => new
            {
                e.Id,
                e.StudentId,
                StudentName = e.Student.Name,
                e.CourseId,
                CourseCode = e.Course.Code,
                CourseName = e.Course.Title,
                e.Grade,
                e.EnrolledAt,
                e.IsArchived
            })
            .FirstOrDefaultAsync(ct);

        if (enrollment is null)
        {
            return NotFound(new
            {
                message = "Enrollment not found."
            });
        }

        return Ok(enrollment);
    }

    // ============================================
    // CREATE ENROLLMENT
    // POST /api/v1/enrollments
    // ============================================

    [HttpPost]
    public async Task<IActionResult> CreateEnrollment(
        [FromBody] CreateEnrollmentRequest request,
        CancellationToken ct = default)
    {
        // Check student
        var student = await context.Students
            .FirstOrDefaultAsync(
                s => s.Id == request.StudentId &&
                     !s.IsDeleted,
                ct);

        if (student is null)
        {
            return NotFound(new
            {
                message = "Student not found."
            });
        }

        // Check course
        var course = await context.Courses
            .FirstOrDefaultAsync(
                c => c.Code == request.CourseCode,
                ct);

        if (course is null)
        {
            return NotFound(new
            {
                message = "Course not found."
            });
        }

        // Check duplicate enrollment
        var alreadyEnrolled = await context.Enrollments
            .AnyAsync(
                e => e.StudentId == request.StudentId &&
                     e.CourseId == course.Id &&
                     !e.IsArchived,
                ct);

        if (alreadyEnrolled)
        {
            return Conflict(new
            {
                message = "Student is already enrolled in this course."
            });
        }

        // Check course capacity
        var enrollmentCount = await context.Enrollments
            .CountAsync(
                e => e.CourseId == course.Id &&
                     !e.IsArchived,
                ct);

        if (enrollmentCount >= course.MaxCapacity)
        {
            return Conflict(new
            {
                message = "This course is already full."
            });
        }

        // Create enrollment
        var enrollment = new Enrollment
        {
            StudentId = student.Id,
            CourseId = course.Id,
            EnrolledAt = DateTime.UtcNow,
            IsArchived = false
        };

        context.Enrollments.Add(enrollment);

        await context.SaveChangesAsync(ct);

        return Created(
            $"/api/v1/enrollments/{enrollment.Id}",
            new
            {
                enrollment.Id,
                enrollment.StudentId,
                StudentName = student.Name,
                enrollment.CourseId,
                CourseCode = course.Code,
                CourseName = course.Title,
                enrollment.Grade,
                enrollment.EnrolledAt,
                enrollment.IsArchived
            });
    }

    // ============================================
    // APPROVE ENROLLMENT
    // POST /api/v1/enrollments/{id}/approve
    // ============================================

    [HttpPost("{id:int}/approve")]
    public async Task<IActionResult> ApproveEnrollment(
        int id,
        CancellationToken ct = default)
    {
        // Check that the enrollment exists
        var enrollmentExists = await context.Enrollments
            .AnyAsync(
                e => e.Id == id &&
                     !e.IsArchived,
                ct);

        if (!enrollmentExists)
        {
            return NotFound(new
            {
                message = "Enrollment not found."
            });
        }

        // For this lab, the Enrollment entity does not
        // contain a Status column.
        //
        // Therefore, we broadcast the approval through
        // SignalR so connected Angular clients update
        // their local EnrollmentStore immediately.

        await hubContext.Clients.All.SendAsync(
            "StatusUpdated",
            id.ToString(),
            "Approved",
            ct);

        return Ok(new
        {
            id,
            status = "Approved"
        });
    }

    // ============================================
    // DELETE ENROLLMENT
    // DELETE /api/v1/enrollments/{id}
    // ============================================

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteEnrollment(
        int id,
        CancellationToken ct = default)
    {
        var enrollment = await context.Enrollments
            .FirstOrDefaultAsync(
                e => e.Id == id,
                ct);

        if (enrollment is null)
        {
            return NotFound(new
            {
                message = "Enrollment not found."
            });
        }

        context.Enrollments.Remove(enrollment);

        await context.SaveChangesAsync(ct);

        return NoContent();
    }
}

// ============================================
// REQUEST DTO
// ============================================

public record CreateEnrollmentRequest(
    int StudentId,
    string CourseCode);