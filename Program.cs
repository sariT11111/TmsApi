using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Tms.Api.Filters;              // ← For AuditLogFilter
using TmsApi.Data;                  // ← For DataSeeder
using TmsApi.Domain.Entities;
using TmsApi.Services;
using Scalar.AspNetCore;
var builder = WebApplication.CreateBuilder(args);

// ============================================
// SERVICE REGISTRATION
// ============================================
builder.Services.AddOpenApi();
// Register Course Service
builder.Services.AddScoped<ICourseService, CourseService>();

// Validate service scopes on build
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = true;
});

// ============================================
// REGISTER CONTROLLERS WITH GLOBAL FILTER
// ============================================
builder.Services.AddControllers(options =>
{
    options.Filters.Add<AuditLogFilter>();  // ← ADD THIS LINE
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
// ============================================
// AUTHENTICATION & AUTHORIZATION
// ============================================

builder.Services
    .AddAuthentication("Demo")
    .AddScheme<AuthenticationSchemeOptions, DemoAuthenticationHandler>("Demo", null);

builder.Services.AddAuthorization();

// ============================================
// CUSTOM SERVICES
// ============================================

builder.Services.AddScoped<IEnrollmentService, EnrollmentService>();
builder.Services.AddSingleton<EnrollmentWorker>();

// ============================================
// CONFIGURATION
// ============================================

builder.Services.AddOptions<PaymentOptions>()
    .BindConfiguration("Payments")
    .ValidateDataAnnotations()
    .ValidateOnStart();

// ============================================
// DATABASE CONTEXT
// ============================================

builder.Services.AddDbContext<TmsDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("TmsDatabase"))
        .LogTo(Console.WriteLine, LogLevel.Information)
        .EnableSensitiveDataLogging());

// ============================================
// BUILD THE APPLICATION
// ============================================

var app = builder.Build();

// ============================================
// MIDDLEWARE PIPELINE
// ============================================

// Request logging middleware (must be first)
app.UseMiddleware<RequestLoggingMiddleware>();

// Exception handling
app.UseExceptionHandler(_ => { });

// HTTPS redirection
//app.UseHttpsRedirection();

// Routing
app.UseRouting();

// Authentication & Authorization
app.UseAuthentication();
app.UseAuthorization();

// Map controllers
app.MapControllers();

// ============================================
// TEST ENDPOINTS (Development only)
// ============================================

// Worker smoke test
app.MapGet("/api/enrollments/worker-smoke", (EnrollmentWorker worker) =>
{
    worker.ProcessBatch();
    return Results.Ok("processed");
});

// Log smoke test
app.MapGet("/api/enrollments/log-smoke", async (IEnrollmentService service) =>
{
    var first = await service.EnrollAsync("S-001", "CS-101");
    var duplicate = await service.EnrollAsync("S-001", "CS-101");
    var missing = await service.GetByIdAsync("missing-id");
    var deleted = await service.DeleteAsync(first.Id);
    var deleteMissing = await service.DeleteAsync("missing-id");

    return Results.Ok(new
    {
        first,
        duplicate,
        missing,
        deleted,
        deleteMissing
    });
});

// ============================================
// SEED DATABASE ON STARTUP (Development only)
// ============================================

// ✅ USE ONLY THIS - Remove the manual seeding block above!
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
app.MapOpenApi();              // ← ADD THIS
    app.MapScalarApiReference(); 
    using var scope = app.Services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<TmsDbContext>();

    await DataSeeder.SeedAsync(context);
}
// ============================================
// RUN THE APPLICATION
// ============================================
app.MapControllers();
app.Run();
