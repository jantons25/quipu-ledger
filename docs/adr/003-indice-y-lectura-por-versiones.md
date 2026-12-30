# 003. Un índice cubriente para el estado de cuenta y lectura por versiones

**Estado:** aceptada, 30-dic-2026

## Contexto

Con un millón de movimientos, el estado de un mes leía **todos** los movimientos de la cuenta, uno por uno, para quedarse con los de ese mes.

## Decisión

1. Índice (cuenta, fecha, asiento) que incluye cargo, abono y saldo. El saldo inicial sale de una sola lectura: el que dejó el último movimiento anterior.
2. `READ_COMMITTED_SNAPSHOT` activo. Azure SQL ya viene así, y con él una consulta no espera a una transferencia en curso. En la prueba de carga las esperas de lectura (`LCK_M_S`) pasaron de 18,8 s a cero.

## Lo que se aprendió midiendo

La primera prueba de carga daba 1,66 s (p95) por transferencia. Parecía la base, pero sus esperas no sumaban ni una fracción de eso: la API corría en Windows y SQL en Docker, y cada ida y vuelta costaba unos 15 ms. Con ambos en la misma red, y una consulta menos por transferencia, bajó a 190 ms sin cambiar nada en la base. Solo entonces se vieron las esperas de lectura que RCSI elimina.

## Consecuencias

- El índice ocupa 56 MB por millón de movimientos y se actualiza en cada pago.
- El orden usa la fecha del servidor, tomada con la cuenta ya bloqueada. Con varios servidores, sus relojes deben estar sincronizados.
- Leer por versiones no protege una suma que luego se escribe: por eso el libro sigue bloqueando las cuentas con `UPDLOCK`.
