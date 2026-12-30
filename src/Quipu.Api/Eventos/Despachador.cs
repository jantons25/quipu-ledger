using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Quipu.Api.Datos;

namespace Quipu.Api.Eventos;

/// <summary>Entrega los eventos pendientes al menos una vez. Pueden correr varios a la vez.</summary>
public sealed class Despachador(
    IServiceScopeFactory ambitos, IDestinoDeEventos destino, TimeProvider reloj, ILogger<Despachador> log)
    : BackgroundService
{
    private const int Lote = 20;
    private static readonly TimeSpan Reserva = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var entregados = 0;
            try
            {
                entregados = await EntregarAsync(stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "No se pudieron leer los eventos pendientes");
            }

            if (entregados < Lote)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), reloj, stoppingToken);
            }
        }
    }

    /// <summary>
    /// Primero reserva un lote y después lo envía, sin transacción abierta mientras espera a la red.
    /// Si el servidor muere en el medio, la reserva vence y otro lo vuelve a intentar.
    /// </summary>
    public async Task<int> EntregarAsync(CancellationToken ct)
    {
        await using var ambito = ambitos.CreateAsyncScope();
        var db = ambito.ServiceProvider.GetRequiredService<QuipuDb>();
        var ahora = reloj.GetUtcNow();
        // READPAST salta lo que otro despachador está reservando, en vez de esperarlo.
        var lote = await db.Eventos.FromSql($"""
            WITH pendientes AS (
                SELECT TOP ({Lote}) * FROM Eventos WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE EntregadoEl IS NULL AND ProximoIntentoEl <= {ahora} ORDER BY Id)
            UPDATE pendientes SET ProximoIntentoEl = {ahora + Reserva}, Intentos = Intentos + 1
            OUTPUT inserted.*
            """).AsNoTracking().ToListAsync(ct);
        foreach (var evento in lote.OrderBy(e => e.Id))
        {
            using var tramo = Observabilidad.Fuente.StartActivity("entregar evento", ActivityKind.Producer, evento.Traza);
            tramo?.SetTag("evento.id", evento.Id);
            try
            {
                await destino.EnviarAsync(evento, ct);
                await db.Eventos.Where(e => e.Id == evento.Id).ExecuteUpdateAsync(
                    e => e.SetProperty(x => x.EntregadoEl, reloj.GetUtcNow()).SetProperty(x => x.UltimoError, (string?)null), ct);
            }
            catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                tramo?.SetStatus(ActivityStatusCode.Error, e.Message);
                log.LogWarning(e, "Falló el intento {Intento} del evento {Id}", evento.Intentos, evento.Id);
                // 2, 4, 8… segundos, con una hora de máximo.
                var espera = TimeSpan.FromSeconds(Math.Min(3600, Math.Pow(2, Math.Min(evento.Intentos, 12))));
                var mensaje = e.Message.Length > 500 ? e.Message[..500] : e.Message;
                await db.Eventos.Where(x => x.Id == evento.Id).ExecuteUpdateAsync(
                    x => x.SetProperty(y => y.ProximoIntentoEl, reloj.GetUtcNow() + espera)
                        .SetProperty(y => y.UltimoError, mensaje), ct);
            }
        }

        return lote.Count;
    }
}
