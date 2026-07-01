using Api.Infrastructure.Data;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Usuarios.GetUsuarios;

// 1. El Query (Input) con paginación
public record GetUsuariosQuery(int PageIndex = 1, int PageSize = 10) : IRequest<PaginatedList<UsuarioDto>>;

// 2. El Validador de la Paginación
public class GetUsuariosValidator : AbstractValidator<GetUsuariosQuery>
{
    public GetUsuariosValidator()
    {
        RuleFor(x => x.PageIndex)
            .GreaterThanOrEqualTo(1)
            .WithMessage("El índice de página debe ser mayor o igual a 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100)
            .WithMessage("El tamaño de página debe estar entre 1 y 100.");
    }
}

// 3. El DTO de Salida
public record UsuarioDto(Guid Id, string Nombre, string Apellido, string Email, DateTime CreatedAt);

// 4. El Contenedor de Respuesta Paginada
public record PaginatedList<T>(List<T> Items, int TotalCount, int PageIndex, int PageSize)
{
    public bool HasPreviousPage => PageIndex > 1;
    public bool HasNextPage => PageIndex * PageSize < TotalCount;
}

// 5. El Handler para la Consulta
public class GetUsuariosQueryHandler : IRequestHandler<GetUsuariosQuery, PaginatedList<UsuarioDto>>
{
    private readonly ApplicationDbContext _context;

    public GetUsuariosQueryHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PaginatedList<UsuarioDto>> Handle(GetUsuariosQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Usuarios.AsNoTracking();

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((request.PageIndex - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(u => new UsuarioDto(u.Id, u.Nombre, u.Apellido, u.Email.Value, u.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PaginatedList<UsuarioDto>(
            items,
            totalCount,
            request.PageIndex,
            request.PageSize
        );
    }
}

// 6. El Controlador API que delega a MediatR
[ApiController]
[Route("api/usuarios")]
public class GetUsuariosController : ControllerBase
{
    private readonly ISender _sender;

    public GetUsuariosController(ISender _sender)
    {
        this._sender = _sender;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] GetUsuariosQuery query,
        CancellationToken cancellationToken
    )
    {
        var result = await _sender.Send(query, cancellationToken);
        return Ok(result);
    }
}
