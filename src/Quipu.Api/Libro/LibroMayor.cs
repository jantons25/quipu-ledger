using Microsoft.EntityFrameworkCore;
using Quipu.Api.Datos;

namespace Quipu.Api.Libro;

/// <summary>La única puerta de entrada al libro. Nadie más cambia un saldo.</summary>
public sealed class LibroMayor(QuipuDb db, TimeProvider reloj)
{
    /// <summary>Necesita una transacción abierta: así quien llama guarda lo suyo en el mismo acto.</summary>
    public async Task<Asiento> RegistrarAsync(
        TipoAsiento tipo, string descripcion, IReadOnlyCollection<Linea> lineas, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Registrar un asiento requiere una transacción");
        }

        var cuentas = new Dictionary<long, Cuenta>();
        // Siempre en el mismo orden: si A paga a B mientras B paga a A, una espera y no se traban.
        foreach (var id in lineas.Select(l => l.CuentaId).Distinct().Order())
        {
            var cuenta = await db.Cuentas
                .FromSql($"SELECT * FROM Cuentas WITH (UPDLOCK, ROWLOCK) WHERE Id = {id}")
                .SingleOrDefaultAsync(ct);
            cuentas[id] = cuenta ?? throw new CuentaInexistenteException(id);
        }

        var asiento = Asiento.Crear(tipo, descripcion, lineas, cuentas, reloj.GetUtcNow());
        db.Asientos.Add(asiento);
        await db.SaveChangesAsync(ct);
        return asiento;
    }
}
