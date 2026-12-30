using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Quipu.Api.Seguridad;

namespace Quipu.Api.Transferencias;

public sealed record Transferir(
    long OrigenId, long DestinoId, decimal Monto, [Required, StringLength(200)] string Descripcion);

public sealed record VistaTransferencia(
    long Id, long OrigenId, long DestinoId, decimal Monto, string Descripcion, long AsientoId, DateTimeOffset CreadaEl)
{
    public static VistaTransferencia De(Transferencia t) =>
        new(t.Id, t.OrigenId, t.DestinoId, t.Monto, t.Descripcion, t.AsientoId!.Value, t.CreadaEl);
}

public static class Rutas
{
    public const string Encabezado = "Idempotency-Key";
    public const string Repetida = "Idempotency-Replayed";

    public static void MapearTransferencias(this IEndpointRouteBuilder app) =>
        app.MapPost("/transferencias", async (
            [FromHeader(Name = Encabezado), Required, StringLength(100, MinimumLength = 8)] string clave,
            [FromHeader(Name = "X-Dispositivo"), StringLength(64)] string? dispositivo,
            Transferir pedido, ClaimsPrincipal quien, Transferencias servicio, HttpResponse respuesta, CancellationToken ct) =>
        {
            var (transferencia, repetida) = await servicio.TransferirAsync(quien.UsuarioId(), clave, pedido, dispositivo, ct);
            if (repetida)
            {
                respuesta.Headers[Repetida] = "true";
            }

            return TypedResults.Created((string?)null, VistaTransferencia.De(transferencia));
        }).RequireAuthorization(Configuracion.SoloCliente);
}
