using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Quipu.Api.Eventos;
using Quipu.Api.Seguridad;

namespace Quipu.Pruebas;

public sealed class EventosPruebas(Entorno entorno)
{
    /// <summary>Deja n eventos nuevos y devuelve sus identificadores.</summary>
    private async Task<List<long>> TransferirAsync(int n)
    {
        var cliente = await entorno.EntrarAsync(Rol.Cliente);
        var operador = await entorno.EntrarAsync(Rol.Operador);
        var (a, b) = (await cliente.AbrirAsync(), await cliente.AbrirAsync());
        await operador.DepositarAsync(a, n);
        for (var i = 0; i < n; i++)
        {
            (await cliente.TransferirAsync(a, b, 1)).EnsureSuccessStatusCode();
        }

        Assert.Equal(HttpStatusCode.Conflict, (await cliente.TransferirAsync(a, b, 1)).StatusCode);
        var origen = $"\"origenId\":{a},";
        return await entorno.UsarDbAsync(db =>
            db.Eventos.Where(e => e.Cuerpo.Contains(origen)).Select(e => e.Id).ToListAsync());
    }

    private Despachador Nuevo(IDestinoDeEventos destino, TimeProvider reloj) => new(
        entorno.Services.GetRequiredService<IServiceScopeFactory>(), destino, reloj, NullLogger<Despachador>.Instance);

    private Task<Evento> LeerAsync(long id) =>
        entorno.UsarDbAsync(db => db.Eventos.AsNoTracking().SingleAsync(e => e.Id == id));

    private static async Task VaciarAsync(Despachador d)
    {
        while (await d.EntregarAsync(default) > 0) { }
    }

    [Fact]
    public async Task Cada_transferencia_hecha_deja_un_evento_y_las_rechazadas_ninguno() =>
        Assert.Equal(3, (await TransferirAsync(3)).Count);

    [Fact]
    public async Task La_entrega_sigue_la_traza_del_pedido()
    {
        using var oyente = new ActivityListener
        {
            ShouldListenTo = f => f.Name == Quipu.Api.Observabilidad.Fuente.Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
        };
        ActivitySource.AddActivityListener(oyente);
        var id = (await TransferirAsync(1)).Single();
        var guardada = (await LeerAsync(id)).Traza;
        Assert.NotNull(guardada);
        var vistas = new ConcurrentDictionary<long, string?>();
        var destino = new DestinoDePrueba { Antes = e => { vistas[e.Id] = Activity.Current?.ParentId; return Task.CompletedTask; } };
        await VaciarAsync(Nuevo(destino, new FakeTimeProvider(DateTimeOffset.UtcNow.AddMinutes(2))));
        Assert.Equal(guardada, vistas[id]);
    }

    [Fact]
    public async Task Varios_despachadores_no_entregan_dos_veces()
    {
        var ids = await TransferirAsync(30);
        var recibidos = new ConcurrentQueue<long>();
        var destino = new DestinoDePrueba { Antes = e => { recibidos.Enqueue(e.Id); return Task.Delay(2); } };
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => VaciarAsync(Nuevo(destino, TimeProvider.System))));
        Assert.Equal(recibidos.Count, recibidos.Distinct().Count());
        // Otra prueba en paralelo pudo entregar alguno: lo que importa es que ninguno quede pendiente.
        foreach (var id in ids)
        {
            Assert.NotNull((await LeerAsync(id)).EntregadoEl);
        }
    }

    [Fact]
    public async Task Si_el_destino_falla_se_reintenta_mas_tarde()
    {
        var id = (await TransferirAsync(1)).Single();
        // Este reloj va adelantado, así nadie más en la corrida toca la reserva.
        var reloj = new FakeTimeProvider(DateTimeOffset.UtcNow.AddMinutes(5));
        var caido = true;
        var destino = new DestinoDePrueba
        {
            Antes = e => caido && e.Id == id ? throw new HttpRequestException("caído") : Task.CompletedTask,
        };
        var despachador = Nuevo(destino, reloj);

        await VaciarAsync(despachador);
        var evento = await LeerAsync(id);
        Assert.Null(evento.EntregadoEl);
        Assert.Equal("caído", evento.UltimoError);
        Assert.Equal(reloj.GetUtcNow() + TimeSpan.FromSeconds(Math.Pow(2, evento.Intentos)), evento.ProximoIntentoEl, TimeSpan.FromSeconds(1));

        caido = false;
        await VaciarAsync(despachador);
        Assert.DoesNotContain(destino.Recibidos, e => e.Id == id); // Todavía no toca.
        reloj.Advance(TimeSpan.FromMinutes(1));
        await VaciarAsync(despachador);
        Assert.Contains(destino.Recibidos, e => e.Id == id);
        Assert.NotNull((await LeerAsync(id)).EntregadoEl);
    }

    [Fact]
    public async Task Si_el_servidor_muere_a_medio_envio_otro_lo_retoma()
    {
        var id = (await TransferirAsync(1)).Single();
        var reloj = new FakeTimeProvider(DateTimeOffset.UtcNow.AddMinutes(20));
        using var muerte = new CancellationTokenSource();
        var primero = new DestinoDePrueba
        {
            Antes = e =>
            {
                if (e.Id != id)
                {
                    return Task.CompletedTask;
                }

                muerte.Cancel();
                throw new OperationCanceledException(muerte.Token);
            },
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            while (true)
            {
                await Nuevo(primero, reloj).EntregarAsync(muerte.Token);
            }
        });

        var segundo = new DestinoDePrueba();
        await VaciarAsync(Nuevo(segundo, reloj));
        Assert.DoesNotContain(segundo.Recibidos, e => e.Id == id); // Sigue reservado.
        reloj.Advance(TimeSpan.FromMinutes(2));
        await VaciarAsync(Nuevo(segundo, reloj));
        Assert.Contains(segundo.Recibidos, e => e.Id == id);
    }
}
