# Retención y correlación operativa · A-04

01.12.2026. Aclaración técnica del contrato §6 para la candidata **51-A03-01**. No cambia la política de backups, la retención de claves MFA ni una instalación existente. No se ha operado D.

## Conservación vigente

Los **30 días son un mínimo de conservación de resultados**, no una orden de borrado al cumplir el día 30. La versión actual conserva estos registros sin caducidad temporal ni purga automática mientras permanezca íntegra la base. No se necesita un temporizador nuevo para conservar más tiempo. No se garantiza capacidad de disco ilimitada: vigilar volumen y espacio disponible, mantener backups verificados y escalar la capacidad sin borrar tablas o ficheros de evidencia.

| Registro | Política y dependencia |
|---|---|
| `operation` y recibos de operaciones por familia | Resultado original y digest conservados. Consulta/replay no filtran por edad; siguen sujetos a identidad y autorización actuales. No eliminar resultados para «limpiar». |
| `operation_cancellation` y marcas de cancelación por familia | Conservación indefinida. El fence impide la ejecución tardía del UUID original. No eliminarlo aunque parezca antiguo. |
| `audit_event`, contexto y objetos capturados | Conservación sin purga automática. Son evidencia transaccional, no un registro completo de cada intento HTTP. No rellenar histórico a partir del estado vivo. |
| Metadatos, manifiestos, partes y vínculos de compensación | Conservar el conjunto completo junto con recibos y auditoría originales/causales. Las claves foráneas y las verificaciones forman parte del contrato; no purgar por tabla o fecha aisladamente. |
| Previews y consentimientos de una nueva inversa | Su TTL, sesión, revisión y epoch siguen vigentes. El vencimiento impide una aplicación nueva; no invalida retroactivamente un recibo confirmado. No confundirlos con el resultado durable. |
| Logs privados de aplicación y ciclo de servicio | No hay un borrado o rotación automática añadido por A04. Conservar los que captura el runtime; vigilar espacio, con acceso restringido. No prometer que un proveedor de consola es por sí mismo un archivo durable. |
| Exportación mínima de auditoría | Conservar en destino privado identificado. Es una selección de metadatos, no backup ni entrada de restauración. A04 no borra el original ni fija expiración automática del archivo. |
| Dumps/backups, sobres y generaciones de claves | Su conservación y dependencias pertenecen a C5/F-06. Las propuestas históricas de 7 diarios/4 semanales no autorizan borrar operaciones, auditoría, claves o copias aquí. |

Una futura política que reduzca conservación exige: precisar qué resultado expira, mantener un testigo antireplay o un rechazo inequívoco de peticiones antiguas, preservar dependencias de compensación y backups, probar concurrencia/recuperación y revisar la conservación acordada antes de aplicarla. Esta tanda no implementa ni autoriza ese borrado.

## Consultar o recuperar una operación antigua

1. Conservar el **mismo** actor, cliente, UUID, comando, cuerpo y revisión originales del diario pendiente. No copiar cookies, tokens ni CSRF a la evidencia.
2. Consultar, con sesión y ámbito vigentes, `GET /api/v1/customers/{clienteId}/operations/{requestId}`. La edad no concede permisos.
3. `committed`: el resultado original está registrado; volver a leer el inventario. No repetir con otro UUID ni anunciar fallo sólo porque falle una recarga.
4. `cancelled`: el fence está registrado. El mismo comando tardío se rechaza; no cambiar su clave para saltarse esa decisión.
5. `notRecorded`: sólo informa que no se encontró ese recibo en esa consulta. No demuestra éxito, rollback, cancelación, ni que una petición retrasada no pueda llegar. El diario de la GUI se conserva. Si se desea cancelar, usar el protocolo autorizado con UUID, cuerpo y revisión originales; sólo el commit de su fence resuelve esa intención.
6. Un 401/403/404 exige resolver identidad/ámbito conforme al servidor; no prueba ausencia de la operación. Un 503 o una respuesta perdida mantiene la incertidumbre hasta consultar el resultado.

El replay confirmado conserva el mismo resultado lógico. La serialización inicial y la representación PostgreSQL `jsonb` pueden diferir en espacios/orden; no confundirlo con una operación distinta. Las pruebas comparan recibos y bytes de replay/status antes y después de envejecer el fixture.

## Evidencia ausente y compensación

Una compensación nueva requiere evidencia del servidor íntegra y autorización actual. Si falta un manifiesto, parte o vínculo requerido, se rechaza o se anuncia indisponible; **no** reconstruir desde el navegador. Un blob ausente puede impedir una inversa nueva sin impedir leer/repetir un recibo confirmado; metadatos incoherentes pueden impedir incluso esa consulta. Conservar la incidencia y contrastar con una copia verificada en otro destino antes de cualquier recuperación autorizada.

**Límite esencial:** si se pierden todos los recibos y fences, o se restaura una base anterior al commit, el sistema no puede demostrar el pasado ni distinguir universalmente un UUID histórico de uno nuevo. La garantía depende de conservar esos testigos. No reenviar automáticamente ni fabricar un recibo; resolver la pérdida y sus diferencias operativas antes de volver a escribir. A04 no acredita recuperación tras pérdida total o apagado abrupto.

## Canales y correlación

| Canal | Relación realmente disponible |
|---|---|
| Recibo de inventario y auditoría | `requestId`, `operationId` y UUID del evento donde el productor los vincula. Guardar identificadores observados, cliente/actor y la candidata instalada. |
| Lista administrativa | Evento, UTC, cuenta UUID/nombre actual, request UUID, acción y recurso principal. `resourceId` no enumera automáticamente todos los objetos afectados. |
| Respuesta HTTP 503 inesperada | `traceId` se registra también en el `ILogger` de ese fallo. No hay un `traceId` durable universal en `audit_event`. |
| MFA y herramientas locales | Algunos request UUID son internos. El actor registrado puede ser la cuenta creada/afectada, no el operador Windows. Ver la matriz A03. |
| Ciclo Windows | `runId`, UTC, código y salida del proceso. Un runId identifica un arranque, no una operación de negocio ni una sesión. |

El operador puede asociar el UUID que envió y el `traceId` de la respuesta observada **de esa misma solicitud** en una incidencia privada. Si no se conservaron juntos, escribir «no observado»; no unir por proximidad temporal ni suponer que un 503 corresponde a un commit. Fecha de auditoría usa reloj transaccional; no equivale al instante de recepción del commit. El nombre mostrado es actual, no histórico.

## Ubicación y límites de logs

- El host Windows crea `host-<runId>.jsonl` en el `LogDirectory` de **esa instancia**, con UTC/código/runId/exitCode. El diagnóstico privado aprobado espera la raíz de instancia y sus rutas relativas `runtime/logs` y `runtime/control`.
- El lanzador inicia el proceso de aplicación con captura privada de `stdout.log` y `stderr.log` bajo el directorio de ejecución creado por `RackClick.Process.ps1`. La configuración/recibo de la instalación identifica la ruta real; no asumir que dos instalaciones comparten carpeta.
- `RackClick.Setup.ServiceStatus.ps1` y `RackClick.Setup.ServiceDiagnostics.ps1` ya proyectan un vocabulario cerrado de diagnóstico. Los «cinco logs más recientes» y el máximo de 1.000 líneas son límites de **lectura del diagnóstico**, no una política que borre logs antiguos.
- Ese diagnóstico no exporta auditoría de negocio ni todo el stdout de la aplicación. EventLog, consola y archivos de runtime son destinos distintos; no se promete retención durable de un destino no configurado ni una plataforma universal de observabilidad.
- Mantener logs completos privados. No compartir carpetas completas, HAR, cuerpos HTTP, SQL, credenciales, cookies, cadenas de conexión o transcripciones. Para soporte, usar proyecciones aprobadas o los identificadores efectivamente observados; no buscar/copiar valores de secretos.

## Consulta y exportación mínima, paso a paso

Se realiza en un **equipo técnico con Python 3.12 y estas fuentes**, sin instalar Python ni modificar D/servicios. La herramienta es local y no inicia sesión, consulta la DB, hace HTTP ni borra nada.

1. En RackClick, iniciar sesión con autoridad **global `security.manage`** → **Auditoría**. Elegir actor/recurso si procede. Anotar en la incidencia privada el entorno/candidata, UTC observada y filtros; no contraseña o código MFA.
2. Para obtener cuerpos JSON de las páginas que realmente se consultaron: F12 → **Red/Network**, seleccionar la solicitud **GET `/api/v1/admin/audit`**, pestaña **Respuesta/Response** → copiar sólo el cuerpo de respuesta. Guardarlo como UTF-8 `pagina-01.json` en una carpeta NTFS privada de la incidencia. No copiar encabezados, cookies, petición completa, HAR o la respuesta de login.
3. Si hace falta otra página, usar la navegación normal con los mismos filtros y guardar su cuerpo como `pagina-02.json`. Conservar por separado el cursor `beforeId` usado, hora y filtros. Las páginas son lecturas nuevas, **no** un snapshot global; nuevas escrituras pueden cambiar el conjunto durante el recorrido. No interpretar `revision`/ETag de Systemhaus como versión global de auditoría. El exportador no autentica esas páginas ni demuestra que sean completas.
4. Abrir PowerShell en el checkout y ejecutar (rutas ilustrativas de un destino privado preparado por el operador):

   ```powershell
   py -3.12 -B .\tools\export_audit_metadata.py `
     --input 'C:\RackClick-Incidencia\pagina-01.json' `
     --input 'C:\RackClick-Incidencia\pagina-02.json' `
     --output 'C:\RackClick-Incidencia\auditoria-minima-01.json'
   ```

   Para una sola página, omitir la segunda línea `--input`. Si el archivo destino existe, elegir otro nombre: no se sobrescribe. Un rechazo de validación del cuerpo o del destino devuelve código 2 sin imprimir su contenido o ruta. Los errores de sintaxis de la línea de comandos pueden mostrar los argumentos: no incluir secretos en ellos. Ante error de E/S puede quedar un archivo parcial declarado; conservarlo y no tratarlo como una exportación completa.
5. Salida correcta: `status=exported`, páginas/eventos y SHA256. El archivo conserva únicamente UUID de evento/actor/request/recurso y UTC por evento; **omite también nombre de cuenta y texto de acción** para evitar compartir texto libre. Los originales siguen privados para consultar la acción en la GUI por eventId.
6. Límites: máximo 32 páginas, 100 eventos por página y 1 MiB por cuerpo; sin claves JSON duplicadas, campos ajenos, UUID inválidos o fechas sin UTC. Eventos repetidos se rechazan para evitar una falsa unión. El archivo declara `captured_pages_only`, `consistentSnapshot=false`, revisiones observadas y hashes de entrada. `capturedUtc` es la hora de transformación local, no una hora histórica de consulta reconstruida.
7. Conservar el archivo mínimo, su hash y la hoja privada de selección. Sigue conteniendo identificadores internos: no publicarlo automáticamente. No usarlo para restaurar ni como prueba criptográfica de autenticidad del servidor. Los hashes verifican bytes, no procedencia. No exportar raw logs con esta herramienta: no acepta ese formato ni procesa traceIds.

La investigación previa reutiliza los contratos de operaciones/auditoría, la matriz A03 y documentación oficial de [fechas PostgreSQL 17](https://www.postgresql.org/docs/17/functions-datetime.html), [transacciones](https://www.postgresql.org/docs/17/tutorial-transactions.html) e [ILogger ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/logging/?view=aspnetcore-10.0). No se añaden bibliotecas, SQL, endpoint o Serilog.

[Plan de la tanda](PLAN-A04-PASOS-096-100.md) · [Operaciones pendientes](OPERACIONES-PENDIENTES.md) · [Matriz de acciones](A03-MATRIZ-AUDITORIA-EXTERNA.md).
