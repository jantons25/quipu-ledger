using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Quipu.Api.Datos;
using Quipu.Api.Eventos;
using Quipu.Api.Libro;

namespace Quipu.Api.Transferencias;

public sealed class Transferencia
{
    private Transferencia() { }

    public long Id { get; private set; }
    public long UsuarioId { get; private set; }

    /// <summary>La elige quien llama. Repetirla devuelve la transferencia ya hecha.</summary>
    public string Clave { get; private set; } = "";

    /// <summary>Permite descubrir que se usó la misma clave para pedir otra cosa.</summary>
    public byte[] HuellaPedido { get; private set; } = [];
    public long OrigenId { get; private set; }
    public long DestinoId { get; private set; }
    public decimal Monto { get; private set; }
    public string Descripcion { get; private set; } = "";
    /// <summary>Lo informa la aplicación del cliente. Ayuda a notar un pago desde un equipo nuevo.</summary>
    public string? Dispositivo { get; private set; }
    public long? AsientoId { get; private set; }
    public DateTimeOffset CreadaEl { get; private set; }

    internal static Transferencia Nueva(
        long usuarioId, string clave, Transferir pedido, string? dispositivo, DateTimeOffset ahora) => new()
        {
            UsuarioId = usuarioId,
            Clave = clave,
            HuellaPedido = Huella(pedido),
            OrigenId = pedido.OrigenId,
            DestinoId = pedido.DestinoId,
            Monto = pedido.Monto + 0.00m, // Dos decimales siempre: la respuesta y su repetición salen iguales.
            Descripcion = pedido.Descripcion,
            Dispositivo = dispositivo,
            CreadaEl = new(ahora.Ticks - (ahora.Ticks % TimeSpan.TicksPerMillisecond), ahora.Offset), // Como lo guarda la base.
        };

    internal void Asentar(Asiento asiento) => AsientoId = asiento.Id;

    // El monto se normaliza: 10 y 10.00 son el mismo pedido.
    internal static byte[] Huella(Transferir p) => SHA256.HashData(Encoding.UTF8.GetBytes(string.Create(
        CultureInfo.InvariantCulture, $"{p.OrigenId}|{p.DestinoId}|{p.Monto:0.00##########}|{p.Descripcion}")));
}

public sealed class ClaveReutilizadaException()
    : ReglaException("Esa clave de idempotencia ya se usó para otra transferencia");

public sealed class Transferencias(QuipuDb db, LibroMayor libro, TimeProvider reloj)
{
    private const int ClaveDuplicada = 2601;
    private const int RestriccionDuplicada = 2627;

    public async Task<(Transferencia Transferencia, bool Repetida)> TransferirAsync(
        long usuarioId, string clave, Transferir pedido, string? dispositivo, CancellationToken ct)
    {
        if (await BuscarAsync(usuarioId, clave, pedido, ct) is { } anterior)
        {
            return (anterior, true);
        }

        if (pedido.OrigenId == pedido.DestinoId)
        {
            throw new ReglaContableException("El origen y el destino deben ser cuentas distintas");
        }

        try
        {
            return (await db.EnTransaccionAsync(ct => HacerAsync(usuarioId, clave, pedido, dispositivo, ct), ct), false);
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException
        {
            Number: ClaveDuplicada or RestriccionDuplicada
        })
        {
            // Otro pedido igual llegó un instante antes y ya terminó: se devuelve el suyo.
            db.ChangeTracker.Clear();
            return (await BuscarAsync(usuarioId, clave, pedido, ct) ?? throw new InvalidOperationException(), true);
        }
    }

    private async Task<Transferencia> HacerAsync(
        long usuarioId, string clave, Transferir pedido, string? dispositivo, CancellationToken ct)
    {
        // Va primero a propósito: el índice único hace que un pedido repetido espere aquí, antes de
        // tocar saldos.
        var transferencia = Transferencia.Nueva(usuarioId, clave, pedido, dispositivo, reloj.GetUtcNow());
        db.Transferencias.Add(transferencia);
        await db.SaveChangesAsync(ct);

        var permitidas = await db.Cuentas
            .Where(c => (c.Id == pedido.OrigenId && c.UsuarioId == usuarioId) || (c.Id == pedido.DestinoId && !c.EsDeSistema))
            .Select(c => c.Id)
            .ToListAsync(ct);
        foreach (var id in new[] { pedido.OrigenId, pedido.DestinoId }.Except(permitidas))
        {
            throw new CuentaInexistenteException(id);
        }

        var asiento = await libro.RegistrarAsync(
            TipoAsiento.Transferencia,
            pedido.Descripcion,
            [Linea.Debitar(pedido.OrigenId, pedido.Monto), Linea.Acreditar(pedido.DestinoId, pedido.Monto)],
            ct);
        transferencia.Asentar(asiento);
        db.Eventos.Add(Evento.De(Evento.TransferenciaHecha, VistaTransferencia.De(transferencia), asiento.RegistradoEl));
        await db.SaveChangesAsync(ct);
        return transferencia;
    }

    private async Task<Transferencia?> BuscarAsync(
        long usuarioId, string clave, Transferir pedido, CancellationToken ct)
    {
        var anterior = await db.Transferencias.AsNoTracking()
            .SingleOrDefaultAsync(t => t.UsuarioId == usuarioId && t.Clave == clave, ct);
        return anterior is null || anterior.HuellaPedido.AsSpan().SequenceEqual(Transferencia.Huella(pedido))
            ? anterior
            : throw new ClaveReutilizadaException();
    }
}
