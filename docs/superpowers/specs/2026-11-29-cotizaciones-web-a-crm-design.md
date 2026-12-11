# Diseño: las cotizaciones de la web Tu Plus llegan a CRM7 Canales

Fecha: 2026-11-29. Estado: aprobado.

## Para qué

Que cada persona que cotiza en la web de Tu Plus aparezca sola en el CRM como **Interesado**, y pase a **Cliente** cuando se confirme su pago.

**Fuera de alcance:** partners y postulaciones, cobro en línea, registro de usuarios en la web, campañas automáticas a estas personas y publicar el CRM en un hosting.

## Formas consideradas

| Forma | A favor | En contra |
|---|---|---|
| **A. El CRM recoge del ERP (elegida)** | Funciona con el CRM en la PC y no lo expone a internet | Tarda cerca de un minuto; solo recibe con el CRM encendido |
| B. El ERP envía al CRM | Casi inmediato | Exige publicar y asegurar el CRM, y guardar reintentos en el ERP |
| C. La web envía al CRM | No toca el ERP | La clave quedaría visible en el navegador (descartada) |

## Flujo

```text
Web (cotizador) → ERP en Render (ya funciona así) ← CRM consulta cada minuto → Contactos
```

## ERP (`TUPLUS-ERP-v3/tuplus-erp`)

- Consulta nueva de solo lectura: `GET /api/integracion/cotizaciones?despuesDe=<id>`, en orden de id y hasta 100 por respuesta.
- Protegida con la cabecera `X-Api-Key`. La clave vive en la variable `Integracion__ApiKey` de Render. Sin clave configurada, la consulta queda cerrada; con una clave incorrecta responde 401. Lleva límite de intentos.
- Devuelve: id, nombre, correo, teléfono, proyecto, total en USD, notas y fecha.
- No cambia la base de datos ni la web.

## CRM (`CRM7Canales`)

- **Tarea en segundo plano**, cada 60 segundos, que pide las cotizaciones nuevas. Se configura con `TuPlus:ApiUrl` y `TuPlus:ApiKey` (la clave en *user secrets*, nunca en `appsettings.json`). Sin configuración, no hace nada.
- **Tabla de cotizaciones recibidas** (id del ERP, contacto, nombre, correo y teléfono de quien la envió, proyecto, total, fecha). Cada id se procesa una sola vez. Un contacto borrado no vuelve a crearse por una cotización ya recibida.
- **Contacto sin duplicados:** se busca por correo y, si no coincide, por teléfono. Si existe, solo se completan los campos vacíos; a un contacto autorizado para comunicaciones no se le añade correo ni teléfono, porque el formulario es público. Si no existe, se crea con nombre, correo, teléfono y empresa (la empresa sale de las notas).
- **Campo nuevo `Tipo`:** `Interesado` o `Cliente`. Es aparte de `Estado` (Activo/Inactivo), que las campañas ya usan. Los contactos actuales quedan sin tipo. Un contacto que ya es `Cliente` no retrocede.
- **Contactos:** columna y filtro por tipo, botón **Marcar como cliente**, y en el detalle la lista de sus cotizaciones.
- **Sin autorización para campañas** (`AceptaComunicaciones = false`): la casilla de la web solo autoriza atender la consulta. No se disparan mensajes automáticos.

## Si algo falla

- ERP dormido, caído o clave incorrecta: se anota en el registro y se reintenta en el siguiente ciclo. El CRM sigue funcionando.
- Un dato más largo que el campo del CRM se recorta; un teléfono o correo que no cabe se deja vacío (un correo recortado no serviría). Una cotización defectuosa no detiene las demás.
- La primera vez se importan todas las cotizaciones que siga guardando el ERP.

## Cómo se comprueba

1. En local, con el ERP y el CRM encendidos, enviar una cotización de prueba y verla en Contactos en menos de dos minutos.
2. Repetirla con el mismo correo: no aparece un contacto duplicado.
3. Pulsar **Marcar como cliente** y confirmar que no retrocede con otra cotización.
4. Llamar a la consulta sin clave y con clave falsa: ambas se rechazan.
5. Pruebas automáticas de la búsqueda de duplicados y de la importación repetida.

## Puesta en marcha

Se programa y prueba en local. Después, con tu autorización: subir el cambio del ERP, crear la clave en Render y configurarla en tu PC.

## Pendiente aparte (seguridad)

Antes de publicar el CRM: cambiar el token de WhatsApp que está en Git, exigir inicio de sesión en `api/n8n` y sacar del código la clave del administrador.

## Lo que decide quien programa

Nombres de clases, forma de las pantallas dentro del estilo actual y el margen de relectura para no saltar ids guardados fuera de orden.
