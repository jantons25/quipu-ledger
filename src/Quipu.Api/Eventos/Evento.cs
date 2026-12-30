using System.Diagnostics;
using System.Text.Json;

namespace Quipu.Api.Eventos;

/// <summary>
/// Un aviso para otros sistemas. Se guarda en la misma transacción que el dinero (patrón outbox):
/// si el pago existe, el aviso existe, aunque el servidor se apague un instante después.
/// </summary>
public sealed class Evento
{
    public const string TransferenciaHecha = "transferencia.hecha";

    private Evento() { }

    public long Id { get; private set; }
    public string Tipo { get; private set; } = "";
    public string Cuerpo { get; private set; } = "";
    /// <summary>Une la entrega con el pedido que la causó, aunque ocurra minutos después.</summary>
    public string? Traza { get; private set; }
    public DateTimeOffset CreadoEl { get; private set; }
    public DateTimeOffset ProximoIntentoEl { get; private set; }
    public DateTimeOffset? EntregadoEl { get; private set; }
    public int Intentos { get; private set; }
    public string? UltimoError { get; private set; }

    public static Evento De<T>(string tipo, T cuerpo, DateTimeOffset ahora) => new()
    {
        Tipo = tipo,
        Cuerpo = JsonSerializer.Serialize(cuerpo, JsonSerializerOptions.Web),
        Traza = Activity.Current?.Id,
        CreadoEl = ahora,
        ProximoIntentoEl = ahora,
    };
}

public interface IDestinoDeEventos
{
    /// <summary>Puede recibir el mismo evento dos veces: quien escucha lo reconoce por su Id.</summary>
    Task EnviarAsync(Evento evento, CancellationToken ct);
}

public sealed class DestinoRegistro(ILogger<DestinoRegistro> log) : IDestinoDeEventos
{
    public Task EnviarAsync(Evento evento, CancellationToken ct)
    {
        log.LogInformation("Evento {Id} de tipo {Tipo}", evento.Id, evento.Tipo);
        return Task.CompletedTask;
    }
}
