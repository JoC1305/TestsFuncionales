using System.Net;
using System.Net.Http.Json;
using Api.Features.Usuarios.DeleteUsuario;
using Api.Features.Usuarios.GetUsuarioById;
using Api.Features.Usuarios.GetUsuarios;
using Api.Tests.Factories;
using Api.Tests.Configuration;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using Shouldly;

namespace Api.Tests.Features.Usuarios;

[TestFixture]
public class DeleteUsuarioTests : IntegrationTestBase
{
    // =========================================================================
    // --- MediatR Tests ---
    // =========================================================================

    [Test]
    public async Task MediatR_DeleteUsuario_WithValidId_ShouldSoftDeleteUsuario()
    {
        // Arrange
        var user = UsuarioFactory.CreateEntity();
        await ExecuteDbContextAsync(async db =>
        {
            db.Usuarios.Add(user);
            await db.SaveChangesAsync();
        });

        var command = new DeleteUsuarioCommand(user.Id);

        // Act
        var result = await Sender.Send(command);

        // Assert
        result.ShouldBeTrue();

        // Verificar en DB que la fila sigue existiendo pero marcada como eliminada
        var userInDb = await ExecuteDbContextAsync(async db =>
            await db.Usuarios.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == user.Id)
        );

        userInDb.ShouldNotBeNull();
        userInDb.IsDeleted.ShouldBeTrue();
        userInDb.DeletedAt.ShouldNotBeNull();
        userInDb.DeletedAt.Value.ShouldBeLessThanOrEqualTo(DateTime.UtcNow);
    }

    [Test]
    public async Task MediatR_DeleteUsuario_WithNonExistentId_ShouldReturnFalse()
    {
        // Arrange
        var command = new DeleteUsuarioCommand(Guid.NewGuid());

        // Act
        var result = await Sender.Send(command);

        // Assert
        result.ShouldBeFalse();
    }

    [Test]
    public void MediatR_DeleteUsuario_WithEmptyId_ShouldThrowValidationException()
    {
        // Arrange
        var command = new DeleteUsuarioCommand(Guid.Empty);

        // Act & Assert
        Should.ThrowAsync<ValidationException>(async () => await Sender.Send(command));
    }

    // =========================================================================
    // --- HTTP/API Tests ---
    // =========================================================================

    [Test]
    public async Task Http_DeleteUsuario_WithValidId_ShouldReturnNoContent()
    {
        // Arrange
        var user = UsuarioFactory.CreateEntity();
        await ExecuteDbContextAsync(async db =>
        {
            db.Usuarios.Add(user);
            await db.SaveChangesAsync();
        });

        // Act
        var response = await HttpClient.DeleteAsync($"/api/usuarios/{user.Id}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verificar que está marcado como IsDeleted=true
        var userInDb = await ExecuteDbContextAsync(async db =>
            await db.Usuarios.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == user.Id)
        );

        userInDb.ShouldNotBeNull();
        userInDb.IsDeleted.ShouldBeTrue();
    }

    [Test]
    public async Task Http_DeleteUsuario_WithNonExistentId_ShouldReturnNotFound()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await HttpClient.DeleteAsync($"/api/usuarios/{nonExistentId}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    // =========================================================================
    // --- Query Filter Integration Tests ---
    // =========================================================================

    [Test]
    public async Task GetUsuarioById_AfterSoftDelete_ShouldReturnNullOrNotFound()
    {
        // Arrange
        var user = UsuarioFactory.CreateEntity();
        await ExecuteDbContextAsync(async db =>
        {
            db.Usuarios.Add(user);
            await db.SaveChangesAsync();
        });

        // Soft delete the user
        await Sender.Send(new DeleteUsuarioCommand(user.Id));

        // Act - GetById via MediatR
        var queryResult = await Sender.Send(new GetUsuarioByIdQuery(user.Id));

        // Assert - Should not find it since query filter is active
        queryResult.ShouldBeNull();

        // Act - GetById via HTTP
        var httpResponse = await HttpClient.GetAsync($"/api/usuarios/{user.Id}");

        // Assert - Should return NotFound
        httpResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task GetUsuariosList_AfterSoftDelete_ShouldNotIncludeDeletedUser()
    {
        // Arrange
        var user1 = UsuarioFactory.CreateEntity();
        var user2 = UsuarioFactory.CreateEntity();

        await ExecuteDbContextAsync(async db =>
        {
            db.Usuarios.AddRange(user1, user2);
            await db.SaveChangesAsync();
        });

        // Soft delete user1
        await Sender.Send(new DeleteUsuarioCommand(user1.Id));

        // Act - List via MediatR
        var listResult = await Sender.Send(new GetUsuariosQuery(1, 10));

        // Assert
        listResult.TotalCount.ShouldBe(1);
        listResult.Items.Count.ShouldBe(1);
        listResult.Items.ShouldContain(u => u.Id == user2.Id);
        listResult.Items.ShouldNotContain(u => u.Id == user1.Id);

        // Act - List via HTTP
        var httpResponse = await HttpClient.GetAsync("/api/usuarios?pageIndex=1&pageSize=10");
        httpResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var httpResult = await httpResponse.Content.ReadFromJsonAsync<PaginatedList<Api.Features.Usuarios.GetUsuarios.UsuarioDto>>();
        httpResult.ShouldNotBeNull();
        httpResult.TotalCount.ShouldBe(1);
        httpResult.Items.Count.ShouldBe(1);
        httpResult.Items.ShouldContain(u => u.Id == user2.Id);
        httpResult.Items.ShouldNotContain(u => u.Id == user1.Id);
    }
}
