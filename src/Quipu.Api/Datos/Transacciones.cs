using System.Data;
using Microsoft.EntityFrameworkCore;

namespace Quipu.Api.Datos;

public static class Transacciones
{
    /// <summary>
    /// Si SQL Server corta la conexión o elige esta transacción para romper un abrazo mortal, se
    /// repite entera desde cero. Por eso el trabajo no debe tener efectos fuera de la base.
    /// </summary>
    public static Task<T> EnTransaccionAsync<T>(
        this QuipuDb db, Func<CancellationToken, Task<T>> trabajo, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            var resultado = await trabajo(ct);
            await tx.CommitAsync(ct);
            return resultado;
        });
}
