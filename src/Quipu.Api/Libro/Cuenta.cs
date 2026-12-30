namespace Quipu.Api.Libro;

/// <summary>
/// En una deudora el débito suma (la caja). En una acreedora suma el crédito: el saldo de un
/// cliente es dinero que la billetera le debe.
/// </summary>
public enum Naturaleza
{
    Deudora = 1,
    Acreedora = 2,
}

public enum Moneda
{
    PEN = 1,
    USD = 2,
}

public sealed class Cuenta
{
    private Cuenta() { }

    public long Id { get; private set; }
    /// <summary>Vacío solo en las cuentas de sistema.</summary>
    public long? UsuarioId { get; private set; }
    public string Titular { get; private set; } = "";
    public Moneda Moneda { get; private set; }
    public Naturaleza Naturaleza { get; private set; }

    /// <summary>Las cuentas de sistema (caja) pueden quedar en negativo; las de clientes, nunca.</summary>
    public bool EsDeSistema { get; private set; }

    /// <summary>Copia rápida de la suma de movimientos. La auditoría comprueba que coincidan.</summary>
    public decimal Saldo { get; private set; }
    public DateTimeOffset AbiertaEl { get; private set; }

    public static Cuenta DeCliente(long usuarioId, string titular, Moneda moneda, DateTimeOffset ahora) => new()
    {
        UsuarioId = usuarioId,
        Titular = titular,
        Moneda = moneda,
        Naturaleza = Naturaleza.Acreedora,
        AbiertaEl = ahora,
    };

    public static Cuenta DeSistema(string titular, Moneda moneda, Naturaleza naturaleza, DateTimeOffset ahora) => new()
    {
        Titular = titular,
        Moneda = moneda,
        Naturaleza = naturaleza,
        EsDeSistema = true,
        AbiertaEl = ahora,
    };

    internal decimal Aplicar(Linea linea)
    {
        var cambio = Naturaleza == Naturaleza.Acreedora
            ? linea.Credito - linea.Debito
            : linea.Debito - linea.Credito;
        if (!EsDeSistema && Saldo + cambio < 0)
        {
            throw new SaldoInsuficienteException(Id);
        }

        return Saldo += cambio;
    }
}
