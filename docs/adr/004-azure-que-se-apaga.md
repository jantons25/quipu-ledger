# 004. Azure con todo apagado cuando nadie lo usa

**Estado:** aceptada, 30-dic-2026. La plantilla compila con Bicep; todavía no se ha desplegado.

## Decisión

- **Container Apps** entre cero y un servidor, y **Azure SQL** con la oferta gratuita, que al agotarse se detiene en vez de cobrar.
- **Sin contraseña de base de datos.** La API entra con una identidad administrada y el servidor SQL solo acepta identidades de Entra.
- La migración corre en un contenedor previo: si falla, la versión nueva no recibe visitas.
- La imagen no tiene consola ni gestor de paquetes y corre sin privilegios.

## Consecuencias

- La primera visita después de una pausa tarda, porque despiertan el servidor y la base. La conexión espera y reintenta.
- `/salud` no consulta la base a propósito: una sonda que la tocara la mantendría despierta y gastaría la cuota.
- Con el servidor apagado, los eventos pendientes esperan a la siguiente visita. No se pierden.
- La identidad de la API administra la base, porque también la migra. En una empresa serían dos identidades: una para migrar y otra que solo lea e inserte.
