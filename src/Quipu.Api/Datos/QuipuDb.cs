using Microsoft.EntityFrameworkCore;
using Quipu.Api.Alertas;
using Quipu.Api.Eventos;
using Quipu.Api.Libro;
using Quipu.Api.Seguridad;
using Quipu.Api.Transferencias;

namespace Quipu.Api.Datos;

public sealed class QuipuDb(DbContextOptions<QuipuDb> opciones) : DbContext(opciones)
{
    public DbSet<Cuenta> Cuentas => Set<Cuenta>();
    public DbSet<Asiento> Asientos => Set<Asiento>();
    public DbSet<Movimiento> Movimientos => Set<Movimiento>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Transferencia> Transferencias => Set<Transferencia>();
    public DbSet<Alerta> Alertas => Set<Alerta>();
    public DbSet<Evento> Eventos => Set<Evento>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(19, 2);
        configurationBuilder.Properties<DateTimeOffset>().HavePrecision(3);
        configurationBuilder.DefaultTypeMapping<decimal>().HasPrecision(38, 2); // Sumas de la auditoría.
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Cuenta>(c =>
        {
            c.Property(x => x.Titular).HasMaxLength(120);
            c.Property(x => x.Moneda).HasConversion<string>().HasMaxLength(3);
            c.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            c.ToTable(t => t.HasCheckConstraint("CK_Cuentas_Saldo", "EsDeSistema = 1 OR Saldo >= 0"));
        });
        modelBuilder.Entity<Asiento>(a =>
        {
            a.Property(x => x.Descripcion).HasMaxLength(200);
            a.HasMany(x => x.Movimientos).WithOne().HasForeignKey(m => m.AsientoId)
                .OnDelete(DeleteBehavior.Restrict);
            a.Navigation(x => x.Movimientos).UsePropertyAccessMode(PropertyAccessMode.Field);
        });
        modelBuilder.Entity<Usuario>(u =>
        {
            u.Property(x => x.Alias).HasMaxLength(60);
            u.Property(x => x.Nombre).HasMaxLength(120);
            u.Property(x => x.ResumenClave).HasMaxLength(200);
            u.HasIndex(x => x.Alias).IsUnique();
        });
        modelBuilder.Entity<Transferencia>(t =>
        {
            t.Property(x => x.Clave).HasMaxLength(100).UseCollation("Latin1_General_100_BIN2");
            t.Property(x => x.HuellaPedido).HasColumnType("binary(32)");
            t.Property(x => x.Descripcion).HasMaxLength(200);
            t.Property(x => x.Dispositivo).HasMaxLength(64);
            t.HasIndex(x => new { x.UsuarioId, x.Clave }).IsUnique();
            t.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            t.HasOne<Asiento>().WithMany().HasForeignKey(x => x.AsientoId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Alerta>(a =>
        {
            a.Property(x => x.Motivo).HasMaxLength(200);
            a.Property(x => x.Modelo).HasMaxLength(60);
            a.Property(x => x.SinVeredictoPorque).HasMaxLength(500);
            a.Property(x => x.DecididaPor).HasMaxLength(120);
            a.Property(x => x.Comentario).HasMaxLength(500);
            a.HasIndex(x => x.TransferenciaId).IsUnique();
            a.HasIndex(x => x.Situacion);
            a.HasOne<Transferencia>().WithOne().HasForeignKey<Alerta>(x => x.TransferenciaId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Evento>(e =>
        {
            e.Property(x => x.Tipo).HasMaxLength(60);
            e.Property(x => x.Traza).HasMaxLength(55).IsUnicode(false);
            e.Property(x => x.UltimoError).HasMaxLength(500);
            // Solo indexa lo pendiente: no crece con la historia.
            e.HasIndex(x => x.ProximoIntentoEl).HasFilter("EntregadoEl IS NULL");
        });
        modelBuilder.Entity<Movimiento>(m =>
        {
            m.HasKey(x => new { x.AsientoId, x.CuentaId });
            // Para el estado de cuenta: trae todo lo que necesita sin volver a la tabla.
            m.HasIndex(x => new { x.CuentaId, x.RegistradoEl, x.AsientoId })
                .IncludeProperties(x => new { x.Debito, x.Credito, x.SaldoPosterior });
            m.HasIndex(x => x.CuentaId);
            m.HasOne<Cuenta>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.Restrict);
            m.ToTable(t => t.HasCheckConstraint(
                "CK_Movimientos_UnLado", "(Debito > 0 AND Credito = 0) OR (Debito = 0 AND Credito > 0)"));
        });
    }
}
