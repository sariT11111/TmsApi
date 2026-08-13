using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;
using TmsApi.Application.Services;
using TmsApi.Infrastructure.Persistence;
using TmsApi.Infrastructure.Services;
using Asp.Versioning;

var builder = WebApplication.CreateBuilder(args);

// ============================================================
// SERVICES
// ============================================================

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ============================================================
// HTTP CLIENT
// ============================================================

builder.Services.AddHttpClient();

// ============================================================
// POLLY RESILIENCE PIPELINE
// ============================================================

builder.Services.AddResiliencePipeline("certificate-api", pipeline =>
{
    pipeline

        // OUTER: timeout
        .AddTimeout(TimeSpan.FromSeconds(5))

        // MIDDLE: circuit breaker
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
                    "Circuit OPENED - certificate service is failing.");

                return ValueTask.CompletedTask;
            },

            OnClosed = args =>
            {
                Console.WriteLine(
                    "Circuit CLOSED - certificate service recovered.");

                return ValueTask.CompletedTask;
            }
        })

        // INNER: retry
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
                    $"Retry #{args.AttemptNumber} " +
                    $"after {args.RetryDelay.TotalMilliseconds:F0} ms " +
                    $"because of " +
                    $"{args.Outcome.Exception?.GetType().Name}");

                return ValueTask.CompletedTask;
            }
        });
});

// ============================================================
// API VERSIONING
// ============================================================

builder.Services
    .AddApiVersioning(options =>
    {
        options.DefaultApiVersion = new ApiVersion(1, 0);

        options.AssumeDefaultVersionWhenUnspecified = true;

        options.ReportApiVersions = true;

        options.ApiVersionReader =
            new UrlSegmentApiVersionReader();
    })
    .AddMvc()
    .AddApiExplorer(options =>
    {
        options.GroupNameFormat = "'v'VVV";

        options.SubstituteApiVersionInUrl = true;
    });

// ============================================================
// HYBRID CACHE
// ============================================================

builder.Services.AddHybridCache(options =>
{
    options.DefaultEntryOptions =
        new HybridCacheEntryOptions
        {
            Expiration = TimeSpan.FromMinutes(10),

            LocalCacheExpiration =
                TimeSpan.FromMinutes(2)
        };
});

// ============================================================
// DATABASE
// ============================================================

builder.Services.AddDbContext<TmsDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration
            .GetConnectionString("DefaultConnection")));

// ============================================================
// DEPENDENCY INJECTION
// ============================================================
builder.Services.AddHttpClient();
// Course service
builder.Services.AddScoped<ICourseService, CourseService>();

// Cached course service
builder.Services.AddScoped<ICourseService>(sp =>
{
    var inner = sp.GetRequiredService<CourseService>();

    var cache =
        sp.GetRequiredService<HybridCache>();

    return new CachedCourseService(
        inner,
        cache);
});

// Certificate service
builder.Services.AddScoped<ICertificateService, CertificateService>();

// ============================================================
// APPLICATION
// ============================================================

var app = builder.Build();

// ============================================================
// SWAGGER
// ============================================================

app.UseSwagger();

app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint(
        "/swagger/v1/swagger.json",
        "TmsApi v1");

    options.SwaggerEndpoint(
        "/swagger/v2/swagger.json",
        "TmsApi v2");
});

// ============================================================
// MIDDLEWARE
// ============================================================

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

// ============================================================
// M7 SESSION 4
// FAKE CERTIFICATE DOWNSTREAM SERVICE
// ============================================================

var attempts = 0;

app.MapPost("/fake/certificates", async () =>
{
    var n = Interlocked.Increment(
        ref attempts);

    // Every 7th request hangs for 20 seconds.
    if (n % 7 == 0)
    {
        await Task.Delay(
            TimeSpan.FromSeconds(20));

        return Results.Ok(new
        {
            Status = "issued",
            Attempt = n
        });
    }

    // Requests that aren't divisible by 3
    // simulate transient failures.
    if (n % 3 != 0)
    {
        return Results.StatusCode(
            StatusCodes.Status503ServiceUnavailable);
    }

    // Every 11th request simulates
    // a permanent validation failure.
    if (n % 11 == 0)
    {
        return Results.BadRequest(new
        {
            error = "validation_failed"
        });
    }

    // Successful request.
    return Results.Ok(new
    {
        Status = "issued",
        Attempt = n
    });
})
.WithTags("lab-fixtures");

// ============================================================
// RUN
// ============================================================

app.Run();