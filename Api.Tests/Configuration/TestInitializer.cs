using Api.Infrastructure.Behaviors;
using Api.Infrastructure.Data;
using Aspire.Hosting.Testing;
using Aspire.Hosting;
using FluentValidation;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Respawn;
using System.ComponentModel;

namespace Api.Tests;

[SetUpFixture]
public class TestInitializer
{
    public static DistributedApplication App { get; private set; } = null!;
    public static string ConnectionString { get; private set; } = null!;
    public static IServiceProvider ServiceProvider { get; private set; } = null!;
    private static Respawner _respawner = null!;

    [OneTimeSetUp]
    public async Task GlobalSetup()
    {
        // 1. Iniciar Aspire AppHost
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Api_Tests_AppHost>();
        App = await appHost.BuildAsync();
        await App.StartAsync();

        // 2. Obtener cadena de conexión del recurso de base de datos 'bd'
        ConnectionString = await App.GetConnectionStringAsync("bd");

        // 3. Esperar a que la base de datos esté lista y acepte conexiones (evitar errores de handshake previos)
        await WaitForDatabaseReadyAsync(ConnectionString);

        // 4. Configurar ServiceProvider de pruebas para llamadas en-proceso de MediatR
        var services = new ServiceCollection();

        services.AddLogging();

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(ConnectionString, sqlServerOptions => 
                sqlServerOptions.EnableRetryOnFailure())
        );

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(ApplicationDbContext).Assembly);
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(TimerBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddValidatorsFromAssembly(typeof(ApplicationDbContext).Assembly);

        ServiceProvider = services.BuildServiceProvider();

        // 5. Asegurar la creación del esquema de BD
        using var scope = ServiceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.Database.EnsureCreatedAsync();

        // 6. Configurar Respawn para limpieza rápida de tablas
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(
            connection,
            new RespawnerOptions
            {
                DbAdapter = DbAdapter.SqlServer,
                TablesToIgnore = ["__EFMigrationsHistory"]
            }
        );
    }

    [OneTimeTearDown]
    public async Task GlobalTearDown()
    {
        if (ServiceProvider is IDisposable disposable)
        {
            disposable.Dispose();
        }

        if (App != null)
        {
            await App.DisposeAsync();
        }
    }

    public static async Task ResetDatabaseAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await _respawner.ResetAsync(connection);
    }

    private static async Task WaitForDatabaseReadyAsync(string connectionString)
    {
        var retries = 15;
        var delay = TimeSpan.FromSeconds(2);
        for (int i = 0; i < retries; i++)
        {
            try
            {
                await using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();
                return; // Conexión exitosa
            }
            catch (Exception ex) when (ex is SqlException || ex is InvalidOperationException || ex is Win32Exception)
            {
                if (i == retries - 1)
                {
                    throw; // Lanzar si falla en el último intento
                }
                await Task.Delay(delay);
            }
        }
    }
}
