using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Quipu.Api.Datos;

namespace Quipu.Api.Libro;

public sealed record AbrirCuenta([Required, StringLength(120, MinimumLength = 2)] string Titular, Moneda Moneda);

public sealed record Depositar(long CuentaId, decimal Monto, [Required, StringLength(200)] string Descripcion);

public sealed record VistaCuenta(long Id, string Titular, Moneda Moneda, decimal Saldo, DateTimeOffset AbiertaEl);

public sealed record VistaMovimiento(
    long AsientoId, DateTimeOffset Fecha, string Descripcion, decimal Cargo, decimal Abono, decimal Saldo);

public sealed record Sello([Required] string Valor);

public static class Rutas
{
    public static void MapearCuentas(this IEndpointRouteBuilder app)
    {
        app.MapPost("/cuentas", async (AbrirCuenta pedido, QuipuDb db, TimeProvider reloj, CancellationToken ct) =>
        {
            var cuenta = Cuenta.DeCliente(pedido.Titular.Trim(), pedido.Moneda, reloj.GetUtcNow());
            db.Cuentas.Add(cuenta);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"/cuentas/{cuenta.Id}", Ver(cuenta));
        });

        app.MapGet("/cuentas/{id:long}", async (long id, QuipuDb db, CancellationToken ct) =>
            await db.Cuentas.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id && !c.EsDeSistema, ct) is { } c
                ? Ver(c)
                : throw new CuentaInexistenteException(id));

        app.MapGet("/cuentas/{id:long}/movimientos", async (
            long id, QuipuDb db, CancellationToken ct, long? antesDe = null, [Range(1, 200)] int limite = 50) =>
            await db.Movimientos.AsNoTracking()
                .Where(m => m.CuentaId == id && (antesDe == null || m.AsientoId < antesDe))
                .OrderByDescending(m => m.AsientoId)
                .Take(limite)
                .Join(db.Asientos, m => m.AsientoId, a => a.Id, (m, a) => new { m, a })
                .OrderByDescending(x => x.a.Id)
                .Select(x => new VistaMovimiento(
                    x.a.Id, x.m.RegistradoEl, x.a.Descripcion, x.m.Debito, x.m.Credito, x.m.SaldoPosterior))
                .ToListAsync(ct));

        app.MapPost("/depositos", async (Depositar pedido, QuipuDb db, LibroMayor libro, CancellationToken ct) =>
        {
            var asiento = await db.EnTransaccionAsync(async ct =>
            {
                var moneda = await db.Cuentas
                    .Where(c => c.Id == pedido.CuentaId && !c.EsDeSistema)
                    .Select(c => (Moneda?)c.Moneda)
                    .SingleOrDefaultAsync(ct) ?? throw new CuentaInexistenteException(pedido.CuentaId);
                var caja = await db.Cuentas
                    .Where(c => c.EsDeSistema && c.Moneda == moneda && c.Naturaleza == Naturaleza.Deudora)
                    .Select(c => c.Id)
                    .SingleAsync(ct);
                return await libro.RegistrarAsync(
                    TipoAsiento.Deposito,
                    pedido.Descripcion,
                    [Linea.Debitar(caja, pedido.Monto), Linea.Acreditar(pedido.CuentaId, pedido.Monto)],
                    ct);
            }, ct);
            return TypedResults.Created((string?)null, new { asientoId = asiento.Id });
        });
    }

    public static void MapearAuditoria(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/auditoria");
        grupo.MapGet("/cuadre", (Auditoria a, CancellationToken ct) => a.CuadrarAsync(ct));
        grupo.MapPost("/sellos", async (Auditoria a, CancellationToken ct) => new Sello(await a.SellarAsync(ct)));
        grupo.MapPost("/verificacion", (Sello sello, Auditoria a, CancellationToken ct) =>
            a.VerificarAsync(sello.Valor, ct));
    }

    private static VistaCuenta Ver(Cuenta c) => new(c.Id, c.Titular, c.Moneda, c.Saldo, c.AbiertaEl);
}
