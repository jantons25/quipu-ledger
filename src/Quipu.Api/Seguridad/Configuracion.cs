using System.ComponentModel.DataAnnotations;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Quipu.Api.Datos;

namespace Quipu.Api.Seguridad;

public sealed record IniciarSesion([Required, StringLength(60)] string Alias, [Required, StringLength(200)] string Clave);

public static class Configuracion
{
    public const string SoloCliente = "cliente";
    public const string SoloOperador = "operador";
    public const string SoloAuditor = "auditor";
    public const string VeTodo = "ve-todo";
    private const string Intentos = "intentos";

    public static void AgregarSeguridad(this IServiceCollection servicios, IConfiguration configuracion)
    {
        var opciones = configuracion.GetSection("Jwt").Get<OpcionesJwt>() ?? new();
        var llave = opciones.Llave(); // Una clave corta debe impedir el arranque, no fallar en producción.
        servicios.AddSingleton(opciones);
        servicios.AddScoped<Sesiones>();
        servicios.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new()
            {
                ValidIssuer = OpcionesJwt.Emisor,
                ValidAudience = OpcionesJwt.Emisor,
                IssuerSigningKey = llave,
                ValidAlgorithms = ["HS256"],
                RoleClaimType = "rol",
                NameClaimType = "sub",
                ClockSkew = TimeSpan.FromSeconds(10),
            };
        });
        servicios.AddAuthorizationBuilder()
            // Una ruta nueva nace cerrada: abrirla exige escribir AllowAnonymous.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(SoloCliente, p => p.RequireRole(nameof(Rol.Cliente)))
            .AddPolicy(SoloOperador, p => p.RequireRole(nameof(Rol.Operador)))
            .AddPolicy(VeTodo, p => p.RequireRole(nameof(Rol.Operador), nameof(Rol.Auditor)))
            .AddPolicy(SoloAuditor, p => p.RequireRole(nameof(Rol.Auditor)));
        var general = configuracion.GetValue("Seguridad:PedidosPorMinuto", 0);
        var maximo = configuracion.GetValue("Seguridad:IntentosPorMinuto", 10);
        servicios.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            if (general > 0)
            {
                o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        $"{http.User.FindFirst("sub")?.Value}|{http.Connection.RemoteIpAddress}",
                        _ => new() { PermitLimit = general, Window = TimeSpan.FromMinutes(1) }));
            }

            o.AddPolicy(Intentos, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "",
                _ => new() { PermitLimit = maximo, Window = TimeSpan.FromMinutes(1) }));
        });
    }

    public static void MapearSesiones(this IEndpointRouteBuilder app) =>
        app.MapPost("/sesiones", async Task<IResult> (IniciarSesion pedido, Sesiones sesiones, CancellationToken ct) =>
            await sesiones.IniciarAsync(pedido.Alias, pedido.Clave, ct) is { } sesion
                ? TypedResults.Ok(sesion)
                : TypedResults.Problem("El usuario o la clave no son correctos", statusCode: 401))
            .Produces<Sesion>()
            .AllowAnonymous()
            .RequireRateLimiting(Intentos);

    /// <summary>Usuarios de la demo. La clave viene de la configuración; sin ella no se crea ninguno.</summary>
    public static async Task SembrarDemoAsync(this QuipuDb db, string? clave, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(clave) || await db.Usuarios.AnyAsync(ct))
        {
            return;
        }

        db.Usuarios.AddRange(
            Usuario.Crear("ana", "Ana Ríos", Rol.Cliente, clave),
            Usuario.Crear("luis", "Luis Paredes", Rol.Cliente, clave),
            Usuario.Crear("olga", "Olga Torres", Rol.Operador, clave),
            Usuario.Crear("adela", "Adela Quispe", Rol.Auditor, clave));
        await db.SaveChangesAsync(ct);
    }
}
