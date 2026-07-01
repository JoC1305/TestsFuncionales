using Api.Infrastructure.Data;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Usuarios.DeleteUsuario;

// 1. El Command (Input)
public record DeleteUsuarioCommand(Guid Id) : IRequest<bool>;

// 2. El Validador de la Feature
public class DeleteUsuarioValidator : AbstractValidator<DeleteUsuarioCommand>
{
    public DeleteUsuarioValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("El Id de usuario es requerido y no puede ser vacío.");
    }
}

// 3. El Handler (Lógica de Aplicación)
public class DeleteUsuarioCommandHandler : IRequestHandler<DeleteUsuarioCommand, bool>
{
    private readonly ApplicationDbContext _context;

    public DeleteUsuarioCommandHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteUsuarioCommand request, CancellationToken cancellationToken)
    {
        var usuario = await _context.Usuarios
            .FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);

        if (usuario is null)
        {
            return false;
        }

        // Llamamos al método Delete de la entidad para marcar como eliminado
        usuario.Delete();

        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }
}

// 4. El Controlador API que delega a MediatR
[ApiController]
[Route("api/usuarios")]
public class DeleteUsuarioController : ControllerBase
{
    private readonly ISender _sender;

    public DeleteUsuarioController(ISender sender)
    {
        _sender = sender;
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete([FromRoute] Guid id, CancellationToken cancellationToken)
    {
        var command = new DeleteUsuarioCommand(id);
        var result = await _sender.Send(command, cancellationToken);
        
        return result ? NoContent() : NotFound();
    }
}
