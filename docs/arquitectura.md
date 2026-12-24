# Arquitectura

## Contenedores y comunicación

```mermaid
flowchart LR
    I["Inspector"]
    S["Supervisor"]
    subgraph HOST["Equipo local · Docker Compose"]
        W["Web · React / TypeScript<br/>Nginx"]
        A["API · ASP.NET Core<br/>Identity, VIN e inspecciones"]
        D[("PostgreSQL 17<br/>Inspecciones, eventos y usuarios")]
        C[("Volumen privado<br/>Credenciales demo")]
        W -->|HTTP interno /api y /health| A
        A -->|EF Core / Npgsql| D
        A -->|Accesos de práctica| C
    end
    I -->|HTTP local 8080| W
    S -->|HTTP local 8080| W
```

El navegador recibe React desde Nginx y utiliza la API por el mismo origen. API y PostgreSQL no exponen puertos al host. Las credenciales de demo se guardan en su propio volumen, no en la aplicación web. La consulta VIN utiliza el catálogo embebido; no realiza llamadas a servicios externos en ejecución.

## Responsabilidades

| Componente | Ubicación | Responsabilidad |
| --- | --- | --- |
| Web | [web/src](../web/src) | Sesión, consulta VIN, formularios, historial y decisiones. |
| API | [src/NewWorld.Api](../src/NewWorld.Api) | Contratos HTTP, validación, autorización y servicios de aplicación. |
| Persistencia | [Data](../src/NewWorld.Api/Data), [Migrations](../src/NewWorld.Api/Migrations) | Modelo relacional, restricciones, transacciones y evolución del esquema. |
| Pruebas | [tests](../tests), [scripts web](../web/scripts) | xUnit/PostgreSQL, Vitest y flujos de navegador. |

## Decisiones técnicas

| Problema | Decisión | Motivo y consecuencia |
| --- | --- | --- |
| Una inspección podría existir sin su primer evento. | Transacción explícita en PostgreSQL para el registro y su historial. | El fallo posterior al INSERT revierte ambos; no hace falta compensar escrituras parciales. |
| Dos supervisores podrían resolver la misma versión. | Token optimista de EF Core, actualización y evento atómicos. | Una decisión gana y la otra recibe HTTP 409. La UI exige actualizar en lugar de sobrescribir. No se mantiene un bloqueo durante la revisión humana. |
| La red puede perder la respuesta de un alta exitosa. | UUID de intento por actor y huella del payload normalizado, persistidos en la transacción. | Repetir el mismo intento no agrega filas, pero el mismo VIN puede inspeccionarse nuevamente. Una clave reutilizada con otros datos devuelve 409. |
| El historial crece y puede cambiar mientras se consulta. | Paginación, filtros y orden por fecha/ID en servidor; COUNT y proyección JOIN en Repeatable Read. El detalle también usa snapshot. | Dos consultas para una página de 1 o 50 elementos, sin N+1. La consistencia es por respuesta, no una foto permanente entre páginas. |
| El VIN puede contener referencias desconocidas o ambiguas. | Catálogo WMI offline limitado y perfil normativo declarado; snapshot del reporte persistido al registrar. | Consultas reproducibles y sin envío de VIN a terceros. Los desconocidos se conservan como tales y no se infiere ensamblaje ni autenticidad. |
| Diferenciar recursos estáticos de datos sensibles y mutables. | Nginx cachea assets con hash; HTML se revalida. API de sesión, VIN e inspecciones usa no-store. | Evita invalidaciones de datos de negocio y exposición por caché. El catálogo inmutable ya está indexado en memoria: agregar Redis no aporta valor para este alcance. |

## Flujo de inspección

```mermaid
stateDiagram-v2
    [*] --> Pendiente: Alta Inspector / versión 1
    Pendiente --> Aprobada: Supervisor / versión 2
    Pendiente --> Rechazada: Supervisor / versión 2
```

El estado, actor, fecha y versión son responsabilidad del servidor. La auditoría conserva el movimiento inicial y el motivo de resolución. No se habilita edición, borrado ni reapertura.

La demo usa HTTP local. Un despliegue productivo requeriría HTTPS, gestión de secretos y cuentas, copias de seguridad, monitoreo y políticas de retención propias. Estos elementos no forman parte de la entrega local.

[Contrato de API](api.md) · [Resultados](validacion.md)
