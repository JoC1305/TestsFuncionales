using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Bogus;
using Microsoft.EntityFrameworkCore;

namespace Api.Infrastructure.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(ApplicationDbContext context)
    {
        // En entornos locales de Aspire, EnsureCreated crea el esquema si no existe
        await context.Database.EnsureCreatedAsync();

        if (await context.Usuarios.AnyAsync())
        {
            return; // Ya existen datos
        }

        // Bogus para generación de datos
        var faker = new Faker<Usuario>("es")
            .CustomInstantiator(f => new Usuario(
                Guid.NewGuid(),
                f.Name.FirstName(),
                f.Name.LastName(),
                Email.From(f.Internet.Email(f.Name.FirstName(), f.Name.LastName()))
            ));

        var usuarios = faker.Generate(20);

        context.Usuarios.AddRange(usuarios);
        await context.SaveChangesAsync();
    }
}
