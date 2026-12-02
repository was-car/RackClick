# P05 · pasos126–131 · resultado de la tanda

02.12.2026. **Definiciones126–128 cerradas técnicamente;129 y131 en progreso;130 pendiente de decisión de Wascar.** No se declara cerrado P-05 completo. [Contrato, matriz de33acciones y manual](../../../docs/P05-HERRAMIENTAS-RC9-126-131.md).

## Resultado y alcance

- Reutilizados P01–P04, su archivo original exacto y los comandos de inventario existentes. Añadidos append/reemplazo del inventario de un cliente, preview CSV de conexiones y efecto canónico `connections.createBatch`, instantáneas SQL por actor/cliente, búsqueda de metadatos conocidos y apertura de resultado por UUID/cara real.
- Añadidos CSV integrado de cliente y unión explícita de clientes autorizados, con recibo, revisiones y descarga validada. No exige las cinco capacidades globales de importación; lectura+exportación vigentes en cada cliente. La cuenta GUI ensayada recibió además `systemhaus.read` global, que figura también en sus permisos efectivos por cliente; no se afirma que esa capacidad sea un requisito universal para entrar a la GUI.
- Añadida recuperación de render sobre toda `ServerApp`: API nueva con identidad actual, export de inventario confirmado y copia global autorizada, referencias opacas limitadas y reintento explícito. No registra la excepción arbitraria ni vuelca almacenamiento, archivos, cookies, CSRF, contraseñas o claves. No es un manejador de todos los errores asíncronos ni recuperación de PostgreSQL caído.
- Reemplazo por cliente: plan, permiso de borrado, rescate anterior, confirmación y revisión actual+1; conserva seguridad/otros clientes e invalida Undo/Redo/consents anteriores, incluso ante UUID/valores ABA. Snapshots propios: veinte por página, todos retenidos; retirada lógica, sin borrar artefactos/auditoría ni restaurar automáticamente al seleccionarlos.

**Límite sin aceptar por el usuario:** la restauración global nativa sigue exigiendo inventario vacío. No equivale al reemplazo global de una instalación poblada. La consulta de alcance130 sigue sin respuesta: aceptar esa adaptación junto al reemplazo por cliente, o implementar el reemplazo global controlado. No se convierte el silencio en una decisión ni se acredita129/131 completos. S-50 continúa en S5 por el contrato previo.

## Candidata e integridad

| Pieza | SHA256 |
|---|---|
|Manifiesto51-P05-05|`f89cc4872a2a080aa6926133ee799bc834998a9be85023a679704a6dc0a6b463`|
|RackClick.Server.dll|`04f3347e0c2ff265c77364e5679a40ac2d6042b2bfdf0cddf6b56330318f34fb`|
|app.js|`8eed1ef5bcf2b85ad29e12e19a0d0b0069b613c33a80f5293bc4bc3744d7f16e`|
|app.css, sin cambio|`e6a3c8747c5ed9f3928a46cfa36c6c421b6676a8a1f963a4088ab316515bbbd4`|
|DLL de pruebas final|`e1bc4527105d676e0286fc49a5c3727a66381792d35ee9ffa814db5c1dfef0b8`|

Candidata completa de79archivos:61servidor y18frontend, SQL001–051 byteidénticos, sin dependencias ni versiones nuevas. Publicación Release con SDK10.0.401 y Node24.21.0; restore en locked-mode y binlogs privados por invocación. [BUILD.json](BUILD.json), [CANDIDATE.json](CANDIDATE.json), [FUENTES.json](FUENTES.json). La candidata05 sólo corrige presupuestos OpenAPI respecto a04; el frontend es byteidéntico.

Se construyó desde una copia privada del worktree completo existente. ROOT conserva diferencias previas en ServerApp (callback administrativo de otra tanda) y PostgresStore (guardia histórica `inventoryData`), así como tres fuentes ausentes anteriores: se aplicó sólo el delta propio, sin reemplazar esos archivos completos ni afirmar equivalencia/compilación total de ROOT.

## Pruebas ejecutadas por el coordinador

Windows11, PostgreSQL17.11 de laboratorio nuevo, ASP.NET HTTP loopback, WAF con cuenta SQL de ejecución restringida donde lo declara el fixture. No WindowsServer/servicio/TLS/DPAPI/MFA nativo ni reinicio Windows.

| Verificación final | Resultado |
|---|---|
|Focos nuevos: JSON cliente, CSV, snapshots, permisos/revisiones/bloqueos, inversión, búsqueda y OpenAPI|96/96 PASS,0 omitidas|
|Regresión pertinente P01–P04, administración de datos y compensación|177/177 PASS,0 omitidas|
|Frontend: diarios/autoridad/canonicalización, búsqueda, import/export y recuperación|142/142 PASS,0 omitidas|

Las dos suites .NET usan exactamente la misma DLLtest y candidata final. No se cuentan build o reejecuciones como funcionalidades/peso. Regresión177=30P01+38P02+32P03+48P04+18Datos+11Compensación. Los focos96 incluyen16nuevos de CSV integrado y5de presupuestos OpenAPI. [QUALITY-FOCAL.json](QUALITY-FOCAL.json), [REGRESION.json](REGRESION.json), [NODE-FINAL05.json](NODE-FINAL05.json).

Comandos reproducibles: SDK fijado → restore del proyecto de calidad con `--locked-mode` → build Release con referencias enlazadas a la candidata y `BuildProjectReferences=false` en una copia privada → `dotnet vstest` con filtros de las clases listadas en los recibos. Establecer `RACKCLICK_TEST_PG_ADMIN` sólo mediante un entorno privado de laboratorio nuevo; no poner conexión/contraseña en el comando ni publicar TRX/logs/binlogs crudos. El auxiliar privado `quality.py` retiene filtros, entradas, SHA y salidas. Las pruebas públicas están enumeradas en FUENTES.json; no precisan la base de D.

## Navegador y descargas

La evidencia final es [GUI.json](GUI.json); la secuencia completa está en [SECUENCIA-GUI.json](SECUENCIA-GUI.json). Son **tres laboratorios nuevos**, misma candidata: fases válidas core+CSV de GUI04, navegación de GUI05-tail y recuperación de GUI06-recovery. GUI04 y GUI05 terminaron globalmente en FAIL por errores posteriores de sus guiones, que se conservan; sólo se aceptan sus subfases que sí concluyeron en PASS. No se presenta una corrida completa predeterminada en verde, una continuidad de datos entre los tres clústeres ni QA personal de Wascar. Se evitaron repetir las fases ya válidas al corregir guiones sin cambios de producto.

- Edge158.0.4370.45: EN/DE/ES, texto sintético escapado, apertura de puerto en cara efectiva, append confirmado con pérdida200/consulta GET tras recarga, snapshot/rescate descargados con GUID/hash, preparación de replace sin commit ciego, CSV con espacios literales y Undo→recarga→Redo, stage no enviado con referencia/fence y snapshot retirado con artefacto íntegro.
- CSV integrado: cliente/unión en EN/DE/ES con administrador (seis descargas) y en EN con cuenta limitada a lectura/exportación de dos clientes (dos descargas); cuenta de sólo lectura recibe rechazo. Descargas reales por GUID, longitud y SHA; respuesta200 perdida recuperada sin otro POST; inventario y revisiones permanecen iguales. La preparación del estado `planned` fue un comando autorizado aparte en el fixture, antes de fijar el nuevo baseline.
- Navegación independiente: Inicio/A/B/A, búsqueda, selección y reconexión; pendiente real no enviado, referencia propia y cambio de actor en el mismo contexto. Se contrasta el estado de ambos clientes antes/después, sin comandos de inventario ni reenvíos automáticos.
- Recuperación: **composición sintética** del boundary congelado con un hijo que arroja una constante de prueba. Se monta en memoria mediante esbuild; no se reescribe la candidata ni se declara un fallo espontáneo de ServerApp. Prueba identidad nueva tras limpiar el API del hijo, permisos, idiomas, pérdida200/GET-only, descargas, cierre de referencias y ausencia de descarga tardía tras Reintentar. No borra el centinela IndexedDB ajeno.
- Reinicios sólo de ASP.NET del laboratorio, con PID nuevo y lectura exacta desde otra cuenta autorizada. No se reinició Windows ni se tocó una VM. Capturas ancladas e inspección visual se delimitan en VISUAL.json; prueban visibilidad técnica, no aprobación estética de Wascar.

El padre público es `development/server/tests/test_p05_inventory_tools_gui.py`; sus argumentos exigen DLL/frontend/salida privada nueva/script de navegación y permiten validar pines sin arrancar nada. Los tres guiones browser públicos están en `development/frontend/tests/`. La sonda independiente de navegación se conserva en `review/`, con variables de entorno explícitas. Nunca apuntar al puerto55018. Los wrappers/configuraciones con identidades sintéticas permanecen en `.local/`.

## Rojos, correcciones y límites de la evidencia

[SECUENCIA-PRUEBAS.json](SECUENCIA-PRUEBAS.json) conserva las corridas anteriores y sus hashes; los logs/TRX/binlogs se mantienen privados. Antes de implementar, rutas y parsers no existían; después se reprodujeron nombres CSV con espacios, metadatos snapshot corruptos, count/página no coherentes, Undo no canónico, límites de cuerpo y búsquedas incompletas. Se corrigieron con sus controles. La hash de fuentes JSON se hizo canónica sin alterar orden de arrays ni el hash del mapping original; una consulta200 válida podía ser rechazada por el frontend hasta esa corrección.

Los errores de fixtures no se usaron como rojo de producto: sort_order duplicado, extremos insertados fuera de su transacción, falta del permiso exacto `EXECUTE rc_comp_consent_lock` en el runtime del fixture, consulta administrativa tras revocar sus permisos y observación incorrecta de esperaSQL. Se corrigieron en pruebas, conservando los intentos.

En GUI03 el test esperaba sólo dos capacidades efectivas del cliente y omitía `systemhaus.read` global. En GUI04 la sonda de navegación usó `.click()` de HTML sobre un `<g>` SVG. En GUI05-tail el test de recuperación esperaba habilitado Crear exportación después de Close, aunque la casilla de confirmación debe quedar desmarcada y el botón deshabilitado. Se corrigieron sólo esas expectativas/guiones; producto, candidata y pruebas .NET permanecieron iguales. Las capturas del primer guion core apuntaban al viewport superior: se anclaron al panel realmente probado y se repitió ese recorrido antes de alegar inspección de la herramienta.

No se ejecutó el offline de nuevo, sino su fuente fijada. No es paridad física total, prueba de mil modelos, nueva instalación Windows ni aceptación manual. El CSV integrado protege celdas para hoja de cálculo y no se anuncia como entrada general reversible: unión/cross-rack/>128pares/celdas protegidas exigen sus perfiles adecuados. Los snapshots/export cliente/rescate están limitados a4MiB; el archivo original archivado puede llegar a32MiB. El JSONactual y los originales de procedencia siguen separados según P04.

## Revisión, seguimiento y conservación

[Dictamen independiente](review/DICTAMEN.md): identifica qué ejecutó el revisor y qué resultados del coordinador contrastó. Las comprobaciones propias no se atribuyen al revisor como nuevas ejecuciones PG/GUI. Matriz33/33 con responsables/pesos originales; O245 queda fuera de P05. [CIERRE.json](CIERRE.json) y [GENERADORES.json](GENERADORES.json) registran la conciliación documental.

Sólo126–128 suman3×5/22=15/22: **2363/44→2393/44≈54,39/100 del cierre restante**;150done/128pending/2in_progress,24resultados puntuados completos.53tareas/280subpasos/100puntos y fingerprintv5 conservados; las otras52tareas no cambian. No se recalcula un porcentaje global del producto.130sin respuesta;129/131sin crédito de cierre. Paso90aplazado y aceptación final deWascar pendientes.

D, todas lasVM, instalaciones, cuentas, resultados deWascar y laboratorio manualP01/Demo50 conservados. No acceso al puerto55018 ni cambio de credenciales, snapshots, servicios o bases ajenas. Sin commits, push, publicación o adopción. Los archivos de QA225–230 se añaden como **planned**, porque esta candidata no está instalada en el entorno manual. Registro y CHANGELOG conservan sus bytes históricos. [PRESERVACION.json](PRESERVACION.json), [ESCANEO-SECRETOS.json](ESCANEO-SECRETOS.json); el escaneo se limita a la selección de esta entrega, no al historial entero ni a discos/VM.

El escaneo automatizado conserva **un hallazgo**, no cero. La [revisión independiente de la expresión](review/ESCANEO-EXPRESION.md) comprueba que la línea señalada ya existía y contiene variables de autenticación/comparaciones y códigos constantes, sin un valor literal de credencial. Resultado delimitado:0secretos confirmados,1falso positivo revisado,0hallazgos sin resolver. No se suprimió la regla, se añadió una allowlist ni se cambió producto para alterar el resultado del escáner. No reclasifica el antecedente histórico F01 ni acredita todo el repositorio.
