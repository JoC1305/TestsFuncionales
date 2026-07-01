using System.Net;
using System.Net.Http.Json;
using Api.Features.Usuarios.UpdateUsuario;
using Api.Tests.Factories;
using Api.Tests.Configuration;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using Shouldly;

namespace Api.Tests.Features.Usuarios;

[TestFixture]
public class UpdateUsuarioTests : IntegrationTestBase
{
    // =========================================================================
    // --- MediatR Tests ---
    // =========================================================================

    [Test]
    public async Task MediatR_UpdateUsuario_WithValidData_ShouldUpdateUsuario()
    {
        // Arrange
        var user = UsuarioFactory.CreateEntity();
        await ExecuteDbContextAsync(async db =>
        {
            db.Usuarios.Add(user);
            await db.SaveChangesAsync();
        });

        var command = new UpdateUsuarioCommand(user.Id, "NuevoNombre", "NuevoApellido", "nuevo.email@example.com");

        // Act
        var result = await Sender.Send(command);

        // Assert
        result.ShouldBeTrue();

        var userInDb = await ExecuteDbContextAsync(async db =>
            await db.Usuarios.FirstOrDefaultAsync(u => u.Id == user.Id)
        );

        userInDb.ShouldNotBeNull();
        userInDb.Nombre.ShouldBe("NuevoNombre");
        userInDb.Apellido.ShouldBe("NuevoApellido");
        userInDb.Email.Value.ShouldBe("nuevo.email@example.com");
        userInDb.UpdatedAt.ShouldNotBeNull();
    }

    [Test]
    public async Task MediatR_UpdateUsuario_WithNonExistentId_ShouldReturnFalse()
    {
        // Arrange
        var command = new UpdateUsuarioCommand(Guid.NewGuid(), "Nombre", "Apellido", "email@example.com");

        // Act
        var result = await Sender.Send(command);

        // Assert
        result.ShouldBeFalse();
    }

    [Test]
    public void MediatR_UpdateUsuario_WithEmptyId_ShouldThrowValidationException()
    {
        // Arrange
        var command = new UpdateUsuarioCommand(Guid.Empty, "Nombre", "Apellido", "email@example.com");

        // Act & Assert
        Should.ThrowAsync<ValidationException>(async () => await Sender.Send(command));
    }

    [Test]
    public void MediatR_UpdateUsuario_WithInvalidData_ShouldThrowValidationException()
    {
        // Arrange
        var command = new UpdateUsuarioCommand(Guid.NewGuid(), "", "Apellido", "email-invalido");

        // Act & Assert
        Should.ThrowAsync<ValidationException>(async () => await Sender.Send(command));
    }

    // =========================================================================
    // --- HTTP/API Tests ---
    // =========================================================================

    [Test]
    public async Task Http_UpdateUsuario_WithValidData_ShouldReturnNoContent()
    {
        // Arrange
        var user = UsuarioFactory.CreateEntity();
        await ExecuteDbContextAsync(async db =>
        {
            db.Usuarios.Add(user);
            await db.SaveChangesAsync();
        });

        var request = new UpdateUsuarioRequest("NuevoNombreHttp", "NuevoApellidoHttp", "http.nuevo@example.com");

        // Act
        var response = await HttpClient.PutAsJsonAsync($"/api/usuarios/{user.Id}", request);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var userInDb = await ExecuteDbContextAsync(async db =>
            await db.Usuarios.FirstOrDefaultAsync(u => u.Id == user.Id)
        );

        userInDb.ShouldNotBeNull();
        userInDb.Nombre.ShouldBe("NuevoNombreHttp");
        userInDb.Apellido.ShouldBe("NuevoApellidoHttp");
        userInDb.Email.Value.ShouldBe("http.nuevo@example.com");
    }

    [Test]
    public async Task Http_UpdateUsuario_WithNonExistentId_ShouldReturnNotFound()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var request = new UpdateUsuarioRequest("Nombre", "Apellido", "email@example.com");

        // Act
        var response = await HttpClient.PutAsJsonAsync($"/api/usuarios/{nonExistentId}", request);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Http_UpdateUsuario_WithInvalidData_ShouldReturnBadRequestWithErrors()
    {
        // Arrange
        var user = UsuarioFactory.CreateEntity();
        await ExecuteDbContextAsync(async db =>
        {
            db.Usuarios.Add(user);
            await db.SaveChangesAsync();
        });

        var request = new UpdateUsuarioRequest("", "", "invalid-email");

        // Act
        var response = await HttpClient.PutAsJsonAsync($"/api/usuarios/{user.Id}", request);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problemDetails.ShouldNotBeNull();
        problemDetails.Title.ShouldBe("Validation Error");
        problemDetails.Status.ShouldBe(400);
        problemDetails.Extensions.ShouldNotBeNull();
        problemDetails.Extensions.ContainsKey("errors").ShouldBeTrue();
    }

    // =========================================================================
    // --- Edge Cases ---
    // =========================================================================

    [Test]
    public async Task MediatR_UpdateUsuario_WithNombreExactly100Characters_ShouldSucceed()
    {
        // Arrange
        var user = UsuarioFactory.CreateEntity();
        await ExecuteDbContextAsync(async db =>
        {
            db.Usuarios.Add(user);
            await db.SaveChangesAsync();
        });

        var longNombre = new string('a', 100);
        var command = new UpdateUsuarioCommand(user.Id, longNombre, "Apellido", "email@example.com");

        // Act
        var result = await Sender.Send(command);

        // Assert
        result.ShouldBeTrue();
        var userInDb = await ExecuteDbContextAsync(async db =>
            await db.Usuarios.FirstOrDefaultAsync(u => u.Id == user.Id)
        );
        userInDb.ShouldNotBeNull();
        userInDb.Nombre.ShouldBe(longNombre);
    }

    [Test]
    public void MediatR_UpdateUsuario_WithNombreExceeding100Characters_ShouldThrowValidationException()
    {
        // Arrange
        var command = new UpdateUsuarioCommand(Guid.NewGuid(), new string('a', 101), "Apellido", "email@example.com");

        // Act & Assert
        Should.ThrowAsync<ValidationException>(async () => await Sender.Send(command));
    }
}
