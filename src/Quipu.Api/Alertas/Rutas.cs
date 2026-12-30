using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Quipu.Api.Datos;
using Quipu.Api.Libro;
using Quipu.Api.Seguridad;

namespace Quipu.Api.Alertas;

public sealed record Evidencia(string Id, string Porque);

public sealed record Veredicto(
    Decision Decision, string Confianza, string Resumen, IReadOnlyList<Evidencia> Evidencias,
    IReadOnlyList<string> Politicas, bool IntentoDeManipulacion);

public sealed record VistaAlerta(
    long Id, string Motivo, Situacion Situacion, DateTimeOffset CreadaEl, long TransferenciaId, long OrigenId,
    string Origen, long DestinoId, string Destino, decimal Monto, string Descripcion, string? Modelo,
    Veredicto? Veredicto,
    string? SinVeredictoPorque, Decision? Decision, string? DecididaPor, string? Comentario);

public sealed record Decidir(Decision Decision, [StringLength(500)] string? Comentario);

public sealed class AlertaInexistenteException(long id) : ReglaException($"La alerta {id} no existe");

public static class Rutas
{
    public static void MapearAlertas(this IEndpointRouteBuilder app)
    {
        app.MapGet("/alertas", async (
            QuipuDb db, CancellationToken ct, long? antesDe = null, [Range(1, 200)] int limite = 50) =>
            await VerAsync(db.Alertas.Where(a => antesDe == null || a.Id < antesDe), db, limite, ct))
            .RequireAuthorization(Configuracion.VeTodo);

        app.MapPost("/alertas/{id:long}/decision", async (
            long id, Decidir pedido, ClaimsPrincipal quien, QuipuDb db, ClienteCentinela centinela, Vigilante vigilante,
            CancellationToken ct) =>
        {
            if (!Enum.IsDefined(pedido.Decision) || pedido.Decision == Decision.NoConcluyente)
            {
                throw new ReglaContableException("La decisión debe ser Fraude o Legitimo");
            }

            var alerta = await db.Alertas.SingleOrDefaultAsync(a => a.Id == id, ct) ?? throw new AlertaInexistenteException(id);
            if (alerta.Situacion is not (Situacion.EsperandoDecision or Situacion.Cerrada))
            {
                throw new YaDecididaException();
            }

            var usuarioId = quien.UsuarioId();
            var persona = await db.Usuarios.Where(u => u.Id == usuarioId).Select(u => u.Nombre).SingleAsync(ct);
            // Centinela desempata: si dos personas deciden a la vez, la segunda recibe 409.
            try
            {
                alerta.Aplicar(await centinela.DecidirAsync(
                    Vigilante.CasoId(id), new(pedido.Decision, persona, pedido.Comentario ?? ""), ct));
            }
            catch (YaDecididaException)
            {
                await vigilante.RevisarAsync(alerta.TransferenciaId, ct); // Trae la decisión que ya estaba tomada.
                throw;
            }

            await db.SaveChangesAsync(ct);
            return (await VerAsync(db.Alertas.Where(a => a.Id == id), db, 1, ct)).Single();
        }).RequireAuthorization(Configuracion.SoloOperador);
    }

    private static async Task<List<VistaAlerta>> VerAsync(IQueryable<Alerta> cuales, QuipuDb db, int limite, CancellationToken ct)
    {
        var filas = await (
            from a in cuales.AsNoTracking()
            join t in db.Transferencias on a.TransferenciaId equals t.Id
            join o in db.Cuentas on t.OrigenId equals o.Id
            join d in db.Cuentas on t.DestinoId equals d.Id
            orderby a.Id descending
            select new { a, t, Origen = o.Titular, Destino = d.Titular }).Take(limite).ToListAsync(ct);
        return [.. filas.Select(f => new VistaAlerta(
            f.a.Id, f.a.Motivo, f.a.Situacion, f.a.CreadaEl, f.t.Id, f.t.OrigenId, f.Origen, f.t.DestinoId, f.Destino,
            f.t.Monto, f.t.Descripcion, f.a.Modelo,
            f.a.Veredicto is null ? null : JsonSerializer.Deserialize<Veredicto>(f.a.Veredicto, ClienteCentinela.Json),
            f.a.SinVeredictoPorque, f.a.Decision, f.a.DecididaPor, f.a.Comentario))];
    }
}
