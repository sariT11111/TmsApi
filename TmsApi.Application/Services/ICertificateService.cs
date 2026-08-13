namespace TmsApi.Application.Services;

public interface ICertificateService
{
    Task<byte[]> GenerateCertificateAsync(
        int studentId,
        CancellationToken ct = default);
}
