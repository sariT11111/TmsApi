using Microsoft.Extensions.Caching.Hybrid;
using TmsApi.Application.Dtos;
using TmsApi.Application.Services;
using TmsApi.Infrastructure.Caching;

namespace TmsApi.Infrastructure.Services;

public class CachedCourseService(
    ICourseService inner,
    HybridCache cache) : ICourseService
{
    public async Task<CourseDetailDto?> GetDetailByIdAsync(
        int id,
        CancellationToken ct)
    {
        var key = $"v2:course-detail:{id}";

        return await cache.GetOrCreateAsync(
            key,
            async cancel => await inner.GetDetailByIdAsync(id, cancel),
            cancellationToken: ct);
    }

    public async Task<CourseResponseDto?> GetByIdAsync(
        int id,
        CancellationToken ct)
    {
        var key = $"v2:course:{id}";

        return await cache.GetOrCreateAsync(
            key,
            async cancel => await inner.GetByIdAsync(id, cancel),
            cancellationToken: ct);
    }

    public async Task<CourseResponseDto> CreateAsync(
        CreateCourseRequest request,
        CancellationToken ct)
    {
        var result = await inner.CreateAsync(request, ct);

        await cache.RemoveAsync(
            CacheKeys.CoursesAll,
            ct);

        return result;
    }

    public Task<bool> CodeExistsAsync(
        string code,
        CancellationToken ct)
    {
        return inner.CodeExistsAsync(code, ct);
    }

    public async Task<PagedResponse<CourseResponseDto>> GetCoursesAsync(
        PagedRequest request,
        CancellationToken ct)
    {
        return await cache.GetOrCreateAsync(
            CacheKeys.CoursesAll,
            async cancel => await inner.GetCoursesAsync(request, cancel),
            cancellationToken: ct);
    }

    public async Task<bool> DeleteAsync(
    int id,
    CancellationToken ct)
{
    var result = await inner.DeleteAsync(id, ct);

    if (result)
    {
        // Remove the cached course list.
        await cache.RemoveAsync(
            CacheKeys.CoursesAll,
            ct);

        // Remove the cached individual course.
        await cache.RemoveAsync(
            $"v2:course:{id}",
            ct);

        // Remove the cached course details.
        await cache.RemoveAsync(
            $"v2:course-detail:{id}",
            ct);
    }

    return result;
}
}