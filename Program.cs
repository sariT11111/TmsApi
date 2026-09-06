using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

using Tms.Api.Filters;
using TmsApi.Api.Hubs;
using TmsApi.Data;
using TmsApi.Domain.Entities;
using TmsApi.Services;

var builder = WebApplication.CreateBuilder(args);

// ============================================
// SERVICE REGISTRATION
// ============================================

builder.Services.AddSignalR();

builder.Services.AddOpenApi();

// ============================================
// COURSE SERVICE
// ============================================

builder.Services.AddScoped<ICourseService, CourseService>();

// ============================================
// VALIDATE SERVICE SCOPES
// ============================================

builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = true;
});

// ============================================
// CONTROLLERS + GLOBAL FILTER
// ============================================

builder.Services.AddControllers(options =>
{
    options.Filters.Add<AuditLogFilter>();
});
builder.Services.AddProblemDetails();
// ============================================
// CORS
// ============================================

builder.Services.AddCors(options =>
{
    options.AddPolicy("AngularClient", policy =>
    {
        policy
           .WithOrigins(
    "http://localhost:4200",
    "http://localhost:59326"
)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

// ============================================
// API EXPLORER + SWAGGER
// ============================================

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen();

// ============================================
// AUTHENTICATION & AUTHORIZATION
// ============================================

builder.Services
    .AddAuthentication("Demo")
    .AddScheme<
        AuthenticationSchemeOptions,
        DemoAuthenticationHandler
    >(
        "Demo",
        null
    );

builder.Services.AddAuthorization();

// ============================================
// CUSTOM SERVICES
// ============================================

builder.Services.AddScoped<
    IEnrollmentService,
    EnrollmentService
>();

builder.Services.AddSingleton<EnrollmentWorker>();

// ============================================
// PAYMENT CONFIGURATION
// ============================================

builder.Services
    .AddOptions<PaymentOptions>()
    .BindConfiguration("Payments")
    .ValidateDataAnnotations()
    .ValidateOnStart();

// ============================================
// DATABASE CONTEXT
// ============================================

builder.Services.AddDbContext<TmsDbContext>(options =>
{
    options
        .UseNpgsql(
            builder.Configuration.GetConnectionString(
                "TmsDatabase"
            )
        )
        .LogTo(
            Console.WriteLine,
            LogLevel.Information
        )
        .EnableSensitiveDataLogging();
});

// ============================================
// BUILD APPLICATION
// ============================================

var app = builder.Build();

// ============================================
// MIDDLEWARE PIPELINE
// ============================================

// Request logging middleware
app.UseMiddleware<RequestLoggingMiddleware>();

// Exception handling
app.UseExceptionHandler(_ => { });

app.UseStatusCodePages();
// HTTPS redirection disabled for development
// app.UseHttpsRedirection();

// Routing
app.UseRouting();

// ============================================
// CORS
// IMPORTANT:
// CORS must run before authentication
// and authorization.
// ============================================

app.UseCors("AngularClient");

// ============================================
// AUTHENTICATION
// ============================================

app.UseAuthentication();

// ============================================
// AUTHORIZATION
// ============================================

app.UseAuthorization();

// ============================================
// SIGNALR HUB
// ============================================

app.MapHub<EnrollmentHub>(
    "/hubs/enrollments"
).RequireCors("AngularClient");

// ============================================
// CONTROLLERS
// ============================================

app.MapControllers();

// ============================================
// WORKER SMOKE TEST
// ============================================

app.MapGet(
    "/api/enrollments/worker-smoke",
    (EnrollmentWorker worker) =>
    {
        worker.ProcessBatch();

        return Results.Ok("processed");
    }
);

// ============================================
// LOG SMOKE TEST
// ============================================

app.MapGet(
    "/api/enrollments/log-smoke",
    async (IEnrollmentService service) =>
    {
        var first =
            await service.EnrollAsync(
                "S-001",
                "CS-101"
            );

        var duplicate =
            await service.EnrollAsync(
                "S-001",
                "CS-101"
            );

        var missing =
            await service.GetByIdAsync(
                "missing-id"
            );

        var deleted =
            await service.DeleteAsync(
                first.Id
            );

        var deleteMissing =
            await service.DeleteAsync(
                "missing-id"
            );

        return Results.Ok(new
        {
            first,
            duplicate,
            missing,
            deleted,
            deleteMissing
        });
    }
);

// ============================================
// DEVELOPMENT ONLY
// ============================================

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();

    app.UseSwaggerUI();

    app.MapOpenApi();

    app.MapScalarApiReference();

    // ========================================
    // SEED DATABASE
    // ========================================

    using var scope =
        app.Services.CreateScope();

    var context =
        scope.ServiceProvider
            .GetRequiredService<TmsDbContext>();

    await DataSeeder.SeedAsync(context);
}

// ============================================
// RUN APPLICATION
// ============================================

app.Run();