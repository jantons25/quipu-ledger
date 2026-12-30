using Microsoft.EntityFrameworkCore;
using Quipu.Api;
using Quipu.Api.Datos;
using Quipu.Api.Eventos;
using Quipu.Api.Libro;
using Quipu.Api.Seguridad;
using Quipu.Api.Transferencias;

var constructor = WebApplication.CreateBuilder(args);
var servicios = constructor.Services;

servicios.AddDbContext<QuipuDb>(o => o.UseSqlServer(
    constructor.Configuration.GetConnectionString("Quipu")
        ?? throw new InvalidOperationException("Falta ConnectionStrings:Quipu"),
    sql => sql.EnableRetryOnFailure(4, TimeSpan.FromSeconds(2), null)));
servicios.AddSingleton(TimeProvider.System);
servicios.AddScoped<LibroMayor>();
servicios.AddScoped<Auditoria>();
servicios.AddScoped<EstadosDeCuenta>();
servicios.AddScoped<Transferencias>();
servicios.AddSingleton<IDestinoDeEventos, DestinoRegistro>();
servicios.AddHostedService<Despachador>();
servicios.AgregarSeguridad(constructor.Configuration);
servicios.AddValidation();
servicios.AddProblemDetails();
// En desarrollo, un dato ilegible lanzaría una excepción y saldría como 500. Debe ser 400 en todas partes.
servicios.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);
servicios.AddExceptionHandler<TraductorDeErrores>();
servicios.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

var app = constructor.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/salud", () => new { estado = "ok" }).AllowAnonymous();
app.MapearSesiones();
app.MapearCuentas();
app.MapearTransferencias();
app.MapearAuditoria();

if (args.Contains("--migrar"))
{
    await using var ambito = app.Services.CreateAsyncScope();
    var db = ambito.ServiceProvider.GetRequiredService<QuipuDb>();
    await db.Database.MigrateAsync();
    await db.SembrarDemoAsync(constructor.Configuration["Demo:Clave"], default);
    return;
}

await app.RunAsync();

public partial class Program;
