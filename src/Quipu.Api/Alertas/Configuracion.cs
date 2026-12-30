using Quipu.Api.Eventos;

namespace Quipu.Api.Alertas;

public static class ConfiguracionDeAlertas
{
    public static void AgregarAlertas(this IServiceCollection servicios, IConfiguration configuracion)
    {
        var opciones = configuracion.GetSection("Centinela").Get<OpcionesCentinela>() ?? new();
        opciones.Revisar();
        servicios.AddSingleton(opciones);
        servicios.AddHttpClient<ClienteCentinela>(c => c.Timeout = TimeSpan.FromSeconds(15));
        servicios.AddScoped<Vigilante>();
        if (opciones.Activa)
        {
            servicios.AddSingleton<IDestinoDeEventos, DestinoCentinela>();
            servicios.AddHostedService<ConsultorDeVeredictos>();
        }
        else
        {
            servicios.AddSingleton<IDestinoDeEventos, DestinoRegistro>();
        }
    }
}
