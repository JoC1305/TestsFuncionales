using Api.Infrastructure.Data;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Usuarios.GetUsuarios;

// 1. El DTO de Entrada para Paginación (Query Params)
public record GetUsuariosRequest(int PageIndex = 1, int PageSize = 10);

// 2. El Validador de la Paginación
public class GetUsuariosValidator : AbstractValidator<GetUsuariosRequest>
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

// 3. El DTO de Salida (Elemento)
public record UsuarioDto(Guid Id, string Nombre, string Apellido, string Email, DateTime CreatedAt);

// 4. El Contenedor de Respuesta Paginada
public record PaginatedList<T>(List<T> Items, int TotalCount, int PageIndex, int PageSize)
{
    public bool HasPreviousPage => PageIndex > 1;
    public bool HasNextPage => PageIndex * PageSize < TotalCount;
}

// 5. El Controlador API con DbContext y validación directa
[ApiController]
[Route("api/usuarios")]
public class GetUsuariosController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IValidator<GetUsuariosRequest> _validator;

    public GetUsuariosController(
        ApplicationDbContext context,
        IValidator<GetUsuariosRequest> validator
    )
    {
        _context = context;
        _validator = validator;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] GetUsuariosRequest request,
        CancellationToken cancellationToken
    )
    {
        var validationResult = await _validator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            return BadRequest(validationResult.ToDictionary());
        }

        var query = _context.Usuarios.AsNoTracking();

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((request.PageIndex - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(u => new UsuarioDto(u.Id, u.Nombre, u.Apellido, u.Email.Value, u.CreatedAt))
            .ToListAsync(cancellationToken);

        var result = new PaginatedList<UsuarioDto>(
            items,
            totalCount,
            request.PageIndex,
            request.PageSize
        );
        return Ok(result);
    }
}
