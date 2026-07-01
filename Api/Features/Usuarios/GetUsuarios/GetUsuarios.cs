using Api.Infrastructure.Data;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Usuarios.GetUsuarios;

// 1. El Query
public record GetUsuariosQuery : IRequest<List<UsuarioDto>>;

// 2. El DTO
public record UsuarioDto(Guid Id, string Nombre, string Apellido, string Email, DateTime CreatedAt);

// 3. El Handler
public class GetUsuariosQueryHandler : IRequestHandler<GetUsuariosQuery, List<UsuarioDto>>
{
    private readonly ApplicationDbContext _context;

    public GetUsuariosQueryHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<UsuarioDto>> Handle(GetUsuariosQuery request, CancellationToken cancellationToken)
    {
        return await _context.Usuarios
            .Select(u => new UsuarioDto(
                u.Id,
                u.Nombre,
                u.Apellido,
                u.Email.Value,
                u.CreatedAt
            ))
            .ToListAsync(cancellationToken);
    }
}

// 4. El Endpoint
public static class GetUsuariosEndpoint
{
    public static void MapGetUsuarios(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/usuarios", async (ISender sender) =>
        {
            var query = new GetUsuariosQuery();
            var usuarios = await sender.Send(query);
            return Results.Ok(usuarios);
        })
        .WithName("GetUsuarios")
        .WithTags("Usuarios");
    }
}
