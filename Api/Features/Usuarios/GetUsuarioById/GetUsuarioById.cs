using Api.Infrastructure.Data;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Usuarios.GetUsuarioById;

// 1. El Query (Input)
public record GetUsuarioByIdQuery(Guid Id) : IRequest<UsuarioDto?>;

// 2. El Validador del Query
public class GetUsuarioByIdValidator : AbstractValidator<GetUsuarioByIdQuery>
{
    public GetUsuarioByIdValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("El Id de usuario es requerido y no puede ser vacío.");
    }
}

// 3. El DTO de Salida
public record UsuarioDto(Guid Id, string Nombre, string Apellido, string Email, DateTime CreatedAt);

// 4. El Handler para la Consulta
public class GetUsuarioByIdQueryHandler : IRequestHandler<GetUsuarioByIdQuery, UsuarioDto?>
{
    private readonly ApplicationDbContext _context;

    public GetUsuarioByIdQueryHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<UsuarioDto?> Handle(GetUsuarioByIdQuery request, CancellationToken cancellationToken)
    {
        var usuario = await _context.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);

        if (usuario is null)
        {
            return null;
        }

        return new UsuarioDto(
            usuario.Id,
            usuario.Nombre,
            usuario.Apellido,
            usuario.Email.Value,
            usuario.CreatedAt
        );
    }
}

// 5. El Controlador API que delega a MediatR
[ApiController]
[Route("api/usuarios")]
public class GetUsuarioByIdController : ControllerBase
{
    private readonly ISender _sender;

    public GetUsuarioByIdController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById([FromRoute] Guid id, CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new GetUsuarioByIdQuery(id), cancellationToken);
        return result is not null ? Ok(result) : NotFound();
    }
}
