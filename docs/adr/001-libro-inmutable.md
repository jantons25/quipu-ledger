# 001. El libro se guarda en tablas de solo inserción de SQL Server

**Estado:** aceptada, 30-dic-2026

## Contexto

Un libro contable no se corrige borrando: se corrige con otro asiento. Si solo lo garantiza el código, basta un `UPDATE` a mano para cambiar el pasado sin dejar rastro.

## Decisión

`Asientos` y `Movimientos` son tablas de libro mayor (`LEDGER = ON (APPEND_ONLY = ON)`). El motor rechaza `UPDATE`, `DELETE` y `MERGE`, también al administrador, y encadena un resumen criptográfico por transacción. El auditor pide un sello, lo guarda fuera de la base y más tarde comprueba que nada anterior cambió.

`Cuentas.Saldo` sí cambia: es una copia rápida. La auditoría la compara con la suma de los movimientos.

## Consecuencias

- EF Core no crea estas tablas, así que su creación va en SQL dentro de la migración.
- EF agrupa varias inserciones con identidad en un `MERGE`, que el motor rechaza. Por eso la clave de `Movimientos` es (asiento, cuenta) y no un número autogenerado.
- Una tabla de este tipo no se puede volver normal. Cambiar columnas exige planearlo.
- El sello solo sirve si se guarda en un lugar que el administrador de la base no controle.
