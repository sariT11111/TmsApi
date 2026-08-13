using System.Text;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using TmsApi.Application.Services;
using Polly.Registry;
namespace TmsApi.Infrastructure.Services;

public class CertificateService(
    IHttpClientFactory httpClientFactory,
    ResiliencePipelineProvider<string> pipelineProvider)
    : ICertificateService
{
    public async Task<byte[]> GenerateCertificateAsync(
        int studentId,
        CancellationToken ct = default)
    {
        var client = httpClientFactory.CreateClient();

        var pipeline = pipelineProvider.GetPipeline("certificate-api");

        var response = await pipeline.ExecuteAsync(
            async cancellationToken =>
            {
                using var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    "http://localhost:5000/fake/certificates");

                return await client.SendAsync(
                    request,
                    cancellationToken);
            },
            ct);

        response.EnsureSuccessStatusCode();

        return Encoding.UTF8.GetBytes(
            $"Certificate for student {studentId}");
    }
}