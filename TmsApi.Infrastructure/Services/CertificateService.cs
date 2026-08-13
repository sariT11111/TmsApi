using TmsApi.Application.Services;

namespace TmsApi.Infrastructure.Services;

public class CertificateService : ICertificateService
{
    public async Task<byte[]> GenerateCertificateAsync(
        int studentId,
        CancellationToken ct = default)
    {
        await Task.Delay(100, ct);

        return System.Text.Encoding.UTF8.GetBytes(
            $"Certificate for student {studentId}");
    }
}