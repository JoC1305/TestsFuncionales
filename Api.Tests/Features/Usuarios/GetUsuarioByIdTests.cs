using System.Net;
using System.Net.Http.Json;
using Api.Features.Usuarios.GetUsuarioById;
using Api.Tests.Factories;
using Api.Tests.Configuration;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using NUnit.Framework;
using Shouldly;

namespace Api.Tests.Features.Usuarios;

[TestFixture]
public class GetUsuarioByIdTests : IntegrationTestBase
{
    // =========================================================================
    // --- MediatR Tests ---
    // =========================================================================

    [Test]
    public async Task MediatR_GetUsuarioById_WithValidId_ShouldReturnUser()
    {
        // Arrange
        var user = UsuarioFactory.CreateEntity();
        await ExecuteDbContextAsync(async db =>
        {
            db.Usuarios.Add(user);
            await db.SaveChangesAsync();
        });

        var query = new GetUsuarioByIdQuery(user.Id);

        // Act
        var result = await Sender.Send(query);

        // Assert
        result.ShouldNotBeNull();
        result.Id.ShouldBe(user.Id);
        result.Nombre.ShouldBe(user.Nombre);
        result.Apellido.ShouldBe(user.Apellido);
        result.Email.ShouldBe(user.Email.Value);
    }

    [Test]
    public async Task MediatR_GetUsuarioById_WithNonExistentId_ShouldReturnNull()
    {
        // Arrange
        var query = new GetUsuarioByIdQuery(Guid.NewGuid());

        // Act
        var result = await Sender.Send(query);

        // Assert
        result.ShouldBeNull();
    }

    [Test]
    public void MediatR_GetUsuarioById_WithEmptyId_ShouldThrowValidationException()
    {
        // Arrange
        var query = new GetUsuarioByIdQuery(Guid.Empty);

        // Act & Assert
        Should.ThrowAsync<ValidationException>(async () => await Sender.Send(query));
    }

    // =========================================================================
    // --- HTTP/API Tests ---
    // =========================================================================

    [Test]
    public async Task Http_GetUsuarioById_WithValidId_ShouldReturnOkWithUser()
    {
        // Arrange
        var user = UsuarioFactory.CreateEntity();
        await ExecuteDbContextAsync(async db =>
        {
            db.Usuarios.Add(user);
            await db.SaveChangesAsync();
        });

        // Act
        var response = await HttpClient.GetAsync($"/api/usuarios/{user.Id}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var result = await response.Content.ReadFromJsonAsync<UsuarioDto>();
        result.ShouldNotBeNull();
        result.Id.ShouldBe(user.Id);
        result.Nombre.ShouldBe(user.Nombre);
        result.Apellido.ShouldBe(user.Apellido);
        result.Email.ShouldBe(user.Email.Value);
    }

    [Test]
    public async Task Http_GetUsuarioById_WithNonExistentId_ShouldReturnNotFound()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await HttpClient.GetAsync($"/api/usuarios/{nonExistentId}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Http_GetUsuarioById_WithEmptyId_ShouldReturnBadRequest()
    {
        // Act
        var response = await HttpClient.GetAsync($"/api/usuarios/{Guid.Empty}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problemDetails.ShouldNotBeNull();
        problemDetails.Title.ShouldBe("Validation Error");
        problemDetails.Status.ShouldBe(400);
    }
}
