using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Quipu.Api.Datos;

namespace Quipu.Api.Seguridad;

public enum Rol
{
    Cliente = 1,

    /// <summary>Registra depósitos y ve cualquier cuenta.</summary>
    Operador = 2,

    /// <summary>Ve todo y no cambia nada.</summary>
    Auditor = 3,
}

public sealed class Usuario
{
    private static readonly PasswordHasher<Usuario> Resumidor = new();

    private Usuario() { }

    public long Id { get; private set; }

    /// <summary>En minúsculas; es con lo que se inicia sesión.</summary>
    public string Alias { get; private set; } = "";
    public string Nombre { get; private set; } = "";
    public Rol Rol { get; private set; }
    public string ResumenClave { get; private set; } = "";

    public static Usuario Crear(string alias, string nombre, Rol rol, string clave)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(clave.Length, 10);
        var usuario = new Usuario { Alias = alias, Nombre = nombre, Rol = rol };
        usuario.ResumenClave = Resumidor.HashPassword(usuario, clave);
        return usuario;
    }

    public bool ClaveCorrecta(string clave) =>
        Resumidor.VerifyHashedPassword(this, ResumenClave, clave) != PasswordVerificationResult.Failed;
}

public sealed record OpcionesJwt
{
    public const string Emisor = "quipu-ledger";
    public string Clave { get; init; } = "";
    public TimeSpan Duracion { get; init; } = TimeSpan.FromMinutes(30);

    public SymmetricSecurityKey Llave()
    {
        var bytes = Encoding.UTF8.GetBytes(Clave);
        return bytes.Length >= 32
            ? new(bytes)
            : throw new InvalidOperationException("Jwt:Clave debe tener al menos 32 bytes");
    }
}

public sealed record Sesion(string Token, string Nombre, Rol Rol, DateTimeOffset VenceEl);

public sealed class Sesiones(QuipuDb db, OpcionesJwt opciones, TimeProvider reloj)
{
    // Sirve para tardar lo mismo cuando el alias no existe: el tiempo no revela quién tiene cuenta.
    private static readonly Usuario Nadie = Usuario.Crear("", "", Rol.Cliente, Guid.NewGuid().ToString());

    public async Task<Sesion?> IniciarAsync(string alias, string clave, CancellationToken ct)
    {
        var minusculas = alias.Trim().ToLowerInvariant();
        var usuario = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Alias == minusculas, ct);
        if (!(usuario ?? Nadie).ClaveCorrecta(clave) || usuario is null)
        {
            return null;
        }

        var ahora = reloj.GetUtcNow();
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = OpcionesJwt.Emisor,
            Audience = OpcionesJwt.Emisor,
            IssuedAt = ahora.UtcDateTime,
            NotBefore = ahora.UtcDateTime,
            Expires = (ahora + opciones.Duracion).UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", usuario.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new Claim("rol", usuario.Rol.ToString()),
            ]),
            SigningCredentials = new(opciones.Llave(), SecurityAlgorithms.HmacSha256),
        });
        return new(token, usuario.Nombre, usuario.Rol, ahora + opciones.Duracion);
    }
}

public static class Identidad
{
    public static long UsuarioId(this ClaimsPrincipal quien) =>
        long.Parse(quien.FindFirstValue("sub")!, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Un cliente ve lo suyo. Operador y auditor ven todo.</summary>
    public static bool VeTodo(this ClaimsPrincipal quien) => !quien.IsInRole(nameof(Rol.Cliente));
}
