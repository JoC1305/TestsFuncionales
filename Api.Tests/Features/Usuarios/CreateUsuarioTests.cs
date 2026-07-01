using System.Net;
using System.Net.Http.Json;
using Api.Features.Usuarios.CreateUsuario;
using Api.Tests.Factories;
using Api.Tests.Configuration;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using Shouldly;

namespace Api.Tests.Features.Usuarios;

[TestFixture]
public class CreateUsuarioTests : IntegrationTestBase
{
    [Test]
    public async Task MediatR_CreateUsuario_WithValidData_ShouldCreateUsuario()
    {
        // Arrange
        var command = UsuarioFactory.CreateCommand();

        // Act
        var resultId = await Sender.Send(command);

        // Assert
        resultId.ShouldNotBe(Guid.Empty);

        var userInDb = await ExecuteDbContextAsync(async db =>
            await db.Usuarios.FirstOrDefaultAsync(u => u.Id == resultId)
        );

        userInDb.ShouldNotBeNull();
        userInDb.Nombre.ShouldBe(command.Nombre);
        userInDb.Apellido.ShouldBe(command.Apellido);
        userInDb.Email.Value.ShouldBe(command.Email);
    }

    [Test]
    public void MediatR_CreateUsuario_WithInvalidData_ShouldThrowValidationException()
    {
        // Arrange
        var command = UsuarioFactory.CreateCommand(nombre: "", email: "invalid-email");

        // Act & Assert
        Should.ThrowAsync<ValidationException>(async () => await Sender.Send(command));
    }

    [Test]
    public async Task Http_CreateUsuario_WithValidData_ShouldReturnCreated()
    {
        // Arrange
        var command = UsuarioFactory.CreateCommand();

        // Act
        var response = await HttpClient.PostAsJsonAsync("/api/usuarios", command);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        var createdId = await response.Content.ReadFromJsonAsync<Guid>();
        createdId.ShouldNotBe(Guid.Empty);

        var userInDb = await ExecuteDbContextAsync(async db =>
            await db.Usuarios.FirstOrDefaultAsync(u => u.Id == createdId)
        );

        userInDb.ShouldNotBeNull();
        userInDb.Nombre.ShouldBe(command.Nombre);
        userInDb.Apellido.ShouldBe(command.Apellido);
        userInDb.Email.Value.ShouldBe(command.Email);
    }

    [Test]
    public async Task Http_CreateUsuario_WithInvalidData_ShouldReturnBadRequestWithErrors()
    {
        // Arrange
        var command = UsuarioFactory.CreateCommand(nombre: "", apellido: "", email: "email-invalido");

        // Act
        var response = await HttpClient.PostAsJsonAsync("/api/usuarios", command);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problemDetails.ShouldNotBeNull();
        problemDetails.Title.ShouldBe("Validation Error");
        problemDetails.Status.ShouldBe(400);

        problemDetails.Extensions.ShouldNotBeNull();
        problemDetails.Extensions.ContainsKey("errors").ShouldBeTrue();
    }

    // --- Edge Cases ---

    [Test]
    public async Task MediatR_CreateUsuario_WithNombreExactly100Characters_ShouldSucceed()
    {
        // Arrange
        var longNombre = new string('a', 100);
        var command = UsuarioFactory.CreateCommand(nombre: longNombre);

        // Act
        var resultId = await Sender.Send(command);

        // Assert
        resultId.ShouldNotBe(Guid.Empty);
        var userInDb = await ExecuteDbContextAsync(async db =>
            await db.Usuarios.FirstOrDefaultAsync(u => u.Id == resultId)
        );
        userInDb.ShouldNotBeNull();
        userInDb.Nombre.ShouldBe(longNombre);
    }

    [Test]
    public void MediatR_CreateUsuario_WithNombreExceeding100Characters_ShouldThrowValidationException()
    {
        // Arrange
        var tooLongNombre = new string('a', 101);
        var command = UsuarioFactory.CreateCommand(nombre: tooLongNombre);

        // Act & Assert
        Should.ThrowAsync<ValidationException>(async () => await Sender.Send(command));
    }

    [Test]
    public async Task MediatR_CreateUsuario_WithApellidoExactly100Characters_ShouldSucceed()
    {
        // Arrange
        var longApellido = new string('b', 100);
        var command = UsuarioFactory.CreateCommand(apellido: longApellido);

        // Act
        var resultId = await Sender.Send(command);

        // Assert
        resultId.ShouldNotBe(Guid.Empty);
        var userInDb = await ExecuteDbContextAsync(async db =>
            await db.Usuarios.FirstOrDefaultAsync(u => u.Id == resultId)
        );
        userInDb.ShouldNotBeNull();
        userInDb.Apellido.ShouldBe(longApellido);
    }

    [Test]
    public void MediatR_CreateUsuario_WithApellidoExceeding100Characters_ShouldThrowValidationException()
    {
        // Arrange
        var tooLongApellido = new string('b', 101);
        var command = UsuarioFactory.CreateCommand(apellido: tooLongApellido);

        // Act & Assert
        Should.ThrowAsync<ValidationException>(async () => await Sender.Send(command));
    }

    [Test]
    public void MediatR_CreateUsuario_WithInvalidEmailFormat_ShouldThrowValidationException()
    {
        // Arrange
        var command = UsuarioFactory.CreateCommand(email: "invalidemailformat.com");

        // Act & Assert
        Should.ThrowAsync<ValidationException>(async () => await Sender.Send(command));
    }
}
