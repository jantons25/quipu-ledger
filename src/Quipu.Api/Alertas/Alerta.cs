namespace Quipu.Api.Alertas;

public enum Situacion
{
    /// <summary>Detectada, pero centinela todavía no la recibió.</summary>
    PorEnviar = 1,
    Investigando = 2,
    EsperandoDecision = 3,
    Cerrada = 4,
}

public enum Decision
{
    Fraude = 1,
    Legitimo = 2,
    NoConcluyente = 3,
}

/// <summary>Una transferencia sospechosa y lo que se sabe de ella. Nunca frena el pago: se revisa después.</summary>
public sealed class Alerta
{
    private Alerta() { }

    public long Id { get; private set; }
    public long TransferenciaId { get; private set; }
    public string Motivo { get; private set; } = "";
    public Situacion Situacion { get; private set; }

    /// <summary>Quién propuso el veredicto. «simulado» no es un modelo de IA.</summary>
    public string? Modelo { get; private set; }

    /// <summary>La propuesta del agente, tal como llegó.</summary>
    public string? Veredicto { get; private set; }
    public string? SinVeredictoPorque { get; private set; }
    public Decision? Decision { get; private set; }
    public string? DecididaPor { get; private set; }
    public string? Comentario { get; private set; }
    public DateTimeOffset CreadaEl { get; private set; }

    internal static Alerta Nueva(long transferenciaId, string motivo, DateTimeOffset ahora) => new()
    {
        TransferenciaId = transferenciaId,
        Motivo = motivo,
        Situacion = Situacion.PorEnviar,
        CreadaEl = ahora,
    };

    internal void Aplicar(Investigacion i)
    {
        Situacion = i.Situacion switch
        {
            "investigando" => Situacion.Investigando,
            "esperando_decision" => Situacion.EsperandoDecision,
            "cerrada" => Situacion.Cerrada,
            _ => throw new InvalidOperationException($"Situación desconocida: {i.Situacion}"),
        };
        Modelo = i.Modelo;
        Veredicto = i.Veredicto?.GetRawText();
        SinVeredictoPorque = i.SinVeredictoPorque;
        if (i.Decision is { } d)
        {
            Decision = d.Decision;
            DecididaPor = d.Persona;
            Comentario = d.Comentario;
        }
    }
}
