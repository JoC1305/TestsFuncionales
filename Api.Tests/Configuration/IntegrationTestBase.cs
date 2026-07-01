using Api.Infrastructure.Data;
using Aspire.Hosting.Testing;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Api.Tests.Configuration;

public abstract class IntegrationTestBase
{
    protected IServiceScope Scope { get; private set; } = null!;
    protected ISender Sender { get; private set; } = null!;
    protected HttpClient HttpClient { get; private set; } = null!;

    [SetUp]
    public async Task SetUp()
    {
        // Reiniciar la base de datos a su estado limpio usando Respawn
        await TestInitializer.ResetDatabaseAsync();

        // Crear un scope de DI para el test actual (MediatR/DbContext)
        Scope = TestInitializer.ServiceProvider.CreateScope();
        Sender = Scope.ServiceProvider.GetRequiredService<ISender>();

        // Crear cliente HTTP apuntando a la API levantada por Aspire
        HttpClient = TestInitializer.App.CreateHttpClient("api");
    }

    [TearDown]
    public void TearDown()
    {
        Scope?.Dispose();
        HttpClient?.Dispose();
    }

    // Método auxiliar para interactuar con la base de datos directamente
    protected async Task ExecuteDbContextAsync(Func<ApplicationDbContext, Task> action)
    {
        using var scope = TestInitializer.ServiceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await action(context);
    }

    // Método auxiliar para consultar de la base de datos con retorno de valor
    protected async Task<T> ExecuteDbContextAsync<T>(Func<ApplicationDbContext, Task<T>> action)
    {
        using var scope = TestInitializer.ServiceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await action(context);
    }
}
