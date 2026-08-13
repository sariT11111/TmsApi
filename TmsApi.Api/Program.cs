using Microsoft.EntityFrameworkCore;
using TmsApi.Application.Services;
using TmsApi.Infrastructure.Persistence;
using TmsApi.Infrastructure.Services;
using Asp.Versioning;
using Microsoft.Extensions.Caching.Hybrid;

using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;

var builder = WebApplication.CreateBuilder(args);
//hybridcache 
builder.Services.AddResiliencePipeline("certificate-api", pipeline =>
{
    pipeline

        // OUTER: hard timeout protects against hanging requests
        .AddTimeout(TimeSpan.FromSeconds(5))

        // MIDDLE: circuit breaker protects against sustained failures
        .AddCircuitBreaker(new CircuitBreakerStrategyOptions
        {
            FailureRatio = 0.5,
            MinimumThroughput = 10,
            SamplingDuration = TimeSpan.FromSeconds(30),
            BreakDuration = TimeSpan.FromSeconds(15),

            ShouldHandle = new PredicateBuilder()
                .Handle<HttpRequestException>()
                .Handle<TimeoutRejectedException>(),

            OnOpened = args =>
            {
                Console.WriteLine(
                    "Circuit OPENED stopping requests to certificate service");

                return ValueTask.CompletedTask;
            },

            OnClosed = args =>
            {
                Console.WriteLine(
                    "Circuit CLOSED certificate service recovered");

                return ValueTask.CompletedTask;
            }
        })

        // INNER: retry only transient failures
        .AddRetry(new RetryStrategyOptions
        {
            MaxRetryAttempts = 3,
            Delay = TimeSpan.FromMilliseconds(500),
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,

            ShouldHandle = new PredicateBuilder()
                .Handle<HttpRequestException>()
                .Handle<TimeoutRejectedException>(),

            OnRetry = args =>
            {
                Console.WriteLine(
                    $"Retry #{args.AttemptNumber} after " +
                    $"{args.RetryDelay.TotalMilliseconds:F0} ms " +
                    $"({args.Outcome.Exception?.GetType().Name})");

                return ValueTask.CompletedTask;
            }
        });
});
builder.Services.AddControllers();

builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;

    options.ApiVersionReader = new UrlSegmentApiVersionReader();
})
.AddMvc()
.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
    options.SubstituteApiVersionInUrl = true;
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Hybrid Cache
builder.Services.AddHybridCache(options =>
{
    options.DefaultEntryOptions = new HybridCacheEntryOptions
    {
        Expiration = TimeSpan.FromMinutes(10),
        LocalCacheExpiration = TimeSpan.FromMinutes(2)
    };
});

// Database
builder.Services.AddDbContext<TmsDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// Dependency Injection
builder.Services.AddScoped<ICourseService, CourseService>();

builder.Services.AddScoped<ICourseService>(sp =>
{
    var inner = sp.GetRequiredService<CourseService>();
    var cache = sp.GetRequiredService<HybridCache>();

    return new CachedCourseService(inner, cache);
});

var app = builder.Build();

app.UseSwagger();

app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "TmsApi v1");
    options.SwaggerEndpoint("/swagger/v2/swagger.json", "TmsApi v2");
});

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();


// ============================================================
// M7 SESSION 4 - LAB FAKE CERTIFICATE SERVICE
// ============================================================

var attempts = 0;

app.MapPost("/fake/certificates", async () =>
{
    var n = Interlocked.Increment(ref attempts);

    if (n % 7 == 0)
    {
        // Simulate a downstream service that hangs.
        await Task.Delay(TimeSpan.FromSeconds(20));

        return Results.Ok(new
        {
            Status = "issued",
            Attempt = n
        });
    }

    if (n % 3 != 0)
    {
        // Simulate a transient failure.
        return Results.StatusCode(
            StatusCodes.Status503ServiceUnavailable);
    }

    if (n % 11 == 0)
    {
        // Simulate a non-transient failure.
        // Polly should NOT retry this.
        return Results.BadRequest(new
        {
            error = "validation_failed"
        });
    }

    // Successful request
    return Results.Ok(new
    {
        Status = "issued",
        Attempt = n
    });
})
.WithTags("lab-fixtures");

app.Run();