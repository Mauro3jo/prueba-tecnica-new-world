# API y caché

Contrato OpenAPI 3.0 mínimo, mantenido offline en `src/NewWorld.Api/Documentation/openapi.json`. `GET /api/openapi.json` requiere Supervisor y solo existe en Demo/Development; no incorpora interfaz externa ni ejemplos con contraseñas. Los esquemas de respuesta exitosos se describen aquí y en los records de `Inspections/Contracts.cs`; el contrato mínimo no pretende una generación exhaustiva de clientes.

Conservar cookies del mismo origen. Obtener `GET /api/session/csrf` antes de cada POST y enviar `X-CSRF-TOKEN`. Login recibe correo/contraseña generada localmente; me devuelve identidad/roles del servidor. Consulta VIN recibe vin/profile/nonApplicabilityBasis. Alta recibe esos campos más documento opcional, observaciones y diferencias obligatorias. Decisión recibe version observada, decision (approve/reject) y reason. Actor, estado inicial y versión persistida se deciden en servidor.

Alta devuelve 201 + Location + id/state/version. Detalle devuelve datos, referencia y eventos desde la misma transacción RepeatableRead. Listado devuelve items/total/page/pageSize/totalPages; acepta vin parcial normalizado, state, from/to UTC inclusivos por día, sort newest/oldest, page y pageSize (1–50). COUNT y proyección con JOIN son dos consultas, orden estable por fecha/ID; datos pueden cambiar entre requests de páginas distintas.

Errores: `application/problem+json`, status/title/detail/instance/traceId cuando corresponde y `errors` por campo. 400 campos/CSRF, 401 sesión, 403 rol, 404 ID ausente, 409 versión/intención, 503 indisponibilidad transitoria. Una respuesta de proxy no JSON nunca se presenta como HTML. Consultas se pueden repetir explícitamente; las decisiones no se reintentan automáticamente.

## Endpoints

| Método y ruta | Acceso | Resultado |
| --- | --- | --- |
| GET `/api/session/csrf` | Público | 200, token CSRF |
| POST `/api/session/login` | Público + CSRF | 204 o 401 |
| GET `/api/session/me` | Ambos perfiles | 200, identidad y roles |
| POST `/api/session/logout` | Ambos + CSRF | 204 |
| POST `/api/vin/decode` | Ambos + CSRF | 200, reporte VIN; no guarda |
| GET `/api/inspections` | Ambos perfiles | 200, página de inspecciones |
| POST `/api/inspections` | Inspector + CSRF | 201, inspección pendiente |
| GET `/api/inspections/{id}` | Ambos perfiles | 200, detalle y eventos |
| POST `/api/inspections/{id}/decision` | Supervisor + CSRF | 200, estado y versión; 409 si cambió |
| GET `/api/openapi.json` | Supervisor (Demo/Development) | 200, definición del contrato |
| GET `/health/live`, `/health/ready` | Público | 200; readiness 503 si PostgreSQL no está disponible |

### Ejemplos de cuerpo JSON

Alta (Inspector, datos de práctica):

```json
{
  "vin": "1HGZZZAA8TZ000001",
  "profile": "us-light-1980-2039",
  "documentYear": 2020,
  "observations": "Cotejo de documentación ficticia.",
  "differences": "Año documental 2020 frente a año VIN condicional 2026."
}
```

Enviar con `X-CSRF-TOKEN` y, para conservar el intento ante pérdida de respuesta, `Idempotency-Key` con un UUID nuevo por alta. El resultado incluye `id`, `state` y `version`. Para la decisión, usar el ID devuelto y la versión vigente leída del detalle.

```json
{
  "version": 1,
  "decision": "approve",
  "reason": "Cotejo revisado; se conserva la diferencia documental."
}
```

Ejemplo de consulta: `GET /api/inspections?vin=1HG&state=Pending&page=1&pageSize=5&sort=oldest`.


## Intento de alta

`Idempotency-Key` es un UUID no vacío opcional por compatibilidad. El cliente lo genera por payload y lo conserva en memoria mientras ese intento siga abierto. Repetir sin editar tras perder respuesta usa la misma clave; editar produce otro intento. No se deduplica por VIN: dos inspecciones legítimas del mismo VIN son distintas. Clave vinculada al actor autenticado, huella del payload normalizado y lock transaccional PostgreSQL; restricción compuesta actor/clave y FKs. Otra carga con la misma clave devuelve 409. Fallar el historial revierte también la clave. Repetición exitosa devuelve el acuse original Pending/1; el cliente abre GET para el estado vigente, incluso si ya fue resuelta. No hay reenvío automático. La tabla de intentos se conserva con la auditoría; no tiene limpieza automática en este MVP. Cerrar pestaña/cambiar cuenta descarta la clave del cliente: ante una respuesta incierta, consultar el historial antes de crear otro intento.

## Caché pragmática y privacidad

`WmiCatalog` ya es singleton con 17 referencias públicas en diccionario O(1), cargado del recurso embebido. No hay beneficio medible en superponer un LRU/TTL a esa búsqueda; no se agregó Redis ni caché por VIN. La versión exacta del catálogo es el blob Git de `Vin/Data/wmi.json`; se invalida al desplegar un nuevo ensamblado y reiniciar. No hay TTL ni entradas de sesión que probar porque no existe caché dinámica de dictámenes. Las pruebas `ReferenceCatalogTests` verifican límite fijo, claves únicas, fuentes, repetición por WMI independiente del sufijo y desconocidos. Ningún VIN se envía a vPIC en ejecución.

Nginx permite caché de assets estáticos con hash de contenido por un año y valida index.html en cada acceso. Un build produce nuevas URLs; no reutilizar un hash para contenido distinto. El smoke `platform-smoke.mjs` prueba TTL, hit condicional 304, miss 404 sin caché, index revalidable y headers defensivos. Sesión/VIN/inspecciones/OpenAPI conservan `Cache-Control: no-store`; no se cachean decisiones, observaciones, historial mutable ni sesiones en cliente/proxy. No se guarda borrador en localStorage/sessionStorage: solo memoria de la pestaña, oculto al expirar sesión y disponible para la misma identidad al volver a ingresar; Salir o cambiar identidad lo descarta.

Headers: CSP mismo origen sin inline/eval, frame-ancestors/object-src/base-uri/form-action restrictivos, nosniff, DENY, no-referrer y permisos cámara/micrófono/geolocalización deshabilitados. No se agrega HSTS al HTTP de demo; una publicación productiva requiere HTTPS y configuración propia.
