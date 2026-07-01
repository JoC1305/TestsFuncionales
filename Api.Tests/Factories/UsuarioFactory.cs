using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Api.Features.Usuarios.CreateUsuario;
using Bogus;

namespace Api.Tests.Factories;

public static class UsuarioFactory
{
    public static CreateUsuarioCommand CreateCommand(
        string? nombre = null,
        string? apellido = null,
        string? email = null
    )
    {
        var faker = new Faker("es");
        return new CreateUsuarioCommand(
            nombre ?? faker.Name.FirstName(),
            apellido ?? faker.Name.LastName(),
            email ?? faker.Internet.Email()
        );
    }

    public static Usuario CreateEntity(
        string? nombre = null,
        string? apellido = null,
        string? email = null
    )
    {
        var faker = new Faker("es");
        return new Usuario(
            Guid.NewGuid(),
            nombre ?? faker.Name.FirstName(),
            apellido ?? faker.Name.LastName(),
            Email.From(email ?? faker.Internet.Email())
        );
    }

    public static List<Usuario> CreateEntities(int count)
    {
        var list = new List<Usuario>();
        for (int i = 0; i < count; i++)
        {
            list.Add(CreateEntity());
        }
        return list;
    }
}
