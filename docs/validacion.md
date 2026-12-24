# Validación

## Ejecución local final del código

24/12/2026, Windows, Docker Compose, PostgreSQL 17/Testcontainers, Chromium (Microsoft Edge). Código probado: `2a6ec8ee3dfc6ff3d39ce9e5eddc7ebb4f08d021`. La ejecución se realizó desde un checkout limpio y aislado.

| Verificación | Resultado |
| --- | --- |
| Backend | 129/129 xUnit, build sin errores ni advertencias |
| Frontend | 38/38 Vitest, build correcto |
| Alta y revisión | 201, 403 para Inspector, 200 Supervisor, 409 ante versión anterior, aprobación y rechazo |
| Historial | 7 registros en páginas de 5 y 2, sin duplicados; ambos perfiles, filtros, orden y errores 400/401 |
| Demo | 6 inspecciones, 8 eventos y un marcador de seed; 7 inspecciones y 11 eventos idénticos después de recrear API |
| Recuperación | PostgreSQL detenido: readiness 503 en aprox. 1 s; liveness y status API 200. Al volver: Inspector 503/204 por reintento explícito, Supervisor 204; historial disponible; 15 inspecciones y 23 eventos conservados |
| Interfaz | Navegación por teclado, confirmación de decisión y vista móvil sin desbordamiento |
| Política HTTP | HTML revalidado, assets con hash TTL 31536000 s, ETag/304, asset inexistente 404 sin caché, API no-store y headers defensivos |

Las 11 capturas del manual se obtuvieron durante este recorrido con datos sintéticos. El [registro de ejecución](capturas/ejecucion.json) identifica el commit de código y la fecha UTC de la captura.

## Integración de etapas

| PR | CI | Tests locales en Windows |
| --- | --- | --- |
| [1](https://github.com/Mauro3jo/prueba-tecnica-new-world/pull/1) | [51381042661](https://github.com/Mauro3jo/prueba-tecnica-new-world/actions/runs/51381042661) | 7 + 9 |
| [2](https://github.com/Mauro3jo/prueba-tecnica-new-world/pull/2) | [51430817329](https://github.com/Mauro3jo/prueba-tecnica-new-world/actions/runs/51430817329) | 25 + 13 |
| [3](https://github.com/Mauro3jo/prueba-tecnica-new-world/pull/3) | [51455151713](https://github.com/Mauro3jo/prueba-tecnica-new-world/actions/runs/51455151713) | 70 + 19 |
| [4](https://github.com/Mauro3jo/prueba-tecnica-new-world/pull/4) | [51462972434](https://github.com/Mauro3jo/prueba-tecnica-new-world/actions/runs/51462972434) | 83 + 25 |
| [5](https://github.com/Mauro3jo/prueba-tecnica-new-world/pull/5) | [51490709645](https://github.com/Mauro3jo/prueba-tecnica-new-world/actions/runs/51490709645) | 108 + 32 |
| [6](https://github.com/Mauro3jo/prueba-tecnica-new-world/pull/6) | [51497596449](https://github.com/Mauro3jo/prueba-tecnica-new-world/actions/runs/51497596449) | 116 + 34 |

Los seis workflows finalizaron correctamente (API, web y Compose). Los conteos corresponden a backend + frontend.

## Reproducción del recorrido

En una instancia limpia y descartable, instalar Chromium con `cd web && npx playwright install chromium --only-shell`. Guardar los accesos generados en un archivo privado **fuera** del checkout y configurar `DEMO_CREDENTIALS_FILE`, `BASE_URL` y, si corresponde, `BROWSER_EXECUTABLE_PATH`.

Ejecutar desde la raíz `npm run test:manual --prefix web`, seguido de `test:session`, `test:vin`, `test:inspection`, `test:history` y `node web/scripts/platform-smoke.mjs`. El smoke manual debe ser el primero porque exige el seed limpio. El workflow `.github/workflows/ci.yml` contiene la secuencia de reinicio y recuperación de PostgreSQL. No usar el recorrido sobre una base con inspecciones reales.
