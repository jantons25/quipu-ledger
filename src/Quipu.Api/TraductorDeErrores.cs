using Microsoft.AspNetCore.Diagnostics;
using Quipu.Api.Alertas;
using Quipu.Api.Libro;
using Quipu.Api.Transferencias;

namespace Quipu.Api;

/// <summary>Las reglas de negocio se explican; cualquier otro error sale como un 500 sin detalles.</summary>
internal sealed class TraductorDeErrores(IProblemDetailsService problemas) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception error, CancellationToken ct)
    {
        if (error is not ReglaException regla)
        {
            return false;
        }

        http.Response.StatusCode = regla switch
        {
            CuentaInexistenteException or AlertaInexistenteException => StatusCodes.Status404NotFound,
            SaldoInsuficienteException or YaDecididaException => StatusCodes.Status409Conflict,
            ClaveReutilizadaException => StatusCodes.Status422UnprocessableEntity,
            _ => StatusCodes.Status422UnprocessableEntity,
        };
        return await problemas.TryWriteAsync(new()
        {
            HttpContext = http,
            ProblemDetails = { Title = regla.Message, Status = http.Response.StatusCode },
        });
    }
}
