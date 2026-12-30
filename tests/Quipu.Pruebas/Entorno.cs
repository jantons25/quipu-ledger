using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quipu.Api.Datos;
using Quipu.Api.Libro;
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

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Quipu", Conexion);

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

public static class Ayudas
{
    public static async Task<T> LeerAsync<T>(this HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(Entorno.Json))!;
    }

    public static async Task<long> AbrirAsync(this HttpClient http, decimal saldo = 0, Moneda moneda = Moneda.PEN)
    {
        var cuenta = await (await http.PostAsJsonAsync("/cuentas", new AbrirCuenta("Ana Ríos", moneda), Entorno.Json))
            .LeerAsync<VistaCuenta>();
        if (saldo > 0)
        {
            (await http.DepositarAsync(cuenta.Id, saldo)).EnsureSuccessStatusCode();
        }

        return cuenta.Id;
    }

    public static Task<HttpResponseMessage> DepositarAsync(this HttpClient http, long cuenta, decimal monto) =>
        http.PostAsJsonAsync("/depositos", new Depositar(cuenta, monto, "Depósito en caja"));

    public static async Task<decimal> SaldoAsync(this HttpClient http, long cuenta) =>
        (await (await http.GetAsync($"/cuentas/{cuenta}")).LeerAsync<VistaCuenta>()).Saldo;
}
