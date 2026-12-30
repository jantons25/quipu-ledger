using System.Net;
using Quipu.Api.Libro;
using Quipu.Api.Seguridad;
using Quipu.Api.Transferencias;
using Rutas = Quipu.Api.Transferencias.Rutas;

namespace Quipu.Pruebas;

public sealed class TransferenciasPruebas(Entorno entorno) : IAsyncLifetime
{
    private HttpClient _ana = null!;
    private HttpClient _luis = null!;
    private HttpClient _operador = null!;
    private long _deAna;
    private long _deLuis;

    public async ValueTask InitializeAsync()
    {
        _ana = await entorno.EntrarAsync(Rol.Cliente);
        _luis = await entorno.EntrarAsync(Rol.Cliente);
        _operador = await entorno.EntrarAsync(Rol.Operador);
        _deAna = await _ana.AbrirAsync();
        _deLuis = await _luis.AbrirAsync();
        (await _operador.DepositarAsync(_deAna, 100)).EnsureSuccessStatusCode();
    }

    public async ValueTask DisposeAsync() => await entorno.CuadraAsync();

    private async Task SaldosAsync(decimal ana, decimal luis) =>
        Assert.Equal((ana, luis), (await _ana.SaldoAsync(_deAna), await _luis.SaldoAsync(_deLuis)));

    [Fact]
    public async Task Cien_veces_la_misma_transferencia_a_la_vez_es_una_sola()
    {
        var clave = Guid.NewGuid().ToString();
        var respuestas = await Task.WhenAll(
            Enumerable.Range(0, 100).Select(_ => _ana.TransferirAsync(_deAna, _deLuis, 30, clave)));

        var cuerpos = await Task.WhenAll(respuestas.Select(r => r.Content.ReadAsStringAsync()));
        Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.Single(cuerpos.Distinct()); // Igual hasta el último carácter.
        Assert.Single(respuestas, r => !r.Headers.Contains(Rutas.Repetida));
        await SaldosAsync(70, 30);
    }

    [Fact]
    public async Task Cien_transferencias_distintas_a_la_vez_no_dejan_saldo_negativo()
    {
        // Hay 100 soles y piden 300: solo 33 caben.
        var respuestas = await Task.WhenAll(
            Enumerable.Range(0, 100).Select(_ => _ana.TransferirAsync(_deAna, _deLuis, 3)));

        Assert.Equal(33, respuestas.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(67, respuestas.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        await SaldosAsync(1, 99);
    }

    [Fact]
    public async Task Pagos_cruzados_a_la_vez_no_se_traban()
    {
        (await _operador.DepositarAsync(_deLuis, 100)).EnsureSuccessStatusCode();
        var respuestas = await Task.WhenAll(Enumerable.Range(0, 60).Select(i => i % 2 == 0
            ? _ana.TransferirAsync(_deAna, _deLuis, 1)
            : _luis.TransferirAsync(_deLuis, _deAna, 1)));

        Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        await SaldosAsync(100, 100);
    }

    [Fact]
    public async Task La_misma_clave_para_otro_pedido_se_rechaza()
    {
        var clave = Guid.NewGuid().ToString();
        (await _ana.TransferirAsync(_deAna, _deLuis, 10, clave)).EnsureSuccessStatusCode();
        Assert.True((await _ana.TransferirAsync(_deAna, _deLuis, 10.00m, clave)).Headers.Contains(Rutas.Repetida));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _ana.TransferirAsync(_deAna, _deLuis, 11, clave)).StatusCode);
        await SaldosAsync(90, 10);
    }

    [Fact]
    public async Task Dos_personas_pueden_usar_la_misma_clave()
    {
        (await _operador.DepositarAsync(_deLuis, 5)).EnsureSuccessStatusCode();
        var clave = Guid.NewGuid().ToString();
        (await _ana.TransferirAsync(_deAna, _deLuis, 10, clave)).EnsureSuccessStatusCode();
        var deLuis = await _luis.TransferirAsync(_deLuis, _deAna, 5, clave);
        Assert.False(deLuis.Headers.Contains(Rutas.Repetida));
        await SaldosAsync(95, 10);
    }

    [Fact]
    public async Task Un_rechazo_no_gasta_la_clave()
    {
        var clave = Guid.NewGuid().ToString();
        Assert.Equal(HttpStatusCode.Conflict, (await _ana.TransferirAsync(_deAna, _deLuis, 150, clave)).StatusCode);
        (await _operador.DepositarAsync(_deAna, 100)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Created, (await _ana.TransferirAsync(_deAna, _deLuis, 150, clave)).StatusCode);
        await SaldosAsync(50, 150);
    }

    [Fact]
    public async Task Pedidos_que_no_corresponden()
    {
        var enDolares = await _luis.AbrirAsync(Moneda.USD);
        async Task EsperarAsync(HttpStatusCode codigo, Task<HttpResponseMessage> pedido) =>
            Assert.Equal(codigo, (await pedido).StatusCode);

        await EsperarAsync(HttpStatusCode.NotFound, _luis.TransferirAsync(_deAna, _deLuis, 1)); // Cuenta ajena.
        await EsperarAsync(HttpStatusCode.NotFound, _ana.TransferirAsync(_deAna, 1, 1)); // La caja.
        await EsperarAsync(HttpStatusCode.NotFound, _ana.TransferirAsync(_deAna, 999_999, 1));
        await EsperarAsync(HttpStatusCode.UnprocessableEntity, _ana.TransferirAsync(_deAna, _deAna, 1));
        await EsperarAsync(HttpStatusCode.UnprocessableEntity, _ana.TransferirAsync(_deAna, enDolares, 1));
        await EsperarAsync(HttpStatusCode.UnprocessableEntity, _ana.TransferirAsync(_deAna, _deLuis, -1));
        await EsperarAsync(HttpStatusCode.UnprocessableEntity, _ana.TransferirAsync(_deAna, _deLuis, 0.001m));
        await EsperarAsync(HttpStatusCode.BadRequest, _ana.TransferirAsync(_deAna, _deLuis, 1, "corta"));
        await EsperarAsync(HttpStatusCode.Forbidden, _operador.TransferirAsync(_deAna, _deLuis, 1));
        await SaldosAsync(100, 0);
    }
}
