using Api.Domain.ValueObjects;
using Api.Infrastructure.Data;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Usuarios.UpdateUsuario;

// 1. El Command (Input para MediatR)
public record UpdateUsuarioCommand(Guid Id, string Nombre, string Apellido, string Email) : IRequest<bool>;

// 2. El Request de la API (cuerpo del PUT, sin el Id porque va en la ruta)
public record UpdateUsuarioRequest(string Nombre, string Apellido, string Email);

// 3. El Validador de la Feature
public class UpdateUsuarioValidator : AbstractValidator<UpdateUsuarioCommand>
{
    public UpdateUsuarioValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("El Id de usuario es requerido y no puede ser vacío.");

        RuleFor(x => x.Nombre)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Apellido)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress();
    }
}

// 4. El Handler (Lógica de Aplicación)
public class UpdateUsuarioCommandHandler : IRequestHandler<UpdateUsuarioCommand, bool>
{
    private readonly ApplicationDbContext _context;

    public UpdateUsuarioCommandHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateUsuarioCommand request, CancellationToken cancellationToken)
    {
        var usuario = await _context.Usuarios
            .FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);

        if (usuario is null)
        {
            return false;
        }

        var email = Email.From(request.Email);
        usuario.UpdateProfile(request.Nombre, request.Apellido, email);

        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }
}

// 5. El Controlador API que delega a MediatR
[ApiController]
[Route("api/usuarios")]
public class UpdateUsuarioController : ControllerBase
{
    private readonly ISender _sender;

    public UpdateUsuarioController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        [FromRoute] Guid id,
        [FromBody] UpdateUsuarioRequest request,
        CancellationToken cancellationToken
    )
    {
        var command = new UpdateUsuarioCommand(id, request.Nombre, request.Apellido, request.Email);
        var result = await _sender.Send(command, cancellationToken);
        
        return result ? NoContent() : NotFound();
    }
}
