using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Quipu.Api.Datos;
using Quipu.Api.Eventos;
using Quipu.Api.Libro;
using Quipu.Api.Transferencias;

namespace Quipu.Api.Alertas;

/// <summary>Decide qué transferencias merecen una mirada y arma el caso para centinela.</summary>
public sealed class Vigilante(QuipuDb db, ClienteCentinela centinela, TimeProvider reloj)
{
    private const int MaximoMovimientos = 300;
    private const int MinimoDeHistoria = 3;
    private const decimal VecesLoHabitual = 5;
    private const decimal MontoAltoADestinoNuevo = 1000;
    private const string SinDato = "Sin dato"; // Quipu no sabe desde qué ciudad se paga y no lo inventa.
    private static readonly TimeSpan Historia = TimeSpan.FromDays(90);

    private sealed record Linea(
        long AsientoId, DateTimeOffset Fecha, string Concepto, decimal Debito, decimal Credito,
        long OtraId, string Otra, bool EsCaja, string? Dispositivo);

    public async Task RevisarAsync(long transferenciaId, CancellationToken ct)
    {
        var transferencia = await db.Transferencias.AsNoTracking().SingleAsync(t => t.Id == transferenciaId, ct);
        var lineas = await HistoriaAsync(transferencia, ct);
        var alerta = await db.Alertas.SingleOrDefaultAsync(a => a.TransferenciaId == transferenciaId, ct);
        if (alerta is null)
        {
            var cuenta = await db.Cuentas.AsNoTracking().SingleAsync(c => c.Id == transferencia.OrigenId, ct);
            // Centinela razona en soles; mandarle dólares le haría comparar mal.
            if (cuenta.Moneda != Moneda.PEN || MotivoPara(transferencia, lineas) is not { } motivo)
            {
                return;
            }

            alerta = Alerta.Nueva(transferenciaId, motivo, reloj.GetUtcNow());
            db.Alertas.Add(alerta);
            await db.SaveChangesAsync(ct); // Antes de enviar: si centinela no responde, la alerta ya se ve.
        }

        var caso = await ArmarAsync(alerta, transferencia, lineas, ct);
        alerta.Aplicar(await centinela.EnviarAsync(caso, ct));
        await db.SaveChangesAsync(ct);
    }

    internal static string CasoId(long alertaId) => string.Create(CultureInfo.InvariantCulture, $"QL-{alertaId}");

    private static string? MotivoPara(Transferencia t, List<Linea> lineas)
    {
        var previas = lineas.Where(l => l.AsientoId < t.AsientoId).ToList();
        var salidas = previas.Where(l => l.Debito > 0).Select(l => l.Debito).Order().ToList();
        if (salidas.Count >= MinimoDeHistoria && t.Monto >= VecesLoHabitual * Mediana(salidas))
        {
            return string.Create(CultureInfo.InvariantCulture,
                $"Monto {t.Monto / Mediana(salidas):0.0} veces mayor que la salida habitual");
        }

        return t.Monto >= MontoAltoADestinoNuevo && previas.All(l => l.OtraId != t.DestinoId)
            ? "Primer pago a este destino y por un monto alto"
            : null;
    }

    private static decimal Mediana(List<decimal> ordenados) =>
        (ordenados[(ordenados.Count - 1) / 2] + ordenados[ordenados.Count / 2]) / 2;

    private async Task<List<Linea>> HistoriaAsync(Transferencia t, CancellationToken ct)
    {
        var desde = t.CreadaEl - Historia;
        var lineas = await (
            from m in db.Movimientos.AsNoTracking()
            where m.CuentaId == t.OrigenId && m.AsientoId <= t.AsientoId && m.RegistradoEl >= desde
            orderby m.AsientoId descending
            join a in db.Asientos on m.AsientoId equals a.Id
            join otra in db.Movimientos on m.AsientoId equals otra.AsientoId
            where otra.CuentaId != m.CuentaId
            join c in db.Cuentas on otra.CuentaId equals c.Id
            join p in db.Transferencias on (long?)m.AsientoId equals p.AsientoId into pagos
            from p in pagos.DefaultIfEmpty()
            select new Linea(m.AsientoId, m.RegistradoEl, a.Descripcion, m.Debito, m.Credito,
                c.Id, c.Titular, c.EsDeSistema, p == null ? null : p.Dispositivo))
            .Take(MaximoMovimientos).ToListAsync(ct);
        lineas.Reverse();
        return lineas;
    }

    private async Task<Caso> ArmarAsync(Alerta alerta, Transferencia t, List<Linea> lineas, CancellationToken ct)
    {
        var cuenta = await db.Cuentas.AsNoTracking().SingleAsync(c => c.Id == t.OrigenId, ct);
        // Conocido es el equipo que ya se usó antes de este pago, no el que se usa en él.
        var dispositivos = await db.Transferencias
            .Where(x => x.UsuarioId == t.UsuarioId && x.Id < t.Id && x.Dispositivo != null)
            .Select(x => x.Dispositivo!).Distinct().Take(20).ToListAsync(ct);
        var id = CasoId(alerta.Id);
        return new(
            id,
            new($"{id}-A", Movimiento(t.AsientoId!.Value), alerta.CreadaEl, alerta.Motivo),
            new(Cuenta(cuenta.Id), cuenta.Titular, "persona", SinDato, cuenta.AbiertaEl, dispositivos),
            [.. lineas.Select(l => new MovimientoDelCaso(
                Movimiento(l.AsientoId), l.Fecha, l.Debito > 0 ? "salida" : "entrada",
                (long)((l.Debito + l.Credito) * 100), Cuenta(l.OtraId), l.Otra, l.EsCaja ? "caja" : "app",
                SinDato, l.Dispositivo, l.Concepto))],
            []);

        static string Movimiento(long asiento) => string.Create(CultureInfo.InvariantCulture, $"MOV-{asiento}");
        static string Cuenta(long id) => string.Create(CultureInfo.InvariantCulture, $"CTA-{id}");
    }
}

/// <summary>Recibe los eventos del despachador, que ya reintenta si algo falla.</summary>
public sealed class DestinoCentinela(IServiceScopeFactory ambitos) : IDestinoDeEventos
{
    public async Task EnviarAsync(Evento evento, CancellationToken ct)
    {
        if (evento.Tipo != Evento.TransferenciaHecha)
        {
            return;
        }

        var hecha = JsonSerializer.Deserialize<VistaTransferencia>(evento.Cuerpo, JsonSerializerOptions.Web)!;
        await using var ambito = ambitos.CreateAsyncScope();
        await ambito.ServiceProvider.GetRequiredService<Vigilante>().RevisarAsync(hecha.Id, ct);
    }
}

/// <summary>Pregunta por las alertas en investigación hasta que tengan veredicto.</summary>
public sealed class ConsultorDeVeredictos(IServiceScopeFactory ambitos, TimeProvider reloj, ILogger<ConsultorDeVeredictos> log)
    : BackgroundService
{
    private static readonly TimeSpan Pausa = TimeSpan.FromSeconds(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(Pausa, reloj, stoppingToken);
            try
            {
                await ConsultarAsync(stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                log.LogWarning(e, "No se pudo consultar a centinela");
            }
        }
    }

    public async Task ConsultarAsync(CancellationToken ct)
    {
        await using var ambito = ambitos.CreateAsyncScope();
        var db = ambito.ServiceProvider.GetRequiredService<QuipuDb>();
        var pendientes = await db.Alertas.AsNoTracking()
            .Where(a => a.Situacion == Situacion.Investigando)
            .OrderBy(a => a.Id).Select(a => a.TransferenciaId).Take(20).ToListAsync(ct);
        foreach (var id in pendientes)
        {
            await ambito.ServiceProvider.GetRequiredService<Vigilante>().RevisarAsync(id, ct);
        }
    }
}
