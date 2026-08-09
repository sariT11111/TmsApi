using TmsApi.Dtos;

namespace TmsApi.Services;

public interface ICourseService
{
    // ============================================
    // ✅ ADD THIS METHOD
    // ============================================
    Task<CourseDetailDto?> GetDetailByIdAsync(int id, CancellationToken ct);
    
    // ============================================
    // EXISTING METHODS
    // ============================================
    Task<CourseResponseDto?> GetByIdAsync(int id, CancellationToken ct);
    Task<CourseResponseDto> CreateAsync(CreateCourseRequest request, CancellationToken ct);
    Task<bool> CodeExistsAsync(string code, CancellationToken ct);
    Task<PagedResponse<CourseResponseDto>> GetCoursesAsync(PagedRequest request, CancellationToken ct);
}
