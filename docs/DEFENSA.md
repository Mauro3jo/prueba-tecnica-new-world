# Preparación de defensa técnica

Guía de estudio y demostración: repasar las decisiones técnicas, ejecutar los flujos del manual y practicar una modificación en vivo. El uso de IA se declara en el README.

## Recorrido posible de 60 minutos

- 0–5: problema, límites de VIN y alcance. Un VIN válido no certifica autenticidad.
- 5–12: demo Inspector/Supervisor, cotejo documental, confirmación e historial; mostrar desconocido y conflicto sin conclusiones falsas.
- 12–20: transacciones de dos SaveChanges, fallo observado y contexto fresco; carrera real, Version y 403/409. Explicar snapshot del detalle y alta idempotente por intento, no por VIN.
- 20–27: SQL 2/2 para 1 y 50 filas, orden estable, roles/CSRF/Problem Details, migraciones y seed. Caché solo referencial/estática y no-store del negocio.
- 27–35: evidencia del SHA probado, CI, fuentes/limitaciones y uso de Codex; preguntas iniciales.
- 35–60: **reservar 25 minutos para el cambio en vivo**, con prueba y explicación. Ajustar el recorrido si el entrevistador define otra agenda; no consumir esa reserva con diapositivas.

## Preguntas que debe poder responder

1. ¿Qué asegura una transacción y qué no asegura? Inspección y primer historial se confirman juntos; no prueba autenticidad física. Identificar el write observado por SQL antes de forzar el fallo.
2. ¿Por qué el contador de versión vive en servidor? El cliente envía una versión observada; EF compara la original, no confía en una versión o actor arbitrarios. Una decisión ya resuelta no se reabre.
3. ¿Versión vieja es lo mismo que carrera? No. La prueba secuencial y la simultánea son distintas; esta última hace llegar a dos sesiones/identidades al guardado con una barrera acotada exclusiva del test.
4. ¿Dos consultas implican ausencia de N+1? Mostrar además que una página real devuelve 1/50 filas, JOIN de actor y contador de todos los comandos posteriores al inicio del listado, incluidos los no etiquetados. El BEGIN/COMMIT no es una consulta por fila.
5. ¿Por qué PostgreSQL también en tests? Restricciones, transacciones, concurrencia, timestamps y traducción SQL deben comprobarse con el motor real. Explicar Testcontainers y la alternativa nativa explícita cuando Docker está bloqueado.
6. ¿Qué ocurre al reiniciar? Usuarios y sus contraseñas generadas se conservan; cookies Demo requieren nuevo login. El marcador del lote y sus ejemplos/eventos son atómicos; no se sobrescriben datos o decisiones. La guardia rechaza seed/migraciones automáticas fuera de Demo.
7. ¿Qué pasa con un fabricante desconocido o un dígito no exigido? La incertidumbre se conserva. Mercado y reglas no se infieren del país WMI; país de registro no equivale a fabricación.
8. ¿Qué se limita deliberadamente? Catálogo pequeño y offline, sin autenticación física, motor, grabados, peritaje, administración de usuarios, edición o reapertura. Señalar fuentes oficiales y datos sintéticos.

## Preparar una modificación de 20–25 minutos

Ejercicio de estudio propuesto, **no implementado ni afirmado como ensayado**: agregar un filtro opcional por fabricante documental. Antes de editar, decidir coincidencia literal/subcadena y tratamiento de vacío; validar longitud; aplicar Where antes del COUNT/Skip/Take; mantener ORDER BY y proyección. Agregar una prueba de filtro real PostgreSQL, comprobar que el contador 1/50 sigue constante y conectar un campo React con reinicio de página. Ejecutar pruebas pertinentes y explicar los cambios y sus límites. No cambiar reglas de autorización ni introducir un filtro en memoria después de paginar.

Antes de la defensa: clonar el SHA aprobado, comprobar Docker y los dos perfiles, conocer la ubicación de cada prueba del núcleo, practicar lectura del SQL y del diff de un commit. Para la entrega final, usar únicamente el SHA que pase la QA exigida.
