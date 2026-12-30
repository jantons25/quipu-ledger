using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Quipu.Api.Datos;
using Quipu.Api.Libro;
using Quipu.Api.Seguridad;

namespace Quipu.Pruebas;

public sealed class EstadoDeCuentaPruebas(Entorno entorno) : IAsyncLifetime
{
    private HttpClient _cliente = null!;
    private long _cuenta;

    /// <summary>Cuatro movimientos con fecha elegida, alrededor de la medianoche de Lima.</summary>
    public async ValueTask InitializeAsync()
    {
        _cliente = await entorno.EntrarAsync(Rol.Cliente);
        _cuenta = await _cliente.AbrirAsync();
        await MoverAsync("n1", 100, "2026-01-31T23:59:59.999-05:00");
        await MoverAsync("n2", 50, "2026-02-01T00:00:00-05:00");
        await MoverAsync("n3", -30, "2026-02-28T23:59:59.999-05:00");
        await MoverAsync("n4", 7, "2026-03-01T00:00:00-05:00");
    }

    private Task<Asiento> MoverAsync(string descripcion, decimal monto, string fecha) => entorno.UsarDbAsync(async db =>
    {
        var reloj = new FakeTimeProvider(DateTimeOffset.Parse(fecha, CultureInfo.InvariantCulture));
        var caja = await db.Cuentas.Where(c => c.EsDeSistema && c.Moneda == Moneda.PEN).Select(c => c.Id).SingleAsync();
        Linea[] lineas = monto > 0
            ? [Linea.Debitar(caja, monto), Linea.Acreditar(_cuenta, monto)]
            : [Linea.Debitar(_cuenta, -monto), Linea.Acreditar(caja, -monto)];
        return await db.EnTransaccionAsync(
            ct => new LibroMayor(db, reloj).RegistrarAsync(TipoAsiento.Deposito, descripcion, lineas, ct), default);
    });

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private Task<HttpResponseMessage> PedirAsync(HttpClient quien, string desde, string hasta) =>
        quien.GetAsync(string.Create(CultureInfo.InvariantCulture, $"/api/cuentas/{_cuenta}/estado?desde={desde}&hasta={hasta}"));

    [Fact]
    public async Task El_mes_empieza_y_termina_a_medianoche_en_Lima()
    {
        var e = await (await PedirAsync(_cliente, "2026-02-01", "2026-02-28")).LeerAsync<EstadoDeCuenta>();
        Assert.Equal((100m, 30m, 50m, 120m), (e.SaldoInicial, e.TotalCargos, e.TotalAbonos, e.SaldoFinal));
        Assert.Equal(["n2", "n3"], e.Movimientos.Select(m => m.Descripcion));
        Assert.Equal(e.SaldoFinal, e.SaldoInicial - e.TotalCargos + e.TotalAbonos);
    }

    [Fact]
    public async Task Un_periodo_sin_movimientos_conserva_el_saldo()
    {
        var despues = await (await PedirAsync(_cliente, "2026-04-01", "2026-04-30")).LeerAsync<EstadoDeCuenta>();
        Assert.Equal((127m, 127m, 0), (despues.SaldoInicial, despues.SaldoFinal, despues.Movimientos.Count));
        var antes = await (await PedirAsync(_cliente, "2025-01-01", "2025-01-31")).LeerAsync<EstadoDeCuenta>();
        Assert.Equal((0m, 0m), (antes.SaldoInicial, antes.SaldoFinal));
    }

    [Theory]
    [InlineData("2026-02-02", "2026-02-01", HttpStatusCode.UnprocessableEntity)]
    [InlineData("2026-01-01", "2026-04-04", HttpStatusCode.UnprocessableEntity)]
    [InlineData("2026-01-01", "2026-04-03", HttpStatusCode.OK)]
    [InlineData("febrero", "2026-02-01", HttpStatusCode.BadRequest)]
    public async Task El_periodo_tiene_limites(string desde, string hasta, HttpStatusCode codigo) =>
        Assert.Equal(codigo, (await PedirAsync(_cliente, desde, hasta)).StatusCode);

    [Fact]
    public async Task No_se_ve_el_estado_ajeno() => Assert.Equal(
        HttpStatusCode.NotFound, (await PedirAsync(await entorno.EntrarAsync(Rol.Cliente), "2026-02-01", "2026-02-28")).StatusCode);
}
