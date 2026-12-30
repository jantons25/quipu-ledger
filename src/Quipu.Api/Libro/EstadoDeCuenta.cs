using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Quipu.Api.Datos;

namespace Quipu.Api.Libro;

public sealed record LineaDeEstado(
    long AsientoId, DateTimeOffset Fecha, string Descripcion, decimal Cargo, decimal Abono, decimal Saldo);

public sealed record EstadoDeCuenta(
    long CuentaId, DateOnly Desde, DateOnly Hasta, decimal SaldoInicial, decimal TotalCargos, decimal TotalAbonos,
    decimal SaldoFinal, IReadOnlyList<LineaDeEstado> Movimientos);

public sealed class PeriodoInvalidoException()
    : ReglaException($"El periodo debe ir de la fecha menor a la mayor y abarcar hasta {EstadosDeCuenta.MaximoDias} días");

public sealed class EstadosDeCuenta(QuipuDb db)
{
    public const int MaximoDias = 93;

    // Perú no cambia de hora. El día del cliente empieza a medianoche en Lima, no en Londres.
    private static readonly TimeSpan Lima = TimeSpan.FromHours(-5);

    /// <summary>Las dos fechas se incluyen completas.</summary>
    public async Task<EstadoDeCuenta> ObtenerAsync(long cuentaId, DateOnly desde, DateOnly hasta, CancellationToken ct)
    {
        if (hasta < desde || hasta.DayNumber - desde.DayNumber >= MaximoDias)
        {
            throw new PeriodoInvalidoException();
        }

        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var orden = (SqlCommand)db.Database.GetDbConnection().CreateCommand();
            orden.CommandText = "dbo.EstadoDeCuenta";
            orden.CommandType = CommandType.StoredProcedure;
            orden.Parameters.Add(new("@CuentaId", SqlDbType.BigInt) { Value = cuentaId });
            orden.Parameters.Add(Instante("@Desde", desde));
            orden.Parameters.Add(Instante("@Hasta", hasta.AddDays(1)));
            await using var lector = await orden.ExecuteReaderAsync(ct);
            var inicial = await lector.ReadAsync(ct) ? lector.GetDecimal(0) : 0;
            await lector.NextResultAsync(ct);
            var lineas = new List<LineaDeEstado>();
            while (await lector.ReadAsync(ct))
            {
                lineas.Add(new(lector.GetInt64(0), lector.GetDateTimeOffset(1), lector.GetString(2),
                    lector.GetDecimal(3), lector.GetDecimal(4), lector.GetDecimal(5)));
            }

            return new(cuentaId, desde, hasta, inicial, lineas.Sum(l => l.Cargo), lineas.Sum(l => l.Abono),
                lineas.Count > 0 ? lineas[^1].Saldo : inicial, lineas);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private static SqlParameter Instante(string nombre, DateOnly dia) => new(nombre, SqlDbType.DateTimeOffset)
    {
        Scale = 3,
        Value = new DateTimeOffset(dia.ToDateTime(TimeOnly.MinValue), Lima),
    };
}
