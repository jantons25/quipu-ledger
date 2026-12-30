using Microsoft.EntityFrameworkCore;
using Quipu.Api;
using Quipu.Api.Datos;
using Quipu.Api.Libro;

var constructor = WebApplication.CreateBuilder(args);
var servicios = constructor.Services;

servicios.AddDbContext<QuipuDb>(o => o.UseSqlServer(
    constructor.Configuration.GetConnectionString("Quipu")
        ?? throw new InvalidOperationException("Falta ConnectionStrings:Quipu"),
    sql => sql.EnableRetryOnFailure(4, TimeSpan.FromSeconds(2), null)));
servicios.AddSingleton(TimeProvider.System);
servicios.AddScoped<LibroMayor>();
servicios.AddScoped<Auditoria>();
servicios.AddValidation();
servicios.AddProblemDetails();
servicios.AddExceptionHandler<TraductorDeErrores>();
servicios.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

var app = constructor.Build();
app.UseExceptionHandler();
app.MapGet("/salud", () => new { estado = "ok" });
app.MapearCuentas();
app.MapearAuditoria();

if (args.Contains("--migrar"))
{
    await using var ambito = app.Services.CreateAsyncScope();
    await ambito.ServiceProvider.GetRequiredService<QuipuDb>().Database.MigrateAsync();
    return;
}

await app.RunAsync();

public partial class Program;
