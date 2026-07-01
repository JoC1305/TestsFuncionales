using System.Net;
using System.Net.Http.Json;
using Api.Features.Usuarios.GetUsuarios;
using Api.Tests.Factories;
using Api.Tests.Configuration;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using NUnit.Framework;
using Shouldly;

namespace Api.Tests.Features.Usuarios;

[TestFixture]
public class GetUsuariosTests : IntegrationTestBase
{
    [Test]
    public async Task MediatR_GetUsuarios_ShouldReturnPaginatedList()
    {
        // Arrange
        var users = UsuarioFactory.CreateEntities(3);

        await ExecuteDbContextAsync(async db =>
        {
            db.Usuarios.AddRange(users);
            await db.SaveChangesAsync();
        });

        var query = new GetUsuariosQuery(1, 2);

        // Act
        var result = await Sender.Send(query);

        // Assert
        result.ShouldNotBeNull();
        result.TotalCount.ShouldBe(3);
        result.Items.Count.ShouldBe(2);
        result.PageIndex.ShouldBe(1);
        result.PageSize.ShouldBe(2);
        result.HasNextPage.ShouldBeTrue();
        result.HasPreviousPage.ShouldBeFalse();
    }

    [Test]
    public void MediatR_GetUsuarios_WithInvalidPagination_ShouldThrowValidationException()
    {
        // Arrange
        var query = new GetUsuariosQuery(0, 50); // PageIndex debe ser >= 1

        // Act & Assert
        Should.ThrowAsync<ValidationException>(async () => await Sender.Send(query));
    }

    [Test]
    public async Task Http_GetUsuarios_ShouldReturnOkWithPaginatedList()
    {
        // Arrange
        var users = UsuarioFactory.CreateEntities(2);

        await ExecuteDbContextAsync(async db =>
        {
            db.Usuarios.AddRange(users);
            await db.SaveChangesAsync();
        });

        // Act
        var response = await HttpClient.GetAsync("/api/usuarios?pageIndex=1&pageSize=10");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var result = await response.Content.ReadFromJsonAsync<PaginatedList<UsuarioDto>>();
        result.ShouldNotBeNull();
        result.TotalCount.ShouldBe(2);
        result.Items.Count.ShouldBe(2);
        result.PageIndex.ShouldBe(1);
        result.PageSize.ShouldBe(10);
    }

    [Test]
    public async Task Http_GetUsuarios_WithInvalidPagination_ShouldReturnBadRequest()
    {
        // Act
        var response = await HttpClient.GetAsync("/api/usuarios?pageIndex=1&pageSize=500"); // PageSize max es 100

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problemDetails.ShouldNotBeNull();
        problemDetails.Title.ShouldBe("Validation Error");
        problemDetails.Status.ShouldBe(400);
    }

    // --- Edge Cases ---

    [Test]
    public async Task MediatR_GetUsuarios_WhenDatabaseIsEmpty_ShouldReturnEmptyList()
    {
        // Arrange - Base de datos vacía por defecto al iniciar cada test

        var query = new GetUsuariosQuery(1, 10);

        // Act
        var result = await Sender.Send(query);

        // Assert
        result.ShouldNotBeNull();
        result.TotalCount.ShouldBe(0);
        result.Items.ShouldBeEmpty();
        result.HasNextPage.ShouldBeFalse();
        result.HasPreviousPage.ShouldBeFalse();
    }

    [Test]
    public async Task MediatR_GetUsuarios_WithPageSizeExactly100_ShouldSucceed()
    {
        // Arrange
        var users = UsuarioFactory.CreateEntities(5);
        await ExecuteDbContextAsync(async db =>
        {
            db.Usuarios.AddRange(users);
            await db.SaveChangesAsync();
        });

        var query = new GetUsuariosQuery(1, 100);

        // Act
        var result = await Sender.Send(query);

        // Assert
        result.ShouldNotBeNull();
        result.Items.Count.ShouldBe(5);
        result.PageSize.ShouldBe(100);
    }

    [Test]
    public void MediatR_GetUsuarios_WithPageSizeExceeding100_ShouldThrowValidationException()
    {
        // Arrange
        var query = new GetUsuariosQuery(1, 101);

        // Act & Assert
        Should.ThrowAsync<ValidationException>(async () => await Sender.Send(query));
    }
}
