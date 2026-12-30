#pragma warning disable CA1032 // Excepciones con un solo uso: no necesitan los tres constructores.
namespace Quipu.Api.Libro;

/// <summary>El mensaje se muestra a quien llama a la API.</summary>
public abstract class ReglaException(string mensaje) : Exception(mensaje);

public sealed class ReglaContableException(string mensaje) : ReglaException(mensaje);

public sealed class SaldoInsuficienteException(long cuentaId)
    : ReglaException($"La cuenta {cuentaId} no tiene saldo suficiente");

public sealed class CuentaInexistenteException(long cuentaId)
    : ReglaException($"La cuenta {cuentaId} no existe");
