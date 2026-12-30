using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Quipu.Api;
using Quipu.Api.Datos;
using Quipu.Api.Eventos;
using Quipu.Api.Libro;
using Quipu.Api.Seguridad;
using Quipu.Api.Transferencias;
using Scalar.AspNetCore;

var constructor = WebApplication.CreateBuilder(args);
var servicios = constructor.Services;

servicios.AddDbContext<QuipuDb>(o => o.UseSqlServer(
    constructor.Configuration.GetConnectionString("Quipu")
        ?? throw new InvalidOperationException("Falta ConnectionStrings:Quipu"),
    sql => sql.EnableRetryOnFailure(6, TimeSpan.FromSeconds(10), null)));
servicios.AddSingleton(TimeProvider.System);
servicios.AddScoped<LibroMayor>();
servicios.AddScoped<Auditoria>();
servicios.AddScoped<EstadosDeCuenta>();
servicios.AddScoped<Transferencias>();
servicios.AddSingleton<IDestinoDeEventos, DestinoRegistro>();
servicios.AddHostedService<Despachador>();
servicios.AgregarSeguridad(constructor.Configuration);
servicios.AgregarTrazas(constructor.Configuration);
servicios.AddOpenApi(o => o.AddDocumentTransformer((documento, _, _) =>
{
    documento.Info.Title = "Quipu Ledger";
    documento.Info.Description = "Libro de doble partida y transferencias. Datos inventados.";
    documento.Components ??= new();
    documento.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
    {
        ["Bearer"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT" },
    };
    documento.Security = [new() { [new OpenApiSecuritySchemeReference("Bearer", documento)] = [] }];
    return Task.CompletedTask;
}));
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
app.UseAuthentication();
app.UseRateLimiter(); // Después de saber quién es: el límite general es por persona.
app.UseAuthorization();
app.MapGet("/salud", () => new { estado = "ok" }).AllowAnonymous();
app.MapOpenApi().AllowAnonymous();
app.MapScalarApiReference("/docs").AllowAnonymous();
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
