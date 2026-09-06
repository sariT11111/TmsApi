using TmsApi.Application.Dtos;

namespace TmsApi.Application.Services;

public interface ICourseService
{
    Task<CourseDetailDto?> GetDetailByIdAsync(
        int id,
        CancellationToken ct);

    Task<CourseResponseDto?> GetByIdAsync(
        int id,
        CancellationToken ct);

    Task<CourseResponseDto> CreateAsync(
        CreateCourseRequest request,
        CancellationToken ct);

    Task<bool> CodeExistsAsync(
        string code,
        CancellationToken ct);

    Task<PagedResponse<CourseResponseDto>> GetCoursesAsync(
        PagedRequest request,
        CancellationToken ct);
        
        Task<bool> DeleteAsync(
    int id,
    CancellationToken ct);
}

