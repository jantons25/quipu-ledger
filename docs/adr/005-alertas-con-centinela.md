# 005. Las alertas las investiga centinela, fuera del pago

**Estado:** aceptada, 30-dic-2026. Probada con los dos sistemas en marcha y el agente simulado.

## Decisión

- **El pago nunca espera al agente.** La transferencia se confirma y su evento sale por la bandeja de salida. Quien lo recibe decide si merece una alerta.
- **Dos reglas simples:** cinco veces o más la mediana de las salidas de 90 días (con al menos tres), o S/ 1000 o más a un destino nuevo.
- **La alerta se guarda antes de enviarla.** Si centinela no responde, la persona ya la ve y el despachador reintenta.
- **Un solo pedido sirve para enviar y para consultar.** Repetir el caso devuelve cómo va. Si centinela perdiera sus datos, empezaría de nuevo sin intervención.
- **Cada pedido va firmado** con HMAC-SHA256 sobre la hora, el método, la ruta y el cuerpo, y vence a los cinco minutos. Las dos pruebas comparten el mismo ejemplo de firma.
- **Decide una persona.** Si dos deciden a la vez, centinela acepta a la primera; la segunda recibe un aviso y la alerta se pone al día.

## Consecuencias

- La decisión queda registrada, pero **no devuelve ni bloquea dinero**. Para eso haría falta un asiento contrario.
- Al agente le llegan nombres, montos y descripciones. Con clientes reales habría que cambiar los nombres por claves antes de enviarlos.
- Solo se revisan soles: centinela razona en esa moneda.
- Quipu no conoce la ciudad del pago y manda «Sin dato» en vez de inventarla. El equipo es un número al azar que guarda el navegador; quien lo borre parecerá usar uno nuevo.
- Las reglas no se midieron contra fraudes reales. Son un punto de partida.
