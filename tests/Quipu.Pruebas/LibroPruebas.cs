using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Quipu.Api.Libro;

namespace Quipu.Pruebas;

public sealed class LibroPruebas(Entorno entorno)
{
    private readonly HttpClient _http = entorno.CreateClient();

    [Fact]
    public async Task Un_deposito_mueve_las_dos_cuentas_y_el_libro_cuadra()
    {
        var cuenta = await _http.AbrirAsync(150.50m);
        await _http.DepositarAsync(cuenta, 0.01m);

        Assert.Equal(150.51m, await _http.SaldoAsync(cuenta));
        var movimientos = await (await _http.GetAsync($"/cuentas/{cuenta}/movimientos"))
            .LeerAsync<List<VistaMovimiento>>();
        Assert.Equal([(0.01m, 150.51m), (150.50m, 150.50m)], movimientos.Select(m => (m.Abono, m.Saldo)));
        await CuadraAsync();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1.001)]
    [InlineData(1_000_000_000.01)]
    public async Task Rechaza_montos_imposibles(decimal monto)
    {
        var cuenta = await _http.AbrirAsync();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _http.DepositarAsync(cuenta, monto)).StatusCode);
        Assert.Equal(0, await _http.SaldoAsync(cuenta));
    }

    [Fact]
    public async Task Las_cuentas_de_sistema_no_se_ven_ni_reciben_depositos()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/cuentas/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.DepositarAsync(1, 10)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.DepositarAsync(999_999, 10)).StatusCode);
    }

    [Theory]
    [InlineData("UPDATE Movimientos SET Credito = Credito + 1")]
    [InlineData("DELETE FROM Movimientos")]
    [InlineData("UPDATE Asientos SET Descripcion = 'otra'")]
    [InlineData("DELETE FROM Asientos")]
    public async Task Ni_el_administrador_puede_cambiar_el_pasado(string sql)
    {
        await _http.AbrirAsync(10);
        await Assert.ThrowsAsync<SqlException>(() => entorno.SqlAsync(sql));
    }

    [Fact]
    public async Task La_base_impide_un_saldo_negativo_aunque_falle_el_codigo()
    {
        var cuenta = await _http.AbrirAsync(10);
        await Assert.ThrowsAsync<SqlException>(() =>
            entorno.SqlAsync($"UPDATE Cuentas SET Saldo = -1 WHERE Id = {cuenta}"));
    }

    [Fact]
    public async Task El_sello_detecta_una_cadena_ajena()
    {
        await _http.AbrirAsync(10);
        var sello = await (await _http.PostAsync("/auditoria/sellos", null)).LeerAsync<Sello>();
        await _http.AbrirAsync(20); // Agregar no rompe lo sellado.
        var bien = await (await _http.PostAsJsonAsync("/auditoria/verificacion", sello)).LeerAsync<Integridad>();
        Assert.True(bien.Intacta, bien.Problema);

        var i = sello.Valor.IndexOf("\"hash\":\"0x", StringComparison.Ordinal) + 10;
        var falso = sello with { Valor = sello.Valor[..i] + (sello.Valor[i] == 'A' ? 'B' : 'A') + sello.Valor[(i + 1)..] };
        var mal = await (await _http.PostAsJsonAsync("/auditoria/verificacion", falso)).LeerAsync<Integridad>();
        Assert.False(mal.Intacta);
    }

    [Fact]
    public async Task Depositos_a_la_vez_no_pierden_ninguno()
    {
        var cuenta = await _http.AbrirAsync();
        var respuestas = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => _http.DepositarAsync(cuenta, 1.10m)));
        Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.Equal(55.00m, await _http.SaldoAsync(cuenta));
        await CuadraAsync();
    }

    [Fact]
    public Task Sin_transaccion_no_hay_asiento() => entorno.UsarDbAsync(async db =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => new LibroMayor(db, TimeProvider.System)
            .RegistrarAsync(TipoAsiento.Deposito, "x", [Linea.Debitar(1, 1), Linea.Acreditar(2, 1)], default)));

    [Fact]
    public Task La_auditoria_descubre_un_saldo_alterado() => entorno.UsarDbAsync(async db =>
    {
        var cuenta = await _http.AbrirAsync(10);
        var cuadre = await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlAsync($"UPDATE Cuentas SET Saldo = 9999 WHERE Id = {cuenta}");
            return await new Auditoria(db).CuadrarAsync(default); // La transacción se descarta.
        });
        Assert.False(cuadre.Cuadra);
        Assert.Equal(1, cuadre.SaldosQueNoCoinciden);
        return true;
    });

    private async Task CuadraAsync()
    {
        var cuadre = await (await _http.GetAsync("/auditoria/cuadre")).LeerAsync<Cuadre>();
        Assert.True(cuadre.Cuadra, cuadre.ToString());
        Assert.True(cuadre.Debitos > 0);
    }
}

/// <summary>Reglas puras, sin base de datos.</summary>
public sealed class AsientoPruebas
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 30, 0, 0, 0, TimeSpan.Zero);

    private static Dictionary<long, Cuenta> Cuentas(Moneda segunda = Moneda.PEN) => new()
    {
        [1] = Cuenta.DeSistema("Caja", Moneda.PEN, Naturaleza.Deudora, Ahora),
        [2] = Cuenta.DeCliente("Ana", segunda, Ahora),
        [3] = Cuenta.DeCliente("Luis", Moneda.PEN, Ahora),
    };

    private static Asiento Crear(Dictionary<long, Cuenta> cuentas, params Linea[] lineas) =>
        Asiento.Crear(TipoAsiento.Deposito, "x", lineas, cuentas, Ahora);

    [Fact]
    public void Debe_cuadrar()
    {
        Assert.Throws<ReglaContableException>(() =>
            Crear(Cuentas(), Linea.Debitar(1, 10), Linea.Acreditar(2, 9.99m)));
        Assert.Throws<ReglaContableException>(() => Crear(Cuentas(), Linea.Debitar(1, 10)));
        Assert.Throws<ReglaContableException>(() => Crear(Cuentas()));
        Assert.Throws<ReglaContableException>(() =>
            Crear(Cuentas(), Linea.Debitar(1, 5), Linea.Debitar(1, 5), Linea.Acreditar(2, 10)));
    }

    [Fact]
    public void No_mezcla_monedas() => Assert.Throws<ReglaContableException>(() =>
        Crear(Cuentas(Moneda.USD), Linea.Debitar(1, 10), Linea.Acreditar(2, 10)));

    [Fact]
    public void Un_cliente_puede_gastar_todo_pero_no_mas()
    {
        var cuentas = Cuentas();
        Assert.Throws<SaldoInsuficienteException>(() =>
            Crear(cuentas, Linea.Debitar(2, 1), Linea.Acreditar(3, 1)));
        Crear(cuentas, Linea.Debitar(1, 1), Linea.Acreditar(2, 1));
        Crear(cuentas, Linea.Acreditar(1, 1), Linea.Debitar(2, 1));
        Assert.Equal(0, cuentas[2].Saldo);
    }

    [Fact]
    public void Reparte_en_varias_lineas()
    {
        var cuentas = Cuentas();
        var asiento = Crear(cuentas, Linea.Debitar(1, 10), Linea.Acreditar(2, 3.33m), Linea.Acreditar(3, 6.67m));
        Assert.Equal([10m, 3.33m, 6.67m], asiento.Movimientos.Select(m => m.SaldoPosterior));
    }
}
