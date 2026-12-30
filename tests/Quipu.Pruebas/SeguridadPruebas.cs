using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Quipu.Api.Libro;
using Quipu.Api.Seguridad;

namespace Quipu.Pruebas;

public sealed class SeguridadPruebas(Entorno entorno)
{
    [Theory]
    [InlineData("GET", "/api/cuentas")]
    [InlineData("GET", "/api/cuentas/3")]
    [InlineData("GET", "/api/cuentas/3/movimientos")]
    [InlineData("POST", "/api/cuentas")]
    [InlineData("POST", "/api/depositos")]
    [InlineData("POST", "/api/transferencias")]
    [InlineData("GET", "/api/auditoria/cuadre")]
    [InlineData("POST", "/api/auditoria/sellos")]
    public async Task Sin_sesion_no_se_entra(string metodo, string ruta)
    {
        var r = await entorno.CreateClient().SendAsync(new HttpRequestMessage(new(metodo), ruta));
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task Una_ruta_de_api_inexistente_da_404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await (await entorno.EntrarAsync(Rol.Cliente)).GetAsync("/api/nada")).StatusCode);

    [Fact]
    public async Task Cada_rol_hace_solo_lo_suyo()
    {
        var cliente = await entorno.EntrarAsync(Rol.Cliente);
        var operador = await entorno.EntrarAsync(Rol.Operador);
        var auditor = await entorno.EntrarAsync(Rol.Auditor);
        var cuenta = await cliente.AbrirAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.DepositarAsync(cuenta, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.DepositarAsync(cuenta, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync("/api/auditoria/cuadre")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await operador.GetAsync("/api/auditoria/cuadre")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await auditor.GetAsync("/api/auditoria/cuadre")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await auditor.GetAsync($"/api/cuentas/{cuenta}")).StatusCode);
    }

    [Fact]
    public async Task Una_cuenta_ajena_parece_no_existir()
    {
        var ana = await entorno.EntrarAsync(Rol.Cliente);
        var luis = await entorno.EntrarAsync(Rol.Cliente);
        var deAna = await ana.AbrirAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await luis.GetAsync($"/api/cuentas/{deAna}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await luis.GetAsync($"/api/cuentas/{deAna}/movimientos")).StatusCode);
        Assert.Empty(await (await luis.GetAsync("/api/cuentas")).LeerAsync<List<VistaCuenta>>());
        Assert.Equal(deAna, Assert.Single(await (await ana.GetAsync("/api/cuentas")).LeerAsync<List<VistaCuenta>>()).Id);
    }

    [Theory]
    [InlineData("otra-clave-que-tambien-tiene-32-bytes", 30, "quipu-ledger")]
    [InlineData(Entorno.ClaveJwt, -5, "quipu-ledger")]
    [InlineData(Entorno.ClaveJwt, 30, "otro-emisor")]
    public async Task Un_token_falso_o_vencido_no_sirve(string clave, int minutos, string emisor)
    {
        var ahora = DateTime.UtcNow;
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = emisor,
            Audience = "quipu-ledger",
            NotBefore = ahora.AddHours(-1),
            Expires = ahora.AddMinutes(minutos),
            Subject = new ClaimsIdentity([new("sub", "1"), new("rol", nameof(Rol.Auditor))]),
            SigningCredentials = new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(clave)), "HS256"),
        });
        var http = entorno.CreateClient();
        http.DefaultRequestHeaders.Authorization = new("Bearer", token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/auditoria/cuadre")).StatusCode);
    }

    [Fact]
    public async Task Clave_mala_y_usuario_inexistente_responden_igual()
    {
        await entorno.UsarDbAsync(async db =>
        {
            db.Usuarios.Add(Usuario.Crear("pedro.real", "Pedro", Rol.Cliente, Entorno.Clave));
            return await db.SaveChangesAsync();
        });
        var http = entorno.CreateClient();
        var mala = await http.PostAsJsonAsync("/api/sesiones", new IniciarSesion("pedro.real", "no-es-esta-clave"));
        var nadie = await http.PostAsJsonAsync("/api/sesiones", new IniciarSesion("no.existe", "no-es-esta-clave"));
        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized), (mala.StatusCode, nadie.StatusCode));
        Assert.Equal(await TituloAsync(mala), await TituloAsync(nadie));
        Assert.True((await http.PostAsJsonAsync("/api/sesiones", new IniciarSesion(" Pedro.Real ", Entorno.Clave))).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Los_intentos_tienen_limite()
    {
        await using var estricto = entorno.WithWebHostBuilder(b => b.UseSetting("Seguridad:IntentosPorMinuto", "3"));
        var http = estricto.CreateClient();
        var codigos = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
        {
            codigos.Add((await http.PostAsJsonAsync("/api/sesiones", new IniciarSesion("x", "y"))).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, codigos[3]);
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, codigos[..3]);
    }

    [Fact]
    public async Task El_limite_general_es_por_persona()
    {
        var ana = await entorno.EntrarAsync(Rol.Cliente);
        var luis = await entorno.EntrarAsync(Rol.Cliente);
        await using var estricto = entorno.WithWebHostBuilder(b => b.UseSetting("Seguridad:PedidosPorMinuto", "3"));
        async Task<List<HttpStatusCode>> PedirAsync(HttpClient quien, int veces)
        {
            var http = estricto.CreateClient();
            http.DefaultRequestHeaders.Authorization = quien.DefaultRequestHeaders.Authorization;
            var codigos = new List<HttpStatusCode>();
            for (var i = 0; i < veces; i++)
            {
                codigos.Add((await http.GetAsync("/api/cuentas")).StatusCode);
            }

            return codigos;
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await PedirAsync(ana, 4))[3]);
        Assert.All(await PedirAsync(luis, 3), c => Assert.Equal(HttpStatusCode.OK, c));
    }

    [Fact]
    public async Task La_documentacion_es_publica_y_describe_la_clave_de_idempotencia()
    {
        var http = entorno.CreateClient();
        Assert.Contains("Idempotency-Key", await http.GetStringAsync("/openapi/v1.json"), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/docs/")).StatusCode);
    }

    [Fact]
    public void Sin_una_clave_larga_no_arranca() =>
        Assert.Throws<InvalidOperationException>(() => new OpcionesJwt { Clave = "corta" }.Llave());

    private static async Task<string?> TituloAsync(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>())!.Detail;
}
