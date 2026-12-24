# Referencias y límites de la consulta VIN

Consulta de fuentes: 22 y 23 de diciembre de 2026. El código funciona offline; no envía VIN a servicios externos. Se consultaron exclusivamente referencias públicas, sin usar datos de vehículos reales para pruebas.

## Catálogo pequeño WMI

| WMI | Fabricante reportado | País del registro | Fuente y consulta |
| --- | --- | --- | --- |
| 1FA | FORD MOTOR COMPANY | UNITED STATES (USA) | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/ford?format=json) · 2026-12-23 |
| 1G1 | GENERAL MOTORS LLC | UNITED STATES (USA) | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/general%20motors?format=json) · 2026-12-23 |
| 1HG | AMERICAN HONDA MOTOR CO., INC. | UNITED STATES (USA) | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/honda?format=json) · 2026-12-22 |
| 3G1 | GENERAL MOTORS LLC | MEXICO | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/general%20motors?format=json) · 2026-12-23 |
| 3N1 | NISSAN MEXICANA, S.A. DE C.V. | MEXICO | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/nissan?format=json) · 2026-12-23 |
| 3VW | VOLKSWAGEN DE MEXICO SA DE CV | MEXICO | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/volkswagen?format=json) · 2026-12-22 |
| 4T1 | TOYOTA MOTOR MANUFACTURING, KENTUCKY, INC. | UNITED STATES (USA) | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/toyota?format=json) · 2026-12-23 |
| 9BF | FORD MOTOR COMPANY BRASIL LTDA. | BRAZIL | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/ford?format=json) · 2026-12-23 |
| JN1 | NISSAN MOTOR COMPANY, LTD | JAPAN | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/nissan?format=json) · 2026-12-23 |
| JTD | TOYOTA MOTOR CORPORATION | JAPAN | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/toyota?format=json) · 2026-12-22 |
| KM8 | HYUNDAI MOTOR CO | SOUTH KOREA | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/hyundai?format=json) · 2026-12-23 |
| KMH | HYUNDAI MOTOR CO | SOUTH KOREA | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/hyundai?format=json) · 2026-12-23 |
| VF1 | RENAULT GROUP | FRANCE | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/renault?format=json) · 2026-12-23 |
| WBA | BMW AG | GERMANY | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/bmw?format=json) · 2026-12-23 |
| WDB | MERCEDES-BENZ CARS | GERMANY | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/mercedes?format=json) · 2026-12-23 |
| WF0 | FORD WERKE AG | GERMANY | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/ford?format=json) · 2026-12-23 |
| WVW | VOLKSWAGEN AG | GERMANY | [vPIC](https://vpic.nhtsa.dot.gov/api/vehicles/GetWMIsForManufacturer/volkswagen?format=json) · 2026-12-22 |

Se conservan 17 registros únicos verificables. La ampliación se consultó el 23 de diciembre de 2026; las cuatro referencias originales conservan su fecha. vPIC se concentra en el mercado estadounidense: no todos los WMI latinoamericanos buscados estaban disponibles. Se omitieron resultados ausentes, ambiguos y `9BW`, cuyo país reportado en esta consulta no permitía una referencia clara. No se sustituyó por un país supuesto. Cada fila embebida conserva URL/fecha; las URL y fechas se conservan en el catálogo embebido. Desconocido no significa inválido.

El [API vPIC](https://vpic.nhtsa.dot.gov/api/) y su [descripción de cobertura](https://vpic.nhtsa.dot.gov/about) identifican datos reportados por fabricantes. El país del registro no confirma ensamblaje. La [interpretación oficial NHTSA sobre WMI y fabricación por encargo](https://www.nhtsa.gov/interpretations/ncc-240821-001-letterwmi-foreign-built-vehicles-ford-565final) sustenta esa distinción.

## Perfiles explícitos

- `unspecified` (predeterminado): solo estructura y catálogo. Mercado, año y exigencia del dígito quedan sin confirmar.
- `us`: dígito bajo reglas US declaradas y candidatos de año dentro de 1980–2039. No se elige el más reciente ni se confirma que el vehículo esté en ese intervalo.
- `us-light-1980-2039`: el usuario confirma mercado US, automóvil/MPV/camión hasta 4536 kg y período. Solo entonces se usa posición 7 para resolver el ciclo.
- `declared-not-required`: exige fundamento de hasta 300 caracteres. La no exigencia es declaración del usuario, no una validación legal por la aplicación. No calcula dígito ni año US.

Ningún perfil se selecciona por el WMI. Referencias normativas: [49 CFR 565.13](https://www.ecfr.gov/current/title-49/subtitle-B/chapter-V/part-565/subpart-B/section-565.13), [565.15](https://www.ecfr.gov/current/title-49/subtitle-B/chapter-V/part-565/subpart-B/section-565.15) y [565.25](https://www.ecfr.gov/current/title-49/subtitle-B/chapter-V/part-565/subpart-C/section-565.25). Se usan alfabeto/longitud, pesos y módulo 11, tablas de año y sufijo numérico aplicable. No se descifra el VDS específico de cada fabricante ni se garantiza cumplimiento completo de Part 565.

Identificación de bajo volumen: [Manual oficial NHTSA](https://vpic.nhtsa.dot.gov/documents/ManufacturerHandbook.pdf) y [edición oficial 2025 de 565.15](https://www.govinfo.gov/content/pkg/CFR-2025-title49-vol6/xhtml/CFR-2025-title49-vol6-sec565-15.html). Con tercer carácter 9 se conservan posiciones 1–3 y 12–14; no se usa una coincidencia parcial de tres caracteres.

## Interpretación del resultado

`structureValid` solo informa 17 caracteres permitidos. Dígito discrepante, código de año sin correspondencia o sufijo fuera de regla son hallazgos de cotejo en el contexto elegido. No prueban adulteración. Un VIN con estructura válida no certifica autenticidad física, incluso cuando el dígito coincide.

Los vectores `1HGZZZAA8TZ000001`, `AAAAAAAA1AAAAAAAA` y `ABAAAABAXAAAAAAAA` se construyeron como ejercicios sintéticos; no se consultaron contra bases de vehículos ni se afirma que pertenezcan a alguno. Sus dígitos esperados se contrastaron aparte con las tablas normativas. Las pruebas también cubren desconocidos y errores, sin inferir marca/modelo/ensamblaje de esos ejercicios.
