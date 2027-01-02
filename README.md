# Inspecciones VIN

Un VIN válido puede corresponder a un vehículo adulterado o duplicado. El sistema permite registrar el cotejo de sus referencias con documentación y observaciones, y conservar la decisión posterior del supervisor. No certifica autenticidad física.

## Demo de evaluación

[Abrir la demostración en línea](https://demo-prueba6.online). Contiene únicamente datos sintéticos. Para probar ambos perfiles desde el navegador:

1. Abrir la demo. En el cuadro de acceso inicial, utilizar el usuario y contraseña de revisión de la primera fila.
2. En la aplicación, iniciar sesión como Inspector o Supervisor con la cuenta correspondiente.

| Acceso | Usuario o correo | Contraseña |
| --- | --- | --- |
| Acceso inicial (HTTP) | `reviewer` | `KIK-Z-H0iSv1EqyNb2ttAuwFZKMf2GJp` |
| Inspector | `inspector@demo.invalid` | `1FF64A60646B01DD290D03C2F67C95694BA19A568BFD71CAE92B3F5CE5C21631aA1!` |
| Supervisor | `supervisor@demo.invalid` | `1787A230418ACC18EADF91D3E63B1FACC933AF5A8CD3B57F56D6FD3F53302DB8aA1!` |

Son credenciales exclusivas de esta demostración desechable, no de producción ni del VPS. No introducir datos reales. Inspector puede registrar inspecciones; Supervisor puede revisarlas. Cerrar sesión al cambiar de perfil. Los registros de prueba son compartidos entre evaluadores. Consultar el [manual de uso](MANUAL.md) para conocer el flujo.

## Inicio rápido

Requisitos: Docker Engine/Desktop con Compose v2.

```sh
docker compose up --build
```

Abrir [http://localhost:8080](http://localhost:8080). Se aplican cinco migraciones y se crean dos cuentas y seis ejemplos sintéticos (cuatro pendientes, uno aprobado y uno rechazado).

Las credenciales de práctica se generan al iniciar. Consultarlas desde una terminal local:

```sh
docker compose exec api cat /var/lib/newworld-demo/accounts.json
```

- **Inspector:** consulta VIN, registra inspecciones y consulta historial.
- **Supervisor:** consulta historial y aprueba o rechaza con motivo.

No compartir los accesos ni el archivo generado. Si 8080 está ocupado, configurar `WEB_PORT=8081` en `.env`. `docker compose down` conserva los datos; `docker compose down --volumes` elimina todos los registros y accesos de la demo. Al reiniciar se requiere iniciar sesión nuevamente.

[Manual de uso con capturas](MANUAL.md).

## Arquitectura y alcance

- **API:** C#/.NET 10, ASP.NET Core, EF Core y PostgreSQL 17.
- **Web:** React, TypeScript, Vite y Nginx. API y base de datos quedan en la red interna de Compose; solo la web escucha en loopback.
- **Inspección:** consulta VIN offline, datos documentales, observaciones, diferencias, historial, versión y decisión.
- **Catálogo:** 17 referencias WMI de NHTSA/vPIC. Mercado y año se interpretan según el contexto declarado; país del registro WMI no prueba país de ensamblaje. Véanse [fuentes y límites](docs/vin-fuentes.md).

La creación registra inspección y primer evento en la misma transacción. La decisión usa concurrencia optimista y devuelve 409 ante versión obsoleta. Las consultas paginadas tienen orden estable por fecha e ID, y conteo y resultados comparten snapshot. El detalle también mantiene un snapshot consistente. El alta admite una clave de intento por actor: repetir el mismo payload no duplica la inspección; un mismo VIN puede tener varios registros.

Identity controla roles y sesión; las escrituras requieren CSRF. Los errores tienen Problem Details. Se utiliza caché de assets con hash por un año y revalidación del HTML; sesión e inspecciones no se almacenan en caché. [Contrato de API y caché](docs/api.md).

Fuera del alcance: autenticidad física, motor y grabados, catálogo mundial exhaustivo, peritajes, registro de usuarios, edición, reapertura, eliminación, exportación y despliegue productivo. Una discrepancia entre año documental y VIN es motivo de cotejo, no prueba automática de fraude.

[Arquitectura, diagrama y decisiones técnicas](docs/arquitectura.md).

## Evidencia del núcleo

| Requisito | Prueba o archivo |
| --- | --- |
| Alta e historial atómicos; rollback y cero filas | [InspectionCreationTests](tests/NewWorld.Api.Tests/InspectionCreationTests.cs): fallo forzado después del primer INSERT y consulta en contexto nuevo. |
| Concurrencia optimista | [InspectionDecisionTests](tests/NewWorld.Api.Tests/InspectionDecisionTests.cs): dos supervisores, un 200, un 409, versión 2 y un solo movimiento ganador. |
| Filtros, paginación y ausencia de N+1 | [InspectionListTests](tests/NewWorld.Api.Tests/InspectionListTests.cs): 1 y 50 filas, dos consultas SQL y JOIN de actor; orden estable. |
| Problem Details | [ApiErrorsTests](tests/NewWorld.Api.Tests/ApiErrorsTests.cs), [InspectionCreationTests](tests/NewWorld.Api.Tests/InspectionCreationTests.cs) e InspectionListTests. |
| Permisos Inspector/Supervisor | InspectionDecisionTests: decisión del Inspector devuelve 403 sin alterar estado, versión ni eventos. |
| Migraciones EF versionadas | [Migrations](src/NewWorld.Api/Migrations). |
| xUnit + PostgreSQL real / Testcontainers | [NewWorld.Api.Tests](tests/NewWorld.Api.Tests). |
| Docker Compose, datos y cuentas de ejemplo | [compose.yaml](compose.yaml), [DemoInspectionTests](tests/NewWorld.Api.Tests/DemoInspectionTests.cs) y [prueba de reinicio](web/scripts/demo-restart-smoke.mjs). |

## Pruebas

Validación local: **167/167 tests aprobados** (129 backend y 38 frontend), además del circuito completo de navegador y Compose.

Para ejecutar fuera de CI, instalar el SDK fijado en `global.json`, Node 24 y Docker activo.

```sh
dotnet restore --locked-mode
dotnet build --no-restore -c Release
dotnet test --no-build -c Release --logger trx
npm ci --prefix web
npm test --prefix web
npm run build --prefix web
```

Las pruebas de integración usan PostgreSQL 17 descartable, no SQLite ni InMemory. En una demo limpia, los scripts de navegador verifican inicio de sesión, consulta VIN, alta, revisión, historial, reinicio, caída de base de datos y caché HTTP. No ejecutarlos sobre datos de trabajo. [Resultados de validación](docs/validacion.md). [Preparación de la demostración técnica](docs/DEFENSA.md).

## Uso de IA

Usé Codex como apoyo para implementar mejoras, revisar el código, ejecutar pruebas y preparar la documentación.

Por ejemplo, durante la revisión descartamos la propuesta de agregar una caché separada al decodificador VIN: el catálogo de referencia ya mantenía un índice singleton con búsqueda O(1), por lo que sumar otra caché introducía complejidad innecesaria.
