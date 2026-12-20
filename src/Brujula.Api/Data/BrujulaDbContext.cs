using Brujula.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Brujula.Api.Data;

public class BrujulaDbContext : DbContext
{
    public BrujulaDbContext(DbContextOptions<BrujulaDbContext> options) : base(options) { }

    public DbSet<Contacto> Contactos => Set<Contacto>();
    public DbSet<Autorizacion> Autorizaciones => Set<Autorizacion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Contacto>(e =>
        {
            e.ToTable("Contacto");
            e.HasKey(c => c.Id);
            e.Property(c => c.Nombre).HasMaxLength(80).IsRequired();
            e.Property(c => c.Correo).HasMaxLength(254).IsRequired();
            e.Property(c => c.CorreoNormalizado).HasMaxLength(254).IsRequired();
            e.Property(c => c.Celular).HasMaxLength(10);
            e.Property(c => c.Ciudad).HasMaxLength(50).IsRequired();
            e.Property(c => c.CreadoUtc).HasColumnType("datetime2");

            // EL índice UNIQUE que evita duplicados del incidente
            e.HasIndex(c => c.CorreoNormalizado)
             .IsUnique()
             .HasDatabaseName("UX_Contacto_CorreoNormalizado");

            // Índice para filtro por ciudad (pantalla de audiencia)
            e.HasIndex(c => c.Ciudad)
             .HasDatabaseName("IX_Contacto_Ciudad");
        });

        modelBuilder.Entity<Autorizacion>(e =>
        {
            e.ToTable("Autorizacion");
            e.HasKey(a => a.Id);
            e.Property(a => a.Canal).HasMaxLength(20).IsRequired();
            e.Property(a => a.Tipo).HasMaxLength(10).IsRequired();
            e.Property(a => a.VersionPolitica).HasMaxLength(50).IsRequired();
            e.Property(a => a.Campana).HasMaxLength(50);
            e.Property(a => a.Origen).HasMaxLength(30).IsRequired();
            e.Property(a => a.FechaUtc).HasColumnType("datetime2");

            e.HasOne(a => a.Contacto)
             .WithMany(c => c.Autorizaciones)
             .HasForeignKey(a => a.ContactoId)
             .OnDelete(DeleteBehavior.Restrict); // no borrar en cascada: la ley exige trazabilidad

            // Índice para "último evento por contacto y canal"
            e.HasIndex(a => new { a.ContactoId, a.Canal, a.FechaUtc })
             .HasDatabaseName("IX_Autorizacion_Contacto_Canal_Fecha");
        });
    }
}