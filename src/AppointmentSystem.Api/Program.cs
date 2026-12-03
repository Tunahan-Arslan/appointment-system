using AppointmentSystem.Api.Common.Errors;
using AppointmentSystem.Api.Common.OpenApi;
using AppointmentSystem.Api.Data;
using System.Text.Json.Serialization;
using AppointmentSystem.Api.Common;
using AppointmentSystem.Api.Features.Appointments;
using AppointmentSystem.Api.Features.Auth;
using AppointmentSystem.Api.Features.Demo;
using AppointmentSystem.Api.Features.Services;
using AppointmentSystem.Api.Features.Staff;
using AppointmentSystem.Api.Notifications;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>((serviceProvider, options) =>
{
    // Read lazily from IConfiguration so tests can override the connection string.
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var connectionString = configuration.GetConnectionString("AppointmentSystem")
        ?? throw new InvalidOperationException(
            "Connection string 'AppointmentSystem' is missing. " +
            "Set it with: dotnet user-secrets set \"ConnectionStrings:AppointmentSystem\" \"<value>\"");
    options.UseSqlServer(connectionString);
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddAuthFeature();
BusinessCalendar.AddBusinessCalendar(builder.Services);
builder.Services.AddScoped<ServiceCatalog>();
builder.Services.AddScoped<StaffDirectory>();
builder.Services.AddScoped<AppointmentService>();
builder.Services.AddNotifications(); // mock WhatsApp sender by default (D-53)
builder.Services.AddOptions<DemoDataOptions>().BindConfiguration(DemoDataOptions.SectionName);
builder.Services.AddScoped<DemoDataSeeder>();

builder.Services.AddControllers()
    // Enums as names in JSON ("Monday" instead of 1). Numbers are still accepted as input.
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AppExceptionHandler>();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
builder.Services.AddReverseProxySupport();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    // Docker Compose sets Database:MigrateOnStartup=true (D-48). In development migrations stay a manual
    // `dotnet ef database update`, so a schema change is never applied by accident.
    if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
    {
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    // Create the first admin from configuration if there is none yet.
    await scope.ServiceProvider.GetRequiredService<AdminSeeder>().SeedAsync();

    // Optional sample data, off by default; only fills a database without any services (D-55).
    if (app.Configuration.GetValue<bool>(DemoDataSeeder.EnabledKey))
    {
        await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync();
    }
}

// First, so everything after it (rate limiter, logging) sees the real client IP. Only trusted proxies count (D-49).
app.UseForwardedHeaders();

// Unhandled exceptions and empty error responses become RFC 9457 ProblemDetails JSON.
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();        // /openapi/v1.json
    app.UseSwaggerUI(options =>               // /swagger
        options.SwaggerEndpoint("/openapi/v1.json", "Appointment System API v1"));
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapHealthChecks("/api/health").AllowAnonymous(); // "Healthy" (200) or "Unhealthy" (503), D-51

app.Run();

// Makes the auto-generated Program class visible to WebApplicationFactory in the tests.
public partial class Program;
