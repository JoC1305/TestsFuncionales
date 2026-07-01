using Api.Infrastructure.Data;
using FluentValidation;

var builder = WebApplication.CreateBuilder(args);

// 1. Integración de Aspire para DbContext SQL Server
builder.AddSqlServerDbContext<ApplicationDbContext>("bd");

// 2. Registrar FluentValidation
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi(); // OpenAPI de .NET 10

var app = builder.Build();

// 3. Inicializar base de datos y correr seeds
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

// 4. Mapear Controladores del API
app.MapControllers();

app.Run();
