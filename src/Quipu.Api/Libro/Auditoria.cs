using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Quipu.Api.Datos;

namespace Quipu.Api.Libro;

public sealed record Cuadre(
    decimal Debitos, decimal Creditos, int AsientosDescuadrados, int SaldosQueNoCoinciden)
{
    public bool Cuadra => Debitos == Creditos && AsientosDescuadrados == 0 && SaldosQueNoCoinciden == 0;
}

public sealed record Integridad(bool Intacta, string? Problema);

/// <summary>Vuelve a sumar todo desde los movimientos, sin confiar en los saldos guardados.</summary>
public sealed class Auditoria(QuipuDb db)
{
    public Task<Cuadre> CuadrarAsync(CancellationToken ct) =>
        db.Database.SqlQuery<Cuadre>($"""
            SELECT
                (SELECT COALESCE(SUM(Debito), 0) FROM Movimientos) AS Debitos,
                (SELECT COALESCE(SUM(Credito), 0) FROM Movimientos) AS Creditos,
                (SELECT COUNT(*) FROM (
                    SELECT a.Id FROM Asientos a LEFT JOIN Movimientos m ON m.AsientoId = a.Id
                    GROUP BY a.Id HAVING COUNT(m.CuentaId) < 2 OR SUM(m.Debito) <> SUM(m.Credito)) x
                ) AS AsientosDescuadrados,
                (SELECT COUNT(*) FROM Cuentas c OUTER APPLY (
                    SELECT COALESCE(SUM(m.Debito - m.Credito), 0) AS Deudor
                    FROM Movimientos m WHERE m.CuentaId = c.Id) s
                    WHERE c.Saldo <> CASE c.Naturaleza WHEN 1 THEN s.Deudor ELSE -s.Deudor END
                ) AS SaldosQueNoCoinciden
            """).AsAsyncEnumerable().SingleAsync(ct).AsTask();

    /// <summary>
    /// SQL Server encadena un resumen criptográfico de cada fila. Si alguien edita los archivos de
    /// la base por fuera, la cadena deja de coincidir con un resumen guardado antes en otro lugar.
    /// </summary>
    public async Task<string> SellarAsync(CancellationToken ct)
    {
        await using var orden = await OrdenAsync("sys.sp_generate_database_ledger_digest", ct);
        orden.CommandType = CommandType.StoredProcedure;
        return (string)(await orden.ExecuteScalarAsync(ct))!;
    }

    public async Task<Integridad> VerificarAsync(string sello, CancellationToken ct)
    {
        await using var orden = await OrdenAsync("sys.sp_verify_database_ledger", ct);
        orden.CommandType = CommandType.StoredProcedure;
        orden.CommandTimeout = 300;
        orden.Parameters.Add(new SqlParameter("@digests", SqlDbType.NVarChar, -1) { Value = sello });
        try
        {
            await orden.ExecuteNonQueryAsync(ct);
            return new(true, null);
        }
        catch (SqlException e)
        {
            return new(false, e.Message);
        }
    }

    private async Task<SqlCommand> OrdenAsync(string texto, CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        return new SqlCommand(texto, (SqlConnection)db.Database.GetDbConnection());
    }
}
