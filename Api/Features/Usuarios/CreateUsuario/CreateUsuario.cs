using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Api.Infrastructure.Data;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Features.Usuarios.CreateUsuario;

// 1. El Command (Input) que es también el Request
public record CreateUsuarioCommand(string Nombre, string Apellido, string Email) : IRequest<Guid>;

// 2. El Validador de la Feature
public class CreateUsuarioValidator : AbstractValidator<CreateUsuarioCommand>
{
    public CreateUsuarioValidator()
    {
        RuleFor(x => x.Nombre).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Apellido).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
    }
}

// 3. El Handler (Lógica de Aplicación)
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
        var usuario = new Usuario(Guid.NewGuid(), request.Nombre, request.Apellido, email);

        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync(cancellationToken);

        return usuario.Id;
    }
}

// 4. El Controlador API que delega a MediatR
[ApiController]
[Route("api/usuarios")]
public class CreateUsuarioController : ControllerBase
{
    private readonly ISender _sender;

    public CreateUsuarioController(ISender _sender)
    {
        this._sender = _sender;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateUsuarioCommand command,
        CancellationToken cancellationToken
    )
    {
        var id = await _sender.Send(command, cancellationToken);
        return Created($"/api/usuarios/{id}", id);
    }
}
