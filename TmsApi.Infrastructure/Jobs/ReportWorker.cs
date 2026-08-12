using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace TmsApi.Infrastructure.Jobs;

public sealed class ReportWorker(
    ReportJobQueue queue,
    ILogger<ReportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var job = await queue.DequeueAsync(stoppingToken);

            logger.LogInformation(
                "Processing report job {JobId} for student {StudentId}",
                job.JobId,
                job.StudentId);

            await Task.Delay(2000, stoppingToken);

            logger.LogInformation(
                "Report job {JobId} completed",
                job.JobId);
        }
    }
}