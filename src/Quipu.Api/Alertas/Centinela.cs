using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Quipu.Api.Libro;

namespace Quipu.Api.Alertas;

// Lo que centinela espera recibir. Sus nombres mandan: rechaza cualquier campo de más.
public sealed record CuentaDelCaso(
    string Id, string Titular, string Segmento, string Ciudad, DateTimeOffset AbiertaEl, IReadOnlyList<string> Dispositivos);

public sealed record MovimientoDelCaso(
    string Id, DateTimeOffset Fecha, string Sentido, long MontoCentimos, string ContraparteId, string Contraparte,
    string Canal, string Ciudad, string? Dispositivo, string Concepto);

public sealed record AlertaDelCaso(string Id, string MovimientoId, DateTimeOffset CreadaEl, string Motivo);

public sealed record Caso(
    string Id, AlertaDelCaso Alerta, CuentaDelCaso Cuenta, IReadOnlyList<MovimientoDelCaso> Movimientos,
    IReadOnlyList<object> Eventos);

public sealed record DecisionDePersona(Decision Decision, string Persona, string Comentario);

public sealed record Investigacion(
    string Modelo, string Situacion, JsonElement? Veredicto, string? SinVeredictoPorque, DecisionDePersona? Decision);

public sealed class YaDecididaException() : ReglaException("La alerta ya fue decidida o el agente sigue investigando");

public sealed record OpcionesCentinela
{
    /// <summary>Por ejemplo http://127.0.0.1:8010/api. Vacía: no se vigila nada.</summary>
    public string Url { get; init; } = "";
    public string Secreto { get; init; } = "";
    public bool Activa => Url.Length > 0;

    public void Revisar()
    {
        if (Activa && Secreto.Length < 32)
        {
            throw new InvalidOperationException("Centinela:Secreto debe tener al menos 32 caracteres");
        }
    }
}

/// <summary>Habla con centinela. Firma cada pedido con el secreto compartido.</summary>
public sealed class ClienteCentinela(HttpClient http, OpcionesCentinela opciones, TimeProvider reloj)
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    /// <summary>
    /// Entrega el caso o, si ya lo tenía, devuelve cómo va. Sirve igual para enviar que para
    /// consultar, y si centinela perdió sus datos, vuelve a empezar solo.
    /// </summary>
    public Task<Investigacion> EnviarAsync(Caso caso, CancellationToken ct) =>
        PedirAsync("alertas", caso, ct);

    public Task<Investigacion> DecidirAsync(string casoId, DecisionDePersona decision, CancellationToken ct) =>
        PedirAsync($"alertas/{casoId}/decision", decision, ct);

    private async Task<Investigacion> PedirAsync<T>(string ruta, T datos, CancellationToken ct)
    {
        var url = new Uri($"{opciones.Url.TrimEnd('/')}/{ruta}");
        var cuerpo = JsonSerializer.SerializeToUtf8Bytes(datos, Json);
        using var pedido = new HttpRequestMessage(HttpMethod.Post, url) { Content = new ByteArrayContent(cuerpo) };
        pedido.Content.Headers.ContentType = new("application/json");
        pedido.Headers.Add("X-Centinela-Firma",
            Firmar(opciones.Secreto, reloj.GetUtcNow().ToUnixTimeSeconds(), "POST", url.AbsolutePath, cuerpo));
        using var respuesta = await http.SendAsync(pedido, ct);
        if (respuesta.StatusCode == HttpStatusCode.Conflict)
        {
            throw new YaDecididaException();
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<Investigacion>(Json, ct)
            ?? throw new InvalidOperationException("Centinela respondió vacío");
    }

    internal static string Firmar(string secreto, long momento, string metodo, string ruta, byte[] cuerpo)
    {
        var inicio = string.Create(CultureInfo.InvariantCulture, $"{momento}.{metodo}.{ruta}.");
        byte[] mensaje = [.. Encoding.UTF8.GetBytes(inicio), .. cuerpo];
        var resumen = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secreto), mensaje);
        return string.Create(CultureInfo.InvariantCulture, $"t={momento},v1={Convert.ToHexStringLower(resumen)}");
    }
}
