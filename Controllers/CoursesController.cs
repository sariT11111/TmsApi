using Microsoft.AspNetCore.Mvc;
using TmsApi.Dtos;
using TmsApi.Services;

namespace TmsApi.Controllers;

// ============================================
// CLASS-LEVEL ATTRIBUTES
// ============================================
[ApiController]
[Route("api/courses")]
[Tags("Courses")]  // ← Groups all course endpoints in Scalar
[Produces("application/json")]  // ← Response content type
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]  // ← Global 500
public class CoursesController : ControllerBase
{
    private readonly ICourseService _courseService;
    private readonly LinkGenerator _linkGenerator;

    public CoursesController(
        ICourseService courseService,
        LinkGenerator linkGenerator)
    {
        _courseService = courseService;
        _linkGenerator = linkGenerator;
    }

    // ============================================
    // GET /api/courses?page=1&pageSize=10&search=fund&orderBy=Title
    // ============================================
    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<CourseResponseDto>), StatusCodes.Status200OK)]
    [EndpointSummary("List courses with pagination")]
    [EndpointDescription("Returns a paginated, optionally filtered list of TMS courses. PageSize is capped at 50.")]
    public async Task<IActionResult> GetCourses(
        [FromQuery] PagedRequest request,
        CancellationToken ct)
    {
        var result = await _courseService.GetCoursesAsync(request, ct);
        return Ok(result);
    }

    // ============================================
    // GET /api/courses/{id}  (DETAIL with HATEOAS links)
    // ============================================
    [HttpGet("{id:int}", Name = nameof(GetCourseById))]
    [ProducesResponseType(typeof(CourseDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [EndpointSummary("Get a course by ID")]
    [EndpointDescription("Returns course details with HATEOAS links. Returns 404 if the course does not exist.")]
    public async Task<IActionResult> GetCourseById(
        int id,
        CancellationToken ct)
    {
        // 1. Get the course detail (without links)
        var course = await _courseService.GetDetailByIdAsync(id, ct);

        if (course is null)
            return NotFound();

        // 2. Build HATEOAS links
        var links = new List<LinkDto>();

        // ============================================
        // LINK 1: SELF (always present)
        // ============================================
        var selfLink = _linkGenerator.GetUriByName(
            HttpContext,
            nameof(GetCourseById),
            new { id = course.Id }
        );
        if (selfLink is not null)
            links.Add(new LinkDto(selfLink, "self", "GET"));

        // ============================================
        // LINK 2: UPDATE (always present)
        // Note: You'll need to add a PUT action
        // ============================================
        var updateLink = _linkGenerator.GetUriByName(
            HttpContext,
            "UpdateCourse",
            new { id = course.Id }
        );
        if (updateLink is not null)
            links.Add(new LinkDto(updateLink, "update", "PUT"));

        // ============================================
        // LINK 3: DELETE (always present)
        // Note: You'll need to add a DELETE action
        // ============================================
        var deleteLink = _linkGenerator.GetUriByName(
            HttpContext,
            "DeleteCourse",
            new { id = course.Id }
        );
        if (deleteLink is not null)
            links.Add(new LinkDto(deleteLink, "delete", "DELETE"));

        // ============================================
        // LINK 4: ENROLLMENTS LIST (always present)
        // ============================================
        var enrollmentsLink = _linkGenerator.GetUriByName(
            HttpContext,
            "ListCourseEnrollments",
            new { courseId = course.Id }
        );
        if (enrollmentsLink is not null)
            links.Add(new LinkDto(enrollmentsLink, "enrollments", "GET"));

        // ============================================
        // LINK 5: ENROLL (ONLY if course is NOT full)
        // ============================================
        if (course.EnrollmentCount < course.MaxCapacity)
        {
            var enrollLink = _linkGenerator.GetUriByName(
                HttpContext,
                "EnrollStudent",
                new { courseId = course.Id }
            );
            if (enrollLink is not null)
                links.Add(new LinkDto(enrollLink, "enroll", "POST"));
        }

        // 3. Return with links
        var result = course with { Links = links };
        return Ok(result);
    }

    // ============================================
    // POST /api/courses  (CREATE)
    // ============================================
    [HttpPost]
    [ProducesResponseType(typeof(CourseResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [EndpointSummary("Create a new course")]
    [EndpointDescription("Creates a course with a unique code. Returns 409 if the course code already exists.")]
    public async Task<IActionResult> CreateCourse(
        CreateCourseRequest request,
        CancellationToken ct)
    {
        // Check for duplicate code
        if (await _courseService.CodeExistsAsync(request.Code, ct))
        {
            return Conflict(new ProblemDetails
            {
                Title = "Course code already exists",
                Detail = $"A course with code '{request.Code}' is already registered.",
                Status = StatusCodes.Status409Conflict
            });
        }

        var result = await _courseService.CreateAsync(request, ct);

        return CreatedAtAction(
            nameof(GetCourseById),
            new { id = result.Id },
            result);
    }

    // ============================================
    // PUT /api/courses/{id}  (UPDATE)
    // ============================================
    [HttpPut("{id:int}", Name = "UpdateCourse")]
    [ProducesResponseType(typeof(CourseResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [EndpointSummary("Update a course")]
    [EndpointDescription("Replaces the entire course. Returns 404 if the course does not exist.")]
    public async Task<IActionResult> UpdateCourse(
        int id,
        UpdateCourseRequest request,
        CancellationToken ct)
    {
        // TODO: Implement update logic
        // 1. Check if course exists
        // 2. Update all fields
        // 3. Save changes
        // 4. Return updated course
        throw new NotImplementedException();
    }

    // ============================================
    // DELETE /api/courses/{id}  (DELETE)
    // ============================================
   [HttpDelete("{id:int}", Name = "DeleteCourse")]
[ProducesResponseType(StatusCodes.Status204NoContent)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
[EndpointSummary("Delete a course")]
[EndpointDescription("Deletes a course. Returns 409 if active enrollments exist.")]
public async Task<IActionResult> DeleteCourse(
    int id,
    CancellationToken ct)
{
    try
    {
        var deleted = await _courseService.DeleteAsync(id, ct);

        if (!deleted)
            return NotFound();

        return NoContent();
    }
    catch (InvalidOperationException ex)
    {
        return Conflict(new ProblemDetails
        {
            Title = "Course deletion rejected",
            Detail = ex.Message,
            Status = StatusCodes.Status409Conflict
        });
    }
}
}