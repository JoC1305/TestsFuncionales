using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Api.Infrastructure.Data;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace Api.Features.Usuarios.CreateUsuario;

// 1. El DTO de Entrada (Request)
public record CreateUsuarioRequest(string Nombre, string Apellido, string Email);

// 2. El Validador del Request
public class CreateUsuarioValidator : AbstractValidator<CreateUsuarioRequest>
{
    public CreateUsuarioValidator()
    {
        RuleFor(x => x.Nombre).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Apellido).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
    }
}

// 3. El Controlador API con acceso directo al DbContext
[ApiController]
[Route("api/usuarios")]
public class CreateUsuarioController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IValidator<CreateUsuarioRequest> _validator;

    public CreateUsuarioController(
        ApplicationDbContext context,
        IValidator<CreateUsuarioRequest> validator
    )
    {
        _context = context;
        _validator = validator;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateUsuarioRequest request,
        CancellationToken cancellationToken
    )
    {
        var validationResult = await _validator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            return BadRequest(validationResult.ToDictionary());
        }

        var email = Email.From(request.Email);
        var usuario = new Usuario(Guid.NewGuid(), request.Nombre, request.Apellido, email);

        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync(cancellationToken);

        return Created($"/api/usuarios/{usuario.Id}", usuario.Id);
    }
}
