using System.Diagnostics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Quipu.Api;

public static class Observabilidad
{
    public static readonly ActivitySource Fuente = new("Quipu");

    /// <summary>Las trazas solo salen si se indica a dónde (OTEL_EXPORTER_OTLP_ENDPOINT).</summary>
    public static void AgregarTrazas(this IServiceCollection servicios, IConfiguration configuracion)
    {
        if (string.IsNullOrEmpty(configuracion["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            return;
        }

        servicios.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService("quipu-ledger"))
            .WithTracing(t => t
                .AddSource(Fuente.Name)
                .AddAspNetCoreInstrumentation(o => o.Filter = http => http.Request.Path != "/salud")
                .AddHttpClientInstrumentation()
                .AddSqlClientInstrumentation()
                .AddOtlpExporter());
    }
}
