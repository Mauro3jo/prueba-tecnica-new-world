# Manual de uso · Inspecciones VIN

Esta aplicación ayuda a registrar un cotejo entre el VIN, datos documentales y observaciones. Un VIN válido puede estar reproducido en otro vehículo. **La aplicación no certifica autenticidad ni demuestra adulteración.** Las decisiones de revisión deben apoyarse en el cotejo realizado por personas.

Las capturas se obtuvieron ejecutando la aplicación con datos inventados. No son maquetas. Los IDs y fechas de tu inicio pueden ser distintos; los horarios se muestran en UTC. No copies IDs de las imágenes: usá los de tu pantalla. Nunca se fotografían contraseñas.

## 1. Iniciar y entrar

1. Abrí Docker Desktop y esperá que esté en ejecución.
2. Abrí una terminal en la carpeta del proyecto y ejecutá `docker compose up --build`. La primera vez puede tardar al descargar y construir.
3. Abrí **http://localhost:8080**. Abrí Estado de servicios y esperá que API y PostgreSQL indiquen Disponible. **Volver a comprobar** actualiza esos indicadores.
4. En otra terminal, dentro de la misma carpeta, ejecutá `docker compose exec api cat /var/lib/newworld-demo/accounts.json` para ver los accesos generados localmente. No compartas el archivo ni su salida.
5. En el formulario inicial, copiá correo y contraseña del perfil elegido y pulsá **Entrar**. La pantalla confirma Inspector o Supervisor. **Salir** cierra la sesión.

![Inicio y formulario vacío de sesión, sin credenciales](docs/capturas/01-inicio-sesion.png)

Inspector puede consultar, registrar y leer inspecciones. Supervisor puede consultar, leer y aprobar/rechazar; no registra nuevas inspecciones con ese perfil. No hay registro de cuentas desde la pantalla.

Si cambiaste `WEB_PORT`, usá ese puerto en el navegador. Ante un ingreso fallido, la contraseña se borra del formulario: volvé a copiarla desde tu terminal local.

## 2. Explorar los seis ejemplos

Entrá como Inspector y pulsá **Ver historial de inspecciones**. El inicio limpio ofrece cuatro pendientes, una aprobada y una rechazada, todas con observaciones DEMO. Hay un año documental discrepante, un WMI fuera del catálogo, un dígito discrepante y un año ambiguo. Ningún ejemplo corresponde a un vehículo real.

- **Buscar VIN** admite VIN completo o una parte; no distingue mayúsculas.
- **Estado del historial** selecciona todos, pendientes, aprobadas o rechazadas.
- **Desde/Hasta (UTC)** filtran por día de registro, incluidos los extremos.
- **Orden del historial** muestra más recientes o más antiguas primero.
- **Inspecciones por página** permite 5, 20 o 50. Elegí 5 y pulsá **Aplicar filtros** para ver dos páginas de ejemplos.
- Usá **Página siguiente/anterior** para recorrer. **Limpiar filtros** restaura la consulta y **Actualizar historial** vuelve a leer los resultados.

![Historial de seis ejemplos, filtros y primera página](docs/capturas/02-historial-ejemplos.png)

**Abrir detalle** lleva al registro elegido. También podés pegar su ID en **ID de inspección** y pulsar **Abrir / actualizar detalle**. Un mismo VIN puede tener varias inspecciones: distinguí cada una por su ID, fecha y observaciones. Mientras otras personas trabajan, los resultados pueden cambiar al actualizar o pasar de página.

## 3. Leer un cotejo sin sacar conclusiones falsas

El ejemplo `1HGZZZAA8TZ000001` pendiente compara año documental 2020 con año condicional 2026 bajo un contexto US ligero expresamente declarado. La diferencia requiere cotejo: no demuestra por sí sola adulteración.

![Detalle del ejemplo con diferencia documental 2020 frente a 2026](docs/capturas/03-cotejo-documental.png)

El fabricante y país WMI son referencias del registro; país WMI no acredita ensamblaje. Fabricante desconocido significa que no está en el catálogo limitado. Año sin resolver no significa año incorrecto. Un dígito no evaluado no debe interpretarse como una discrepancia. El detalle conserva el reporte y el contexto usados al registrar.

## 4. Registrar una inspección como Inspector

1. En **Nueva inspección**, ingresá 17 caracteres. Para practicar usá `1HGZZZAA8TZ000001`.
2. Conservá **Sin contexto normativo confirmado** si no tenés información suficiente. Para reproducir este ejercicio sintético, elegí el contexto US de automóvil/MPV/camión hasta 4536 kg, período 1980–2039 confirmado. No elijas ese contexto solo por el país WMI.
3. Pulsá **Consultar VIN** y leé fabricante, país WMI, año, dígito y limitaciones. La consulta por sí sola no guarda.
4. Completá fabricante, procedencia y año documentales si los conocés. Son datos declarados; no se verifican automáticamente contra el documento físico.
5. Escribí **Observaciones** y **Diferencias o ausencia explícita**. Si no hallaste diferencias, dejalo escrito. No conviertas un dato desconocido en una acusación.
6. Pulsá **Guardar inspección pendiente** una vez. El detalle se abre automáticamente; comprobá el historial inicial y usá **Copiar ID** para conservar su referencia.

![Formulario del Inspector con información documental ficticia](docs/capturas/04-registro-inspector.png)

El estado inicial es Pendiente y la versión 1. El primer evento registra quién y cuándo la creó. Si un envío termina sin confirmación, los campos permanecen en esta pestaña. Repetir exactamente el mismo envío conserva su clave de intento y no duplica el alta. Editar campos crea un intento diferente. Si cerraste/recargaste la pestaña, cambiaste de cuenta o no sabés si se guardó, buscá primero en el historial. No hay reenvíos automáticos.

## 5. Revisar como Supervisor

1. Salí de Inspector o usá otra ventana/sesión e ingresá como Supervisor.
2. El Supervisor inicia en la bandeja de pendientes. Elegí el ID correspondiente; cambiá el filtro si necesitás decisiones anteriores. Si el VIN se repite, no elijas otro registro por error.
3. Revisá datos documentales, observaciones, diferencias, contexto y eventos.
4. Escribí **Motivo de decisión**. Sin motivo no se habilitan las acciones.
5. Elegí **Aprobar inspección** (verde) o **Rechazar inspección** (rojo). Revisá el motivo y el efecto irreversible; pulsá **Confirmar decisión** para guardar o **Volver sin resolver** para cancelar sin cambios.

![Confirmación explícita: cancelar no guarda y devuelve el foco a la acción](docs/capturas/11-confirmacion-decision.png)

![Supervisor revisando y completando motivo](docs/capturas/05-decision-supervisor.png)

Aprobar registra la aprobación de la revisión; no certifica autenticidad física ni borra discrepancias documentales. Rechazar registra un motivo que puede requerir aclarar documentación. No se rechaza un vehículo solo porque su fabricante esté fuera del catálogo.

![Registro aprobado, versión 2 e historial con una decisión](docs/capturas/06-inspeccion-aprobada.png)

![Ejemplo rechazado por documentación ficticia insuficiente, sin concluir adulteración por WMI desconocido](docs/capturas/08-inspeccion-rechazada.png)

Después de resolver, se muestra versión 2 y un evento con el motivo y el Supervisor. No hay reapertura, edición ni segunda decisión. El historial visible actualiza los resultados aplicados.

## 6. Si otra sesión resolvió antes

Si dos sesiones abrieron versión 1 y una ya resolvió, la otra recibe **Conflicto de versión**. Esa decisión no sobrescribe la anterior. Pulsá **Abrir / actualizar detalle** y revisá el resultado actual. No vuelvas a enviar automáticamente ni cambies el motivo para intentar reemplazarla.

![Conflicto real de versión y acciones bloqueadas hasta actualizar](docs/capturas/07-conflicto-version.png)

La captura usa dos sesiones de práctica del perfil Supervisor. La prueba de integración adicional del repositorio utiliza dos identidades Supervisor distintas con solicitudes simultáneas.

## 7. Errores comunes

| Situación | Qué hacer |
| --- | --- |
| VIN corto, I/O/Q, espacios internos o símbolos parecidos | Revisar la transcripción y los 17 caracteres. La aplicación solo normaliza mayúsculas y espacios ASCII exteriores. |
| Año/contexto desconocido o fabricante sin referencia | Mantener la incertidumbre y registrar el cotejo; no inventar fabricante, año ni autenticidad. |
| No exigencia de dígito | Requiere fundamento declarado. La app no verifica legalmente esa declaración. |
| Faltan observaciones, diferencias o motivo | Completar el campo indicado; se muestra un error junto al flujo o resumen. |
| Fecha Hasta anterior a Desde | Corregir el rango UTC y volver a aplicar filtros. |
| No hay resultados | Revisar VIN, estado, fechas y página; probar Limpiar filtros. |
| Credenciales no válidas | Copiar nuevamente del archivo local y comprobar el perfil. Tras cinco fallos hay bloqueo temporal de unos 15 minutos. No insistir con contraseñas inventadas. |
| Sesión terminada, reinicio de API o token vencido | Ingresar otra vez. Los datos guardados permanecen. |
| Base temporalmente no disponible (503) | Esperar recuperación y repetir explícitamente una consulta o el ingreso. Tras un reinicio de DB, una conexión antigua puede fallar una vez. Si estabas guardando, consultar historial antes de reenviar. |
| Inspector intenta resolver (403) | Esa acción corresponde al Supervisor; no se guarda una decisión. |
| Conflicto (409) | Actualizar el detalle y leer la decisión existente. |
| Puerto 8080 ocupado | Configurar `WEB_PORT=8081` en `.env` y abrir ese puerto, o liberar 8080. |
| Falta archivo de accesos pero la base conserva usuarios | Restaurarlo o resetear ambos volúmenes descartables juntos; no se cambian contraseñas silenciosamente. |

![Validación real de VIN demasiado corto](docs/capturas/09-error-vin.png)

## 8. Uso móvil y teclado

Los campos tienen etiquetas y se pueden recorrer con Tab; Enter activa botones o enlaces enfocados. Al abrir desde el listado, el foco pasa al detalle. En móvil las inspecciones se muestran como tarjetas sin desplazamiento horizontal. Algunas imágenes son largas porque incluyen toda la sección; se pueden abrir para ampliar.

![Historial en una pantalla móvil de 390 píxeles](docs/capturas/10-historial-movil.png)

## 9. Detener y conservar el trabajo

En otra terminal usá `docker compose down` para detener conservando los datos. El próximo `docker compose up --build` conserva las cuentas y registros; ingresá nuevamente. Los seis ejemplos no se vuelven a insertar ni se revierten decisiones cambiadas por el usuario.

Para descartar todo deliberadamente: `docker compose down --volumes`. **Elimina inspecciones, historial y accesos de esa demo.** No es un paso normal de uso ni una solución para un simple error de campo.

La aplicación no verifica número de motor, ubicación de grabados ni medidas de seguridad de fabricantes, ni emite informes periciales. Las capturas corresponden al recorrido local con datos de práctica. [Resultados de las pruebas](docs/validacion.md).

## Navegación, sesión y teclado

Inspector inicia en **Nueva inspección**: primero consulta VIN (contador 17 y errores de campo), después registra el cotejo. Supervisor inicia en pendientes y puede usar **Consultar referencia** sin guardar. **Ver historial de inspecciones** ofrece tabla en escritorio y tarjetas en móvil; **Abrir por ID** permite recuperar una referencia compartida. El detalle compara documento y VIN lado a lado y muestra eventos con actor/fecha UTC. Los colores de estado siempre acompañan una etiqueta escrita.

Tab/Mayús+Tab recorre controles con foco visible. Tras guardar o elegir una fila, el foco va al detalle. Cancelar una confirmación devuelve el foco a la acción. Si expira la sesión, ingresá con la misma cuenta en esa pestaña para recuperar el borrador en memoria. **Salir**, cambiar de cuenta, cerrar o recargar la pestaña lo descarta; no se guarda en almacenamiento del navegador. **Estado de servicios** muestra comprobaciones técnicas cuando se despliega: API disponible y PostgreSQL caído son estados diferentes.
