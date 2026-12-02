using AppointmentSystem.Api.Data;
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

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

// Unhandled exceptions and empty error responses become RFC 9457 ProblemDetails JSON.
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                         // /openapi/v1.json
    app.UseSwaggerUI(options =>               // /swagger
        options.SwaggerEndpoint("/openapi/v1.json", "Appointment System API v1"));
}

app.UseAuthorization();
app.MapControllers();

app.Run();

// Makes the auto-generated Program class visible to WebApplicationFactory in the tests.
public partial class Program;
