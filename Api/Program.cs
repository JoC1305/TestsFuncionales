using Api.Infrastructure.Behaviors;
using Api.Infrastructure.Data;
using Api.Infrastructure.Exceptions;
using FluentValidation;

var builder = WebApplication.CreateBuilder(args);

// 1. Integración de Aspire para DbContext SQL Server
builder.AddSqlServerDbContext<ApplicationDbContext>("bd");

// 2. Registrar MediatR y Pipeline Behaviors (Logging -> Timer -> Validación)
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly);
    cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
    cfg.AddOpenBehavior(typeof(TimerBehavior<,>));
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
});

// 3. Registrar FluentValidation
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);

// 4. Registrar Manejo Global de Excepciones
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi(); // OpenAPI de .NET 10

var app = builder.Build();

// 5. Usar el Middleware de Manejo de Excepciones
app.UseExceptionHandler();

// 6. Inicializar base de datos y correr seeds
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await DbInitializer.SeedAsync(context);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthorization();

// 7. Mapear Controladores del API
app.MapControllers();

app.Run();

// Hacemos visible la clase Program para los proyectos de pruebas (como WebApplicationFactory)
public partial class Program { }
