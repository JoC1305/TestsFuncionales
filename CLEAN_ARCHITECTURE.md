# Guía de Implementación: Clean Architecture + Vertical Slices (Proyecto API Único)

Esta guía describe cómo estructurar un proyecto de ASP.NET Core API utilizando un enfoque híbrido de **Clean Architecture** y **Vertical Slice Architecture** en un **único proyecto**, donde cada caso de uso (feature) accede directamente a la base de datos a través de EF Core.

Al utilizar un solo proyecto en lugar de múltiples bibliotecas de clases (Domain, Application, Infrastructure, WebApi), simplificamos el desarrollo, reducimos el acoplamiento innecesario de proyectos y facilitamos el mantenimiento de características (features) individuales sin capas mediadoras artificiales.

---

## 1. Concepto y Flujo de Dependencias

Aunque todo reside en un solo proyecto de API, seguimos manteniendo la **Regla de Dependencia de Clean Architecture** mediante la separación lógica en carpetas. Las dependencias fluyen hacia adentro (el Dominio no depende de nada, y las Features/Infraestructura consumen el Dominio y el DbContext directamente en el controlador de la slice).

```mermaid
graph TD
    subgraph API / Features [Vertical Slices / Controladores]
        Controllers[API Controllers]
        Validators[FluentValidation]
    end

    subgraph Infrastructure [Capa de Infraestructura]
        Db[ApplicationDbContext]
        ExtServices[Servicios Externos]
    end

    subgraph Domain [Capa de Dominio]
        Entities[Entidades]
        VO[Objetos de Valor Vogen]
        Exceptions[Excepciones de Dominio]
    end

    Controllers --> Db
    Controllers --> Entities
    Controllers --> VO
    Db --> Entities
    Db --> VO
```

---

## 2. Estructura de Carpetas Propuesta

A continuación, se muestra la estructura recomendada para el proyecto API:

```text
Api/
├── Domain/                        # Reglas de negocio y entidades puras (Sin dependencias externas)
│   ├── Common/                    # Clases base (Entity)
│   ├── Entities/                  # Entidades de dominio (ej. Product, Usuario)
│   ├── ValueObjects/              # Objetos de valor con Vogen (ej. Price, Email)
│   └── Exceptions/                # Excepciones específicas del dominio
│
├── Features/                      # Aplicación dividida en Vertical Slices
│   └── Products/                  # Agrupación por Feature / Dominio
│       ├── CreateProduct/         # Requerimiento: Crear un Producto (Slice)
│       │   ├── CreateProduct.cs   # Co-localización: Request, Validator, Controller (Acceso directo a DbContext)
│       │   └── CreateProductValidator.cs
│       └── GetProduct/            # Requerimiento: Obtener un Producto (Slice)
│           └── GetProduct.cs
│
├── Infrastructure/                # Datos, Servicios externos, Seguridad y Configuración
│   ├── Data/                      # EF Core DbContext, Migraciones
│   │   ├── ApplicationDbContext.cs
│   │   └── Interceptors/          # Interceptores (Auditoría, Eventos de dominio)
│   └── Services/                  # Implementación de interfaces (Email, Payment, etc.)
│
├── Program.cs                     # Registro de dependencias (DI) y middleware
└── appsettings.json
```

> [!TIP]
> **Co-localización en Vertical Slices:** En lugar de separar el `Request`, `Validator` y `Controller` en diferentes carpetas, colócalos en el mismo archivo correspondiente a la feature. Esto minimiza el tener que navegar por múltiples carpetas para realizar cambios en una sola funcionalidad.

---


## 3. Ejemplos de Código por Capa

### A. Capa de Dominio (Domain)

El dominio contiene la lógica y las reglas de negocio. Es código C# puro sin dependencias de frameworks externos, a excepción de librerías de productividad de dominio como Vogen.

#### 1. Clase Base de Entidad (`Domain/Common/Entity.cs`)
La clase base `Entity` contiene propiedades comunes reutilizables como la identidad primaria de tipo `Guid` y los campos de auditoría temporal.

```csharp
namespace Api.Domain.Common;

public abstract class Entity
{
    public Guid Id { get; protected set; }
    public DateTime CreatedAt { get; protected set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; protected set; }

    protected Entity()
    {
        Id = Guid.NewGuid();
    }

    protected Entity(Guid id)
    {
        Id = id;
    }

    public void SetUpdated()
    {
        UpdatedAt = DateTime.UtcNow;
    }
}
```

#### 2. Objetos de Valor Generados (Vogen) (`Domain/ValueObjects/Email.cs`)
Los objetos de valor se definen por sus propiedades y no por una identidad. Para evitar la escritura manual de comparaciones de igualdad complejas (boilerplate), se utiliza la librería **Vogen**, la cual genera automáticamente la lógica de igualdad y la validación en tiempo de compilación.

```csharp
using System.Text.RegularExpressions;
using Vogen;

namespace Api.Domain.ValueObjects;

[ValueObject(typeof(string))]
public partial class Email
{
    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static Validation Validate(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Validation.Invalid("El email no puede estar vacío.");
        }

        return EmailRegex.IsMatch(value)
            ? Validation.Ok
            : Validation.Invalid("El formato del email no es válido.");
    }
}
```

#### 3. Entidad de Dominio (`Domain/Entities/Product.cs`)
Una entidad hereda de `Entity`, tiene una identidad única y encapsula su estado mediante métodos de negocio (evitando setters públicos).

```csharp
using Api.Domain.Common;
using Api.Domain.ValueObjects;

namespace Api.Domain.Entities;

public class Product : Entity
{
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public Money Price { get; private set; } = null!;
    public bool IsActive { get; private set; }

    // Constructor para EF Core
    private Product() : base() { }

    public Product(Guid id, string name, string description, Money price) : base(id)
    {
        Name = name;
        Description = description;
        Price = price;
        IsActive = true;
    }

    public void UpdatePrice(Money newPrice)
    {
        Price = newPrice ?? throw new ArgumentNullException(nameof(newPrice));
        SetUpdated();
    }

    public void Deactivate()
    {
        IsActive = false;
        SetUpdated();
    }
}
```


---

### B. Capa de Aplicación / Features: Vertical Slice (`Features/Products`)

En esta capa implementamos las slices verticales de negocio utilizando **MediatR** para desacoplar el protocolo de comunicación HTTP de las reglas de aplicación. Esto permite invocar los casos de uso tanto desde controladores API como directamente desde pruebas funcionales a través del pipeline.

#### Feature Slice: Crear Producto (`Features/Products/CreateProduct/CreateProduct.cs`)
Colocamos el Command, el Validador, el Handler y el Controlador en el mismo archivo para máxima cohesión y facilidad de mantenimiento.

```csharp
using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Api.Infrastructure.Data;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Features.Products.CreateProduct;

// 1. El Command (Input de la slice, implementa IRequest)
public record CreateProductCommand(string Name, string Description, decimal PriceAmount, string Currency) : IRequest<Guid>;

// 2. El Validador de la Feature (ejecutado por el ValidationBehavior en el pipeline)
public class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.PriceAmount).GreaterThan(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
    }
}

// 3. El Handler (Lógica de Aplicación)
public class CreateProductCommandHandler : IRequestHandler<CreateProductCommand, Guid>
{
    private readonly ApplicationDbContext _context;

    public CreateProductCommandHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Guid> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var price = Money.Create(request.PriceAmount, request.Currency);
        var product = new Product(Guid.NewGuid(), request.Name, request.Description, price);

        _context.Products.Add(product);
        await _context.SaveChangesAsync(cancellationToken);

        return product.Id;
    }
}

// 4. El Controlador API (Delgado, delega directamente al ISender)
[ApiController]
[Route("api/products")]
public class CreateProductController : ControllerBase
{
    private readonly ISender _sender;

    public CreateProductController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateProductCommand command, CancellationToken cancellationToken)
    {
        var productId = await _sender.Send(command, cancellationToken);
        return Created($"/api/products/{productId}", productId);
    }
}
```

---

### C. Capa de Infraestructura (Infrastructure)

La infraestructura contiene la persistencia de datos (Entity Framework Core con integración de Aspire) y semillas de base de datos con Bogus.

#### 1. DbContext (`Infrastructure/Data/ApplicationDbContext.cs`)
El DbContext se integra con SQL Server y mapea el objeto de valor de Vogen `Email` usando un convertidor de EF Core.

```csharp
using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Api.Infrastructure.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<Usuario> Usuarios => Set<Usuario>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Nombre).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Apellido).IsRequired().HasMaxLength(100);

            // Mapeo del Objeto de Valor 'Email' (Vogen) usando Value Converter de EF Core
            entity.Property(e => e.Email)
                .HasConversion(
                    email => email.Value,
                    value => Email.From(value)
                )
                .HasColumnName("Email")
                .IsRequired()
                .HasMaxLength(255);
        });
    }
}
```

#### 2. Sembrado de Datos con Bogus (`Infrastructure/Data/DbInitializer.cs`)
Generamos datos ficticios (seeds) realistas utilizando la librería **Bogus** para pruebas iniciales de base de datos.

```csharp
using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Bogus;
using Microsoft.EntityFrameworkCore;

namespace Api.Infrastructure.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(ApplicationDbContext context)
    {
        await context.Database.EnsureCreatedAsync();

        if (await context.Usuarios.AnyAsync())
        {
            return;
        }

        var faker = new Faker<Usuario>("es")
            .CustomInstantiator(f => new Usuario(
                Guid.NewGuid(),
                f.Name.FirstName(),
                f.Name.LastName(),
                Email.From(f.Internet.Email(f.Name.FirstName(), f.Name.LastName()))
            ));

        var usuarios = faker.Generate(20);

        context.Usuarios.AddRange(usuarios);
        await context.SaveChangesAsync();
    }
}
```

---

### D. Punto de Entrada (Program.cs)

Configuramos la inyección de dependencias para MediatR con un `ValidationBehavior` global, FluentValidation, el DbContext de Aspire, inicializamos el sembrador de base de datos y registramos el middleware global para manejo de excepciones.

```csharp
using Api.Infrastructure.Behaviors;
using Api.Infrastructure.Data;
using Api.Infrastructure.Exceptions;
using FluentValidation;

var builder = WebApplication.CreateBuilder(args);

// 1. Integración de Aspire para DbContext SQL Server
builder.AddSqlServerDbContext<ApplicationDbContext>("bd");

// 2. Registrar MediatR y el Pipeline Behavior de Validación
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly);
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
});

// 3. Registrar FluentValidation
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);

// 4. Registrar Manejo Global de Excepciones
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();

var app = builder.Build();

// 5. Usar el Middleware de Manejo de Excepciones
app.UseExceptionHandler();

// 6. Inicializar base de datos y correr seeds
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await DbInitializer.SeedAsync(context);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthorization();

// 7. Mapear Controladores del API
app.MapControllers();

Run();

public partial class Program { }
```

## 4. Paquetes NuGet Recomendados

### A. Para el proyecto principal `Api.csproj`:

```xml
<ItemGroup>
  <!-- CQRS & Mediator -->
  <PackageReference Include="MediatR" Version="14.1.0" />
  
  <!-- Validación -->
  <PackageReference Include="FluentValidation" Version="12.1.1" />
  <PackageReference Include="FluentValidation.DependencyInjectionExtensions" Version="12.1.1" />
  
  <!-- Objetos de Valor Generados -->
  <PackageReference Include="Vogen" Version="8.0.5" />
  
  <!-- Semillero de Datos Ficticios -->
  <PackageReference Include="Bogus" Version="35.6.5" />
  
  <!-- Integración .NET Aspire 13+ con Sql Server -->
  <PackageReference Include="Aspire.Microsoft.EntityFrameworkCore.SqlServer" Version="13.4.6" />
  
  <!-- OpenAPI / Swagger -->
  <PackageReference Include="Microsoft.AspNetCore.OpenApi" Version="10.0.5" />
</ItemGroup>
```

### B. Para el proyecto de pruebas `Api.Tests.csproj`:

```xml
<ItemGroup>
  <!-- Orquestación de pruebas en Aspire -->
  <PackageReference Include="Aspire.Hosting.Testing" Version="13.4.6" />
  
  <!-- Framework de pruebas NUnit -->
  <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.13.0" />
  <PackageReference Include="NUnit" Version="4.3.2" />
  <PackageReference Include="NUnit3TestAdapter" Version="5.0.0" />
  <PackageReference Include="NUnit.Analyzers" Version="4.6.0" />
  
  <!-- Re-establecimiento de base de datos -->
  <PackageReference Include="Respawn" Version="7.0.0" />
  <PackageReference Include="Microsoft.Data.SqlClient" Version="7.0.2" />
  <PackageReference Include="System.Net.Http.Json" Version="10.0.0" />
</ItemGroup>
```

---

## 5. Ventajas de este enfoque

1. **Baja fricción cognitiva:** Todo el flujo de un caso de uso está localizado en una sola Feature Folder, facilitando su comprensión.
2. **Sin sobre-ingeniería de proyectos:** Al no tener múltiples proyectos de biblioteca de clases (.csproj), no pierdes tiempo con referencias circulares y configuraciones de MSBuild.
3. **Escalabilidad horizontal:** Diferentes desarrolladores pueden trabajar en diferentes carpetas de características sin colisiones de código ni conflictos en archivos de proyecto.
4. **Cumplimiento de Clean Architecture:** El dominio permanece aislado de dependencias de bases de datos o frameworks.

---

## 6. Soluciones Implementadas

### A. Dominio de Usuario (Usuario)

Se ha implementado el modelo de dominio para el recurso **Usuario**, cumpliendo con los principios de Clean Architecture al aislar la lógica de validación e inmutabilidad dentro de la capa `Domain`.

1. **Clase Base Entity** ([Entity.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Domain/Common/Entity.cs)): Proporciona propiedades comunes reutilizables como `Id` (identidad de tipo `Guid`), `CreatedAt` y `UpdatedAt` para la auditoría de registros.
2. **Objeto de Valor Email (Vogen)** ([Email.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Domain/ValueObjects/Email.cs)): Encapsula la lógica de validación de formato de correo electrónico utilizando generadores de código fuente (**Vogen**). Esto elimina la necesidad de escribir y mantener lógica manual de comparación por valor.
3. **Entidad Usuario** ([Usuario.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Domain/Entities/Usuario.cs)): Representa al usuario del sistema con propiedades `Nombre`, `Apellido` y `Email`, heredando la identidad y la auditoría de la clase base [Entity](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Domain/Common/Entity.cs).

### B. Infraestructura y Exposición (Aspire & MediatR Pipeline)

Se ha configurado la infraestructura de datos y la capa de exposición del proyecto API única utilizando la orquestación distribuida de **Aspire 13+** y la mediación de peticiones con **MediatR**.

1. **Persistencia SQL Server** ([ApplicationDbContext.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Infrastructure/Data/ApplicationDbContext.cs)): Se mapeó la tabla de `Usuarios` y se configuró un convertidor de tipos personalizado para almacenar la propiedad `Email` (objeto de valor Vogen) directamente como `nvarchar` en la base de datos.
2. **Semillero de Base de Datos** ([DbInitializer.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Infrastructure/Data/DbInitializer.cs)): Genera 20 registros iniciales realistas de usuarios mediante `Bogus` al arrancar el contenedor SQL Server de Aspire.
3. **Manejo de Validación y Excepciones** ([ValidationBehavior.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Infrastructure/Behaviors/ValidationBehavior.cs) y [GlobalExceptionHandler.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Infrastructure/Exceptions/GlobalExceptionHandler.cs)): Automatiza la validación FluentValidation en el pipeline de MediatR y captura centralizadamente los errores de validación para responder con un código HTTP `400 Bad Request` en formato RFC 7807 (Problem Details).
4. **Características Vertical Slices**:
   - **Crear Usuario** ([CreateUsuario.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Features/Usuarios/CreateUsuario/CreateUsuario.cs)): Command, Validator, Handler y Controlador API. El controlador expone `POST /api/usuarios` y delega a MediatR.
   - **Obtener Usuarios Paginados** ([GetUsuarios.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Features/Usuarios/GetUsuarios/GetUsuarios.cs)): Query, Validator, Handler y Controlador API. El controlador expone `GET /api/usuarios` y delega a MediatR con soporte de paginación.

---

## 7. Pruebas de Integración y Funcionales (`Api.Tests`)

Se ha estructurado un proyecto de pruebas bajo **NUnit** y orquestado con **Aspire.Hosting.Testing** para lograr un ambiente de pruebas aislado y de alta fidelidad:

1. **Inicialización Única de Infraestructura** ([TestInitializer.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api.Tests/TestInitializer.cs)): Levanta una única vez el AppHost de Aspire para arrancar la base de datos SQL Server en Docker, obtiene su cadena de conexión dinámica y prepara la base de datos con `EnsureCreatedAsync()`.
2. **Re-establecimiento Eficiente con Respawn** ([IntegrationTestBase.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api.Tests/IntegrationTestBase.cs)): Llama a `respawner.ResetAsync()` antes de cada prueba individual para borrar los datos de todas las tablas de forma extremadamente veloz, manteniendo el esquema de base de datos intacto.
3. **Pruebas a Nivel de Pipeline (MediatR)**:
   - Permiten invocar `ISender.Send(command/query)` directamente en un ServiceProvider local de pruebas.
   - Permiten validar las validaciones de negocio, la lógica de los handlers, y los side-effects en la base de datos sin levantar HTTP, acelerando la retroalimentación.
4. **Pruebas de Caja Negra a Nivel de HTTP (MVC Testing / Aspire HttpClient)**:
   - Utilizan `appHost.CreateHttpClient("api")` para realizar llamadas HTTP reales al servidor API en ejecución.
   - Permiten probar serialización, códigos de estado HTTP (ej. `201 Created`, `400 Bad Request`) y el middleware global de excepciones.

- **Pruebas de Crear Usuario** ([CreateUsuarioTests.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api.Tests/Features/Usuarios/CreateUsuarioTests.cs)): Valida la creación exitosa y los flujos de error tanto vía MediatR en-proceso como vía HTTP externo.
- **Pruebas de Obtener Usuarios** ([GetUsuariosTests.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api.Tests/Features/Usuarios/GetUsuariosTests.cs)): Valida la paginación correcta, ordenamiento descendente por fecha de creación, y límites de parámetros de paginación.






