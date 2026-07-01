using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Api.Infrastructure.Data;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Api.Features.Usuarios.CreateUsuario;

// 1. El Command (Input)
public record CreateUsuarioCommand(string Nombre, string Apellido, string Email) : IRequest<Guid>;

// 2. El Handler (Lógica de Aplicación)
public class CreateUsuarioCommandHandler : IRequestHandler<CreateUsuarioCommand, Guid>
{
    private readonly ApplicationDbContext _context;

    public CreateUsuarioCommandHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Guid> Handle(CreateUsuarioCommand request, CancellationToken cancellationToken)
    {
        var email = Email.From(request.Email);
        var usuario = new Usuario(
            Guid.NewGuid(),
            request.Nombre,
            request.Apellido,
            email
        );

        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync(cancellationToken);

        return usuario.Id;
    }
}

// 3. El Validador
public class CreateUsuarioValidator : AbstractValidator<CreateUsuarioCommand>
{
    public CreateUsuarioValidator()
    {
        RuleFor(x => x.Nombre).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Apellido).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
    }
}

// 4. El Endpoint
public static class CreateUsuarioEndpoint
{
    public static void MapCreateUsuario(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/usuarios", async (
            [FromBody] CreateUsuarioCommand command, 
            ISender sender) =>
        {
            var userId = await sender.Send(command);
            return Results.Created($"/api/usuarios/{userId}", userId);
        })
        .WithName("CreateUsuario")
        .WithTags("Usuarios");
    }
}
