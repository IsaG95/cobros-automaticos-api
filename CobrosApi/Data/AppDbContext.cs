using CobrosApi.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CobrosApi.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Cobro> Cobros => Set<Cobro>();
    public DbSet<Auditoria> Auditorias => Set<Auditoria>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Cliente>(entity =>
        {
            entity.ToTable("clientes");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Nombre).IsRequired().HasMaxLength(150);
            entity.Property(c => c.Dpi).IsRequired().HasMaxLength(25);
            entity.HasIndex(c => c.Dpi).IsUnique();
            entity.Property(c => c.Email).HasMaxLength(150);
            entity.Property(c => c.Telefono).HasMaxLength(30);
        });

        modelBuilder.Entity<Cobro>(entity =>
        {
            entity.ToTable("cobros");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Monto).HasPrecision(18, 2);
            entity.Property(c => c.Moneda).IsRequired().HasMaxLength(10);
            entity.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
            entity.Property(c => c.ReferenciaExterna).IsRequired().HasMaxLength(100);

            entity.HasOne(c => c.Cliente)
                  .WithMany(cl => cl.Cobros)
                  .HasForeignKey(c => c.ClienteId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Auditoria>(entity =>
        {
            entity.ToTable("auditoria");
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Evento).IsRequired().HasMaxLength(100);
            entity.Property(a => a.ResumenPayload).IsRequired();
            entity.Property(a => a.UsuarioSistema).IsRequired().HasMaxLength(100);
        });
    }
}