namespace TmsApi.Infrastructure.Jobs;

public sealed record ReportJob(
    Guid JobId,
    string ReportType,
    int StudentId);