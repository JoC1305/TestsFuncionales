using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Api.Infrastructure.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options) { }

    public DbSet<Usuario> Usuarios => Set<Usuario>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Mapeo de la Entidad Usuario
        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Nombre).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Apellido).IsRequired().HasMaxLength(100);

            // Mapeo del Objeto de Valor 'Email' (Vogen) usando Value Converter
            entity
                .Property(e => e.Email)
                .HasConversion(email => email.Value, value => Email.From(value))
                .HasColumnName("Email")
                .IsRequired()
                .HasMaxLength(255);

            // Filtro para Soft Delete
            entity.HasQueryFilter(e => !e.IsDeleted);
        });
    }
}
