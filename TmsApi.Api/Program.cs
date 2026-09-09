using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;
using Microsoft.AspNetCore.Identity;
using TmsApi.Domain.Entities;
using Asp.Versioning;

using TmsApi.Api.Hubs;
using TmsApi.Application.Services;
using TmsApi.Infrastructure.Persistence;
using TmsApi.Infrastructure.Services;

using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
var builder = WebApplication.CreateBuilder(args);

// ============================================================
// SERVICES
// ============================================================

builder.Services.AddControllers();

builder.Services.AddProblemDetails();

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-XSRF-TOKEN";
});

builder.Services.AddSignalR();

// ============================================================
// CORS
// ============================================================

// Load allowed origins from configuration
var configuredOrigins = builder.Configuration
    .GetSection("AllowedOrigins")
    .Get<string[]>() ?? [];

// Make sure the Angular development ports are allowed.
var allowedOrigins = configuredOrigins
    .Append("http://localhost:4200")
    .Append("http://localhost:59326")
    .Append("http://localhost:59553")
    .Distinct()
    .ToArray();

// Register named CORS policy
builder.Services.AddCors(options =>
{
    options.AddPolicy("TmsClient", policy =>
    {
        policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            .SetPreflightMaxAge(
                TimeSpan.FromMinutes(10)
            );
    });
});

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen();

// ============================================================
// HTTP CLIENT
// ============================================================

builder.Services.AddHttpClient();

// ============================================================
// POLLY RESILIENCE PIPELINE
// ============================================================

builder.Services.AddResiliencePipeline(
    "certificate-api",
    pipeline =>
    {
        pipeline
            .AddTimeout(
                TimeSpan.FromSeconds(5)
            )

            .AddCircuitBreaker(
                new CircuitBreakerStrategyOptions
                {
                    FailureRatio = 0.5,

                    MinimumThroughput = 10,

                    SamplingDuration =
                        TimeSpan.FromSeconds(30),

                    BreakDuration =
                        TimeSpan.FromSeconds(15),

                    ShouldHandle =
                        new PredicateBuilder()
                            .Handle<HttpRequestException>()
                            .Handle<TimeoutRejectedException>(),

                    OnOpened = args =>
                    {
                        Console.WriteLine(
                            "Circuit OPENED - certificate service is failing."
                        );

                        return ValueTask.CompletedTask;
                    },

                    OnClosed = args =>
                    {
                        Console.WriteLine(
                            "Circuit CLOSED - certificate service recovered."
                        );

                        return ValueTask.CompletedTask;
                    }
                }
            )

            .AddRetry(
                new RetryStrategyOptions
                {
                    MaxRetryAttempts = 3,

                    Delay =
                        TimeSpan.FromMilliseconds(500),

                    BackoffType =
                        DelayBackoffType.Exponential,

                    UseJitter = true,

                    ShouldHandle =
                        new PredicateBuilder()
                            .Handle<HttpRequestException>()
                            .Handle<TimeoutRejectedException>(),

                    OnRetry = args =>
                    {
                        Console.WriteLine(
                            $"Retry #{args.AttemptNumber} " +
                            $"after {args.RetryDelay.TotalMilliseconds:F0} ms " +
                            $"because of " +
                            $"{args.Outcome.Exception?.GetType().Name}"
                        );

                        return ValueTask.CompletedTask;
                    }
                }
            );
    }
);

// ============================================================
// API VERSIONING
// ============================================================

builder.Services
    .AddApiVersioning(options =>
    {
        options.DefaultApiVersion =
            new ApiVersion(1, 0);

        options.AssumeDefaultVersionWhenUnspecified =
            true;

        options.ReportApiVersions =
            true;

        options.ApiVersionReader =
            new UrlSegmentApiVersionReader();
    })
    .AddMvc()
    .AddApiExplorer(options =>
    {
        options.GroupNameFormat =
            "'v'VVV";

        options.SubstituteApiVersionInUrl =
            true;
    });

// ============================================================
// HYBRID CACHE
// ============================================================

builder.Services.AddHybridCache(
    options =>
    {
        options.DefaultEntryOptions =
            new HybridCacheEntryOptions
            {
                Expiration =
                    TimeSpan.FromMinutes(10),

                LocalCacheExpiration =
                    TimeSpan.FromMinutes(2)
            };
    }
);

// ============================================================
// DATABASE
// ============================================================

builder.Services.AddDbContext<TmsDbContext>(
    options =>
        options.UseNpgsql(
            builder.Configuration
                .GetConnectionString(
                    "DefaultConnection"
                )
        )
);

// ============================================================
// ASP.NET CORE IDENTITY
// ============================================================

builder.Services
    .AddIdentityCore<TmsUser>(options =>
    {
        // Password requirements
        options.Password.RequiredLength = 12;
        options.Password.RequireUppercase = true;
        options.Password.RequireDigit = true;
        options.Password.RequireNonAlphanumeric = true;

        // Account lockout
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan =
            TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<TmsDbContext>();


builder.Services.AddScoped<TokenService>();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme =
        JwtBearerDefaults.AuthenticationScheme;

    options.DefaultChallengeScheme =
        JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,

        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],

        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(
                builder.Configuration["Jwt:Key"]!))
    };
});
// ============================================================
// DEPENDENCY INJECTION
// ============================================================

// Course service
builder.Services.AddScoped<
    ICourseService,
    CourseService
>();

// Cached course service
builder.Services.AddScoped<ICourseService>(
    sp =>
    {
        var inner =
            sp.GetRequiredService<CourseService>();

        var cache =
            sp.GetRequiredService<HybridCache>();

        return new CachedCourseService(
            inner,
            cache
        );
    }
);

// Certificate service
builder.Services.AddScoped<
    ICertificateService,
    CertificateService
>();

// ============================================================
// BUILD APPLICATION
// ============================================================

var app = builder.Build();

// ============================================================
// MIDDLEWARE
// ============================================================

// Exception handling
app.UseExceptionHandler();

// Required for ProblemDetails status-code responses
app.UseStatusCodePages();

app.UseRouting();

app.UseCors("TmsClient");

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

// ============================================================
// XSRF TOKEN COOKIE
// ============================================================

app.Use(async (context, next) =>
{
    if (context.Request.Cookies.ContainsKey("tms_auth"))
    {
        var antiforgery =
            context.RequestServices
                .GetRequiredService<IAntiforgery>();

        var tokens =
            antiforgery.GetAndStoreTokens(context);

        context.Response.Cookies.Append(
            "XSRF-TOKEN",
            tokens.RequestToken!,
            new CookieOptions
            {
                HttpOnly = false,

                Secure =
                    !app.Environment.IsDevelopment(),

                SameSite =
                    SameSiteMode.Strict
            }
        );
    }

    await next(context);
});

// ============================================================
// SWAGGER
// ============================================================

app.UseSwagger();

app.UseSwaggerUI(
    options =>
    {
        options.SwaggerEndpoint(
            "/swagger/v1/swagger.json",
            "TmsApi v1"
        );

        options.SwaggerEndpoint(
            "/swagger/v2/swagger.json",
            "TmsApi v2"
        );
    }
);

// ============================================================
// ENDPOINTS
// ============================================================

app.MapControllers();

// ============================================================
// SIGNALR
// ============================================================

app.MapHub<EnrollmentHub>(
    "/hubs/enrollments"
)
.RequireCors("TmsClient");

// ============================================================
// M7 SESSION 4
// FAKE CERTIFICATE DOWNSTREAM SERVICE
// ============================================================

var attempts = 0;

app.MapPost(
    "/fake/certificates",
    async () =>
    {
        var n =
            Interlocked.Increment(
                ref attempts
            );

        // Every 7th request hangs for 20 seconds.
        if (n % 7 == 0)
        {
            await Task.Delay(
                TimeSpan.FromSeconds(20)
            );

            return Results.Ok(
                new
                {
                    Status = "issued",
                    Attempt = n
                }
            );
        }

        // Requests that aren't divisible by 3
        // simulate transient failures.
        if (n % 3 != 0)
        {
            return Results.StatusCode(
                StatusCodes
                    .Status503ServiceUnavailable
            );
        }

        // Every 11th request simulates
        // a permanent validation failure.
        if (n % 11 == 0)
        {
            return Results.BadRequest(
                new
                {
                    error =
                        "validation_failed"
                }
            );
        }

        // Successful request.
        return Results.Ok(
            new
            {
                Status = "issued",
                Attempt = n
            }
        );
    }
)
.WithTags("lab-fixtures");

// ============================================================
// RUN
// ============================================================

app.Run();