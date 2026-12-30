using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Quipu.Api.Datos;
using Quipu.Api.Eventos;
using Quipu.Api.Libro;
using Quipu.Api.Seguridad;
using Quipu.Api.Transferencias;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Quipu.Pruebas.Entorno))]

namespace Quipu.Pruebas;

/// <summary>
/// Un SQL Server de verdad para toda la corrida. Con QUIPU_SQL_PRUEBAS usa uno ya encendido (más
/// rápido en una laptop); sin esa variable, Testcontainers levanta uno.
/// </summary>
public sealed class Entorno : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public const string ClaveJwt = "clave-de-pruebas-de-mas-de-32-bytes!";
    public const string Clave = "clave-de-prueba";

    private readonly string _base = $"Quipu_{Guid.NewGuid():N}";
    private MsSqlContainer? _contenedor;

    public string Conexion { get; private set; } = "";

    public async ValueTask InitializeAsync()
    {
        var servidor = Environment.GetEnvironmentVariable("QUIPU_SQL_PRUEBAS");
        if (string.IsNullOrEmpty(servidor))
        {
            _contenedor = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();
            await _contenedor.StartAsync();
            servidor = _contenedor.GetConnectionString();
        }

        Conexion = new SqlConnectionStringBuilder(servidor) { InitialCatalog = _base, MaxPoolSize = 200 }
            .ConnectionString;
        await UsarDbAsync(async db =>
        {
            await db.Database.MigrateAsync();
            return true;
        });
    }

    /// <summary>Lo que «recibió» el otro sistema. Las pruebas entregan los eventos a mano.</summary>
    public DestinoDePrueba Destino { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Quipu", Conexion);
        builder.UseSetting("Jwt:Clave", ClaveJwt);
        builder.UseSetting("Seguridad:IntentosPorMinuto", "100000");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.ConfigureServices(s =>
        {
            s.Remove(s.Single(x => x.ImplementationType == typeof(Despachador)));
            s.AddSingleton<Despachador>();
            s.Replace(ServiceDescriptor.Singleton<IDestinoDeEventos>(Destino));
        });
    }

    public async Task<HttpClient> EntrarAsync(Rol rol)
    {
        var alias = $"u{Guid.NewGuid():N}";
        await UsarDbAsync(async db =>
        {
            db.Usuarios.Add(Usuario.Crear(alias, "Persona de prueba", rol, Clave));
            return await db.SaveChangesAsync();
        });
        var http = CreateClient();
        var sesion = await (await http.PostAsJsonAsync("/api/sesiones", new IniciarSesion(alias, Clave))).LeerAsync<Sesion>();
        http.DefaultRequestHeaders.Authorization = new("Bearer", sesion.Token);
        return http;
    }

    public async Task CuadraAsync()
    {
        var cuadre = await UsarDbAsync(db => new Auditoria(db).CuadrarAsync(default));
        Assert.True(cuadre.Cuadra, cuadre.ToString());
        Assert.True(cuadre.Debitos > 0);
    }

    public async Task<T> UsarDbAsync<T>(Func<QuipuDb, Task<T>> trabajo)
    {
        await using var ambito = Services.CreateAsyncScope();
        return await trabajo(ambito.ServiceProvider.GetRequiredService<QuipuDb>());
    }

    public async Task<int> SqlAsync(string sql)
    {
        await using var conexion = new SqlConnection(Conexion);
        await conexion.OpenAsync();
        await using var orden = new SqlCommand(sql, conexion);
        return await orden.ExecuteNonQueryAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        if (_contenedor is not null)
        {
            await _contenedor.DisposeAsync();
        }
        else
        {
            SqlConnection.ClearAllPools();
            var maestro = new SqlConnectionStringBuilder(Conexion) { InitialCatalog = "master" };
            await using var conexion = new SqlConnection(maestro.ConnectionString);
            await conexion.OpenAsync();
            await using var orden = new SqlCommand(
                $"ALTER DATABASE [{_base}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_base}]", conexion);
            await orden.ExecuteNonQueryAsync();
        }

        await base.DisposeAsync();
    }
}

public sealed class DestinoDePrueba : IDestinoDeEventos
{
    public ConcurrentQueue<Evento> Recibidos { get; } = new();
    public Func<Evento, Task>? Antes { get; set; }

    public async Task EnviarAsync(Evento evento, CancellationToken ct)
    {
        if (Antes is not null)
        {
            await Antes(evento);
        }

        Recibidos.Enqueue(evento);
    }
}

public static class Ayudas
{
    public static async Task<T> LeerAsync<T>(this HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(Entorno.Json))!;
    }

    public static async Task<long> AbrirAsync(this HttpClient cliente, Moneda moneda = Moneda.PEN) =>
        (await (await cliente.PostAsJsonAsync("/api/cuentas", new AbrirCuenta(moneda), Entorno.Json))
            .LeerAsync<VistaCuenta>()).Id;

    public static Task<HttpResponseMessage> DepositarAsync(this HttpClient operador, long cuenta, decimal monto) =>
        operador.PostAsJsonAsync("/api/depositos", new Depositar(cuenta, monto, "Depósito en caja"));

    public static async Task<decimal> SaldoAsync(this HttpClient http, long cuenta) =>
        (await (await http.GetAsync($"/api/cuentas/{cuenta}")).LeerAsync<VistaCuenta>()).Saldo;

    public static Task<HttpResponseMessage> TransferirAsync(
        this HttpClient cliente, long origen, long destino, decimal monto, string? clave = null,
        string descripcion = "pago", string? dispositivo = null)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/transferencias")
        {
            Content = JsonContent.Create(new Transferir(origen, destino, monto, descripcion)),
        };
        pedido.Headers.Add(Quipu.Api.Transferencias.Rutas.Encabezado, clave ?? Guid.NewGuid().ToString());
        if (dispositivo is not null)
        {
            pedido.Headers.Add("X-Dispositivo", dispositivo);
        }

        return cliente.SendAsync(pedido);
    }
}
