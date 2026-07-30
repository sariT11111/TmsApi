using Microsoft.AspNetCore.Mvc;
using TmsApi.Entities;
using TmsApi.Services;
using TmsApi.Dtos;
namespace TmsApi.Controllers;

[ApiController]
[Route("api/courses")]
public class CoursesController(ICourseService courseService) : ControllerBase
{

    [HttpGet("{id:int}", Name = nameof(GetCourseById))]
    public async Task<IActionResult> GetCourseById(
        int id,
        CancellationToken ct)
    {
        var course = await courseService.GetByIdAsync(id, ct);

        if (course == null)
        {
            return NotFound();
        }

        return Ok(course);
    }

[HttpGet]
public async Task<IActionResult> GetCourses(
    [FromQuery] PagedRequest request,
    CancellationToken ct)
{
    var result = await courseService.GetCoursesAsync(request, ct);

    return Ok(result);
}

    [HttpPost]
    public async Task<IActionResult> CreateCourse(
        CreateCourseRequest request,
        CancellationToken ct)
    {
        var result = await courseService.CreateAsync(request, ct);


        return CreatedAtAction(
            nameof(GetCourseById),
            new { id = result.Id },
            result);
    }
}