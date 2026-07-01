# Guía de Implementación: Clean Architecture + Vertical Slices (Proyecto API Único)

Esta guía describe cómo estructurar un proyecto de ASP.NET Core API utilizando un enfoque híbrido de **Clean Architecture** y **Vertical Slice Architecture (CQRS)** en un **único proyecto**. 

Al utilizar un solo proyecto en lugar de múltiples bibliotecas de clases (Domain, Application, Infrastructure, WebApi), simplificamos el desarrollo, reducimos el acoplamiento innecesario de proyectos y facilitamos el mantenimiento de características (features) individuales.

---

## 1. Concepto y Flujo de Dependencias

Aunque todo reside en un solo proyecto de API, seguimos manteniendo la **Regla de Dependencia de Clean Architecture** mediante la separación lógica en carpetas. Las dependencias fluyen hacia adentro (el Dominio no depende de nada, la Aplicación solo del Dominio, y la Infraestructura/API dependen de la Aplicación y el Dominio).

```mermaid
graph TD
    subgraph API / Endpoints [Capa de Presentación / API]
        Endpoints[Minimal APIs / Controllers]
    end

    subgraph Infrastructure [Capa de Infraestructura]
        Db[ApplicationDbContext]
        ExtServices[Servicios Externos]
    end

    subgraph Application [Capa de Aplicación - Vertical Slices]
        CQRS[Commands, Queries & Handlers]
        Validators[FluentValidation]
    end

    subgraph Domain [Capa de Dominio]
        Entities[Entidades]
        VO[Objetos de Valor]
        Exceptions[Excepciones de Dominio]
    end

    Endpoints --> CQRS
    CQRS --> Entities
    CQRS --> VO
    Db --> Entities
    Infrastructure --> Application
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
├── Features/                      # Aplicación dividida en Vertical Slices (CQRS)
│   └── Products/                  # Agrupación por Feature / Dominio
│       ├── CreateProduct/         # Requerimiento: Crear un Producto (Slice)
│       │   ├── CreateProduct.cs   # Co-localización: Command, Handler, Request/Response, Endpoint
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
> **Co-localización en Vertical Slices:** En lugar de separar el `Command`, `Handler` y `Dto` en diferentes carpetas del proyecto, colócalos en el mismo archivo (o la misma carpeta) correspondiente a la feature. Esto minimiza el tener que navegar por múltiples carpetas para realizar cambios en una sola funcionalidad.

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

### B. Capa de Aplicación: CQRS + Vertical Slice (`Features/Products`)

En esta capa implementamos las slices verticales. Usaremos `MediatR` para implementar el patrón Mediator.

#### Feature Slice: Crear Producto (`Features/Products/CreateProduct/CreateProduct.cs`)
Colocamos el Command, Handler, Endpoint y Dtos en el mismo archivo para simplificar la cohesión.

```csharp
using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Api.Infrastructure.Data;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Features.Products.CreateProduct;

// 1. El Command (Input)
public record CreateProductCommand(string Name, string Description, decimal PriceAmount, string Currency) 
    : IRequest<Guid>;

// 2. El Handler (Lógica de Aplicación)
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
        
        var product = new Product(
            Guid.NewGuid(),
            request.Name,
            request.Description,
            price
        );

        _context.Products.Add(product);
        await _context.SaveChangesAsync(cancellationToken);

        return product.Id;
    }
}

// 3. El Endpoint (API)
public static class CreateProductEndpoint
{
    public static void MapCreateProduct(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/products", async (
            [FromBody] CreateProductCommand command, 
            ISender sender) =>
        {
            var productId = await sender.Send(command);
            return Results.Created($"/api/products/{productId}", productId);
        })
        .WithName("CreateProduct")
        .WithTags("Products");
    }
}
```

#### Validador de la Feature (`Features/Products/CreateProduct/CreateProductValidator.cs`)
Validamos la entrada utilizando `FluentValidation`.

```csharp
using FluentValidation;

namespace Api.Features.Products.CreateProduct;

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

Configuramos la inyección de dependencias para MediatR, FluentValidation, DbContext de Aspire, inicializamos el sembrador de base de datos al inicio de la aplicación y registramos los endpoints.

```csharp
using Api.Features.Usuarios.CreateUsuario;
using Api.Features.Usuarios.GetUsuarios;
using Api.Infrastructure.Data;
using FluentValidation;

var builder = WebApplication.CreateBuilder(args);

// 1. Integración de Aspire para DbContext SQL Server
builder.AddSqlServerDbContext<ApplicationDbContext>("bd");

// 2. Registrar MediatR
builder.Services.AddMediatR(cfg => 
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));

// 3. Registrar FluentValidation
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();

var app = builder.Build();

// 4. Inicializar base de datos y correr seeds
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

// 5. Mapear Endpoints de los Vertical Slices de Usuario
app.MapCreateUsuario();
app.MapGetUsuarios();

app.MapControllers();

app.Run();
```

---

## 4. Paquetes NuGet Recomendados

Para implementar este diseño, se deben añadir los siguientes paquetes a tu archivo `Api.csproj`:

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
  <PackageReference Include="Aspire.Microsoft.EntityFrameworkCore.SqlServer" Version="10.0.0-preview.1.25122.5" />
  
  <!-- OpenAPI / Swagger -->
  <PackageReference Include="Microsoft.AspNetCore.OpenApi" Version="10.0.5" />
</ItemGroup>
```

---

## 5. Ventajas de este enfoque

1. **Baja fricción cognitiva:** Todo el flujo de un caso de uso (desde el endpoint HTTP hasta la base de datos) está localizado en una sola Feature Folder, facilitando su comprensión.
2. **Sin sobre-ingeniería de proyectos:** Al no tener múltiples proyectos de biblioteca de clases (.csproj), no pierdes tiempo con referencias circulares y configuraciones complejas de MSBuild.
3. **Escalabilidad horizontal:** Si el equipo crece, diferentes desarrolladores pueden trabajar en diferentes carpetas de características sin colisiones de código ni conflictos en archivos de proyecto (.sln / .csproj).
4. **Cumplimiento de Clean Architecture:** El dominio permanece aislado de dependencias de bases de datos o frameworks.

---

## 6. Soluciones Implementadas

### A. Dominio de Usuario (Usuario)

Se ha implementado el modelo de dominio para el recurso **Usuario**, cumpliendo con los principios de Clean Architecture al aislar la lógica de validación e inmutabilidad dentro de la capa `Domain`.

1. **Clase Base Entity** ([Entity.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Domain/Common/Entity.cs)): Proporciona propiedades comunes reutilizables como `Id` (identidad de tipo `Guid`), `CreatedAt` y `UpdatedAt` para la auditoría de registros.
2. **Objeto de Valor Email (Vogen)** ([Email.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Domain/ValueObjects/Email.cs)): Encapsula la lógica de validación de formato de correo electrónico utilizando generadores de código fuente (**Vogen**). Esto elimina la necesidad de escribir y mantener lógica manual de comparación por valor.
3. **Entidad Usuario** ([Usuario.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Domain/Entities/Usuario.cs)): Representa al usuario del sistema con propiedades `Nombre`, `Apellido` y `Email`, heredando la identidad y la auditoría de la clase base [Entity](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Domain/Common/Entity.cs).

### B. Infraestructura y Endpoints (Aspire & Bogus Seeding)

Se ha configurado la infraestructura de datos del proyecto API única utilizando la orquestación distribuida de **Aspire 13+** y generando registros iniciales realistas con **Bogus**.

1. **Persistencia SQL Server** ([ApplicationDbContext.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Infrastructure/Data/ApplicationDbContext.cs)): Se mapeó la tabla de `Usuarios` y se configuró un convertidor de tipos personalizado para almacenar la propiedad `Email` (objeto de valor Vogen) directamente como `nvarchar` en la base de datos.
2. **Semillero de Base de Datos** ([DbInitializer.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Infrastructure/Data/DbInitializer.cs)): Genera 20 registros iniciales realistas de usuarios mediante `Bogus` al arrancar el contenedor SQL Server de Aspire.
3. **Punto de Entrada e Integración de Aspire** ([Program.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Program.cs)): Configura el contenedor DbContext automáticamente bajo la referencia de conexión `"bd"` provista por el host de Aspire.
4. **Endpoints de Características (Vertical Slices)**:
   - **Crear Usuario** ([CreateUsuario.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Features/Usuarios/CreateUsuario/CreateUsuario.cs)): Endpoint `POST /api/usuarios` que recibe un command, lo valida con `FluentValidation` y persiste el nuevo usuario.
   - **Obtener Usuarios** ([GetUsuarios.cs](file:///C:/Users/ASUS%20I7/Desktop/TestingFuncional/Api/Features/Usuarios/GetUsuarios/GetUsuarios.cs)): Endpoint `GET /api/usuarios` que retorna el listado de usuarios sembrados o registrados.



