namespace Quipu.Api.Libro;

public enum TipoAsiento
{
    Deposito = 1,
    Transferencia = 2,
    Reverso = 3,
}

/// <summary>Una línea lleva débito o crédito, nunca los dos.</summary>
public sealed record Linea
{
    private Linea(long cuentaId, decimal debito, decimal credito) =>
        (CuentaId, Debito, Credito) = (cuentaId, debito, credito);

    public long CuentaId { get; }
    public decimal Debito { get; }
    public decimal Credito { get; }

    public static Linea Debitar(long cuentaId, decimal monto) => new(cuentaId, Monto(monto), 0);

    public static Linea Acreditar(long cuentaId, decimal monto) => new(cuentaId, 0, Monto(monto));

    private static decimal Monto(decimal monto)
    {
        if (monto <= 0 || monto > ReglasDeMonto.Maximo || decimal.Round(monto, 2) != monto)
        {
            throw new ReglaContableException("El monto debe ser positivo y tener como máximo dos decimales");
        }

        return monto;
    }
}

public static class ReglasDeMonto
{
    public const decimal Maximo = 1_000_000_000m;
}

/// <summary>
/// Un hecho contable. No se corrige ni se borra: un error se arregla con otro asiento que lo revierte.
/// </summary>
public sealed class Asiento
{
    private readonly List<Movimiento> _movimientos = [];

    private Asiento() { }

    public long Id { get; private set; }
    public TipoAsiento Tipo { get; private set; }
    public string Descripcion { get; private set; } = "";
    public DateTimeOffset RegistradoEl { get; private set; }
    public IReadOnlyList<Movimiento> Movimientos => _movimientos;

    /// <summary>Recibe las cuentas ya bloqueadas. O se aplica todo o no se aplica nada.</summary>
    internal static Asiento Crear(
        TipoAsiento tipo,
        string descripcion,
        IReadOnlyCollection<Linea> lineas,
        IReadOnlyDictionary<long, Cuenta> cuentas,
        DateTimeOffset ahora)
    {
        if (lineas.Count < 2 || lineas.Sum(l => l.Debito) != lineas.Sum(l => l.Credito))
        {
            throw new ReglaContableException("Los débitos y los créditos deben sumar lo mismo");
        }

        if (lineas.DistinctBy(l => l.CuentaId).Count() != lineas.Count)
        {
            throw new ReglaContableException("Una cuenta no puede repetirse en el mismo asiento");
        }

        if (lineas.Select(l => cuentas[l.CuentaId].Moneda).Distinct().Count() > 1)
        {
            throw new ReglaContableException("Las cuentas deben tener la misma moneda");
        }

        var asiento = new Asiento { Tipo = tipo, Descripcion = descripcion, RegistradoEl = ahora };
        asiento._movimientos.AddRange(lineas.Select(l =>
            new Movimiento(l, cuentas[l.CuentaId].Aplicar(l), ahora)));
        return asiento;
    }
}

/// <summary>Una cuenta aparece una sola vez por asiento; juntos forman la clave.</summary>
public sealed class Movimiento
{
    private Movimiento() { }

    internal Movimiento(Linea linea, decimal saldoPosterior, DateTimeOffset ahora)
    {
        CuentaId = linea.CuentaId;
        Debito = linea.Debito;
        Credito = linea.Credito;
        SaldoPosterior = saldoPosterior;
        RegistradoEl = ahora;
    }

    public long AsientoId { get; private set; }
    public long CuentaId { get; private set; }
    public decimal Debito { get; private set; }
    public decimal Credito { get; private set; }
    public decimal SaldoPosterior { get; private set; }
    public DateTimeOffset RegistradoEl { get; private set; }
}
