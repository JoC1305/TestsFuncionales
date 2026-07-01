using Api.Features.Usuarios.CreateUsuario;
using Api.Features.Usuarios.GetUsuarios;
using Api.Infrastructure.Data;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Integración de Base de Datos de Aspire con EF Core SqlServer
// Utiliza el nombre de la referencia "bd" configurada en AppHost
builder.AddSqlServerDbContext<ApplicationDbContext>("bd");

// 2. Registrar MediatR escaneando el ensamblado de la API
builder.Services.AddMediatR(cfg => 
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));

// 3. Registrar FluentValidation
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi(); // OpenAPI de .NET 10

var app = builder.Build();

// 4. Inicializar base de datos y generar semillas con Bogus
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await DbInitializer.SeedAsync(context);
}

// Configuración de OpenAPI
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthorization();

// 5. Mapear Endpoints de los Vertical Slices de Usuario
app.MapCreateUsuario();
app.MapGetUsuarios();

app.MapControllers();

app.Run();
