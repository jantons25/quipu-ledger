# 002. Idempotencia por índice único y eventos en la misma transacción

**Estado:** aceptada, 30-dic-2026

## Contexto

Si la respuesta de un pago se pierde, el cliente reintenta. Ese reintento no puede cobrar dos veces. Además, otros sistemas deben enterarse de cada pago aunque el servidor se apague justo después de guardarlo.

## Decisión

1. Cada transferencia trae `Idempotency-Key`. El índice único (usuario, clave) decide: la fila se inserta **antes** de tocar saldos y un pedido repetido espera ahí. Repetir devuelve la misma respuesta; usar la clave para otro pedido da 422.
2. Las cuentas se bloquean siempre en orden de identificador, para que A→B y B→A no se traben.
3. El evento se escribe en la misma transacción que el dinero (outbox). Un despachador reserva lotes con `READPAST` y los entrega **al menos una vez**, con esperas crecientes si el destino falla.

## Alternativas

- **MassTransit**: su versión 9 es comercial y aquí el patrón completo cabe en un archivo.
- **Bloqueo optimista**: en una cuenta con muchos pagos produciría reintentos en cadena.

## Consecuencias

- Quien recibe un evento debe reconocer repetidos por su número.
- Un pago rechazado no gasta la clave: se puede reintentar cuando haya saldo.
- Todos los depósitos bloquean la misma cuenta de caja. Con mucho volumen habría que repartirla en varias.
