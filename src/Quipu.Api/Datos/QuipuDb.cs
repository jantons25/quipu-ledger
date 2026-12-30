using Microsoft.EntityFrameworkCore;
using Quipu.Api.Libro;

namespace Quipu.Api.Datos;

public sealed class QuipuDb(DbContextOptions<QuipuDb> opciones) : DbContext(opciones)
{
    public DbSet<Cuenta> Cuentas => Set<Cuenta>();
    public DbSet<Asiento> Asientos => Set<Asiento>();
    public DbSet<Movimiento> Movimientos => Set<Movimiento>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(19, 2);
        configurationBuilder.Properties<DateTimeOffset>().HavePrecision(3);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Cuenta>(c =>
        {
            c.Property(x => x.Titular).HasMaxLength(120);
            c.Property(x => x.Moneda).HasConversion<string>().HasMaxLength(3);
            c.ToTable(t => t.HasCheckConstraint("CK_Cuentas_Saldo", "EsDeSistema = 1 OR Saldo >= 0"));
        });
        modelBuilder.Entity<Asiento>(a =>
        {
            a.Property(x => x.Descripcion).HasMaxLength(200);
            a.HasMany(x => x.Movimientos).WithOne().HasForeignKey(m => m.AsientoId)
                .OnDelete(DeleteBehavior.Restrict);
            a.Navigation(x => x.Movimientos).UsePropertyAccessMode(PropertyAccessMode.Field);
        });
        modelBuilder.Entity<Movimiento>(m =>
        {
            m.HasKey(x => new { x.AsientoId, x.CuentaId });
            m.HasOne<Cuenta>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.Restrict);
            m.ToTable(t => t.HasCheckConstraint(
                "CK_Movimientos_UnLado", "(Debito > 0 AND Credito = 0) OR (Debito = 0 AND Credito > 0)"));
        });
    }
}
