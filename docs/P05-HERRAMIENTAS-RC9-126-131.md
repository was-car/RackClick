# P05 · herramientas RC9 y recuperación colaborativa · pasos 126–131

02.12.2026. Contrato y manual de la implementación de desarrollo. Este documento describe código; no constituye aceptación de Wascar ni acredita por sí mismo pruebas PostgreSQL, GUI o instalación.

## Estado, referencia y condición de cierre

La candidata técnica completa es **51-P05-05**, esquema SQL51, con manifiesto `CANDIDATE.json` SHA256 `f89cc4872a2a080aa6926133ee799bc834998a9be85023a679704a6dc0a6b463`. Su DLL declara SHA256 `04f3347e0c2ff265c77364e5679a40ac2d6042b2bfdf0cddf6b56330318f34fb` y su `app.js`, `8eed1ef5bcf2b85ad29e12e19a0d0b0069b613c33a80f5293bc4bc3744d7f16e`. El manifiesto corresponde a la candidata privada existente, no a una instalación adoptada. No está instalada en D ni en las VM; se conserva el laboratorio manual del puerto 55018 y sus datos/resultados.

Referencia RC9 adoptada: SHA256 `63a60c4b52360211e1ae90b2e38541dc76bf372007219868e7c203af9223ea96`; fuente transformada `evidence/integrated-source.jsx`, SHA256 `dda18f60915b0058a8d65329e04464599bb3b3d6e48532dc48efc213328fa7ad`. Es contraste de fuente, no ejecución nueva del offline. Se conserva su aspecto y Click-Click; no se convierte el almacenamiento local offline en autoridad sobre PostgreSQL.

El plan rector es [PLAN-P05-PASOS-126-131.md](PLAN-P05-PASOS-126-131.md). La evidencia central, denominada **E5**, es `evidence/s1-20261201/p05-126-131/`. Los resultados de integración, regresión, PG17/HTTP, GUI, revisión y candidata deben conciliarse por el coordinador en [E5/RESULTADOS.md](../evidence/s1-20261201/p05-126-131/RESULTADOS.md), **pendiente de completar al redactar este manual**. No se asignan aquí cantidades de pruebas ni resultados no contrastados. Una composición GUI con un hijo que arroja un error sintético debe identificarse como tal; no equivale a un fallo espontáneo del servidor instalado.

| Paso | Condición documental y pendiente real |
|---|---|
|126 / P-05.01|Lista finita, fuentes y responsabilidades definidas aquí; susceptible de cierre tras revisión independiente.|
|127 / P-05.02|Importaciones e informes diferenciados, con contratos/límites; susceptible de cierre de definición tras revisión.|
|128 / P-05.03|Snapshots, rescate y causalidad definidos por ámbito; susceptible de cierre de definición tras revisión.|
|129 / P-05.04|Implementación presente, pero su cierre completo requiere resultados finales de E5 y resolver la condición130.|
|130 / P-05.05|**SIN respuesta de Wascar sobre el reemplazo global de una instalación poblada**. No hay aceptación de la adaptación como equivalencia completa ni aplazamiento aprobado de ese faltante.|
|131 / P-05.06|Manual preparado; cierre completo condicionado a130, revisión independiente y evidencia final del coordinador. Aceptación final de Wascar separada.|

La restauración global actualmente implementada sólo funciona con inventario vacío. El reemplazo por cliente existente no implementa, ni autoriza a dar por aceptado, el reemplazo simultáneo de toda una organización poblada. La decisión pendiente130 se conserva abierta; no se cambia el contrato mediante una nota de documentación. El retorno de campo S-50 permanece en S5 por la decisión contractual previa, sin crear otro aplazamiento.

## Qué operación corresponde a cada archivo o intención

| Necesidad | Operación implementada | Efecto y separación |
|---|---|---|
|JSON externo hacia clientes nuevos|Administración → importación normal P01/P02/P04|Crea UUID de clientes/objetos nuevos mediante mapping y plan; no fusiona nombres con clientes existentes.|
|Añadir rack/proyecto a un cliente existente|JSON del cliente, modo `append`|Un único commit del conjunto seleccionado; UUID nuevos por plan. No actualiza objetos homónimos. Los dos botones RC9 `importRackJSON`/`mergeProject` compartían este append.|
|Reemplazar inventario de un cliente existente|JSON del cliente, modo `replace`|Conserva la fila/UUID de cliente, seguridad y otros clientes. Sustituye sólo su inventario tras impacto, rescate previo y confirmación.|
|Copia global nativa hacia un inventario vacío|Administración → datos y copias → restaurar|Sólo destino completamente vacío; conserva las identidades nativas de la copia conforme al contrato P01/P04. No es merge global.|
|CSV de conexiones RC9 local al rack|Importar conexiones CSV al rack|Añade1–128 pares existentes, todos o ninguno. No crea equipos, puertos, jerarquía ni inventario desde informes arbitrarios.|
|CSV integrado de cliente o unión de clientes|CSV integrado de conexiones|Informe completo de enlaces, con manifiesto de UUID/revisiones y permisos actuales de todos los clientes elegidos. No es entrada general del importador.|
|CSV nativo de consulta|Consultar inventario → Puertos/Cables → informe CSV|Perfil nativo de informe con contexto/UUID; permanece separado del perfil integrado y del importador RC9.|
|Guardar un punto de inventario confirmado|Instantáneas del cliente|Artefacto SQL inmutable con etiqueta y recibo propio. No es una segunda base maestra en el navegador.|
|Recuperación tras fallo de render|Recuperación de RackClick|Exportación SQL autorizada del cliente/global y referencias opacas; reintento explícito de aplicación. No reconstruye borradores.|

Los formatos JSON admitidos reutilizan los nueve perfiles P04: las tres variantes RC9 y los nativos cliente/rack/backup v1/v2. Un archivo JSON nativo actual y su original archivado son objetos diferentes. El contexto completo P04 exige **JSON actual + los originales pertinentes por separado**, con sus hashes/recibos; no se copia indiscriminadamente una raíz global RC9 dentro de cada cliente.

## Permisos y límites exactos

Los permisos se vuelven a comprobar en el servidor; ocultar un botón no concede autoridad. La lectura de un recibo histórico y su descarga requieren permisos vigentes. Los originales, planes, snapshots y artefactos protegidos pertenecen a su actor/Systemhaus; un UUID o hash no es una credencial.

| Familia | Permiso vigente |
|---|---|
|Staging/importación normal, append y preview CSV|Las cinco capacidades **globales** `systemhaus.manage`, `security.manage`, `customer.create`, `inventory.edit`, `reports.export`. Append/replace exige además `inventory.read` e `inventory.edit` sobre el UUID de destino; preview CSV comprueba lectura y el commit requiere escritura del cliente.|
|Reemplazo de cliente y preparación de restore de snapshot|Los permisos de importación anteriores **más `inventory.delete` del cliente elegido**. Append no exige esa capacidad de borrado. Consulta/cancelación/rescate no ejecutan el reemplazo.|
|Snapshot, JSON de cliente/rack y CSV integrado/nativo|`inventory.read` y `reports.export` actuales en el cliente. La unión CSV exige ambos en **cada** cliente de su manifiesto, sin inventar un permiso global de importación.|
|Copia global de inventario, también en fallback|Cuatro capacidades globales: `systemhaus.manage`, `security.manage`, `inventory.read`, `reports.export`. No se exige `customer.create`/`inventory.edit` para descargar una copia.|
|Restore global vacío/Demo50 administrativos|Permisos globales de administración y creación/escritura del contrato de datos; disponibles sólo en inventario vacío. No existen estas acciones en el fallback de render.|

MiB significa1.048.576 bytes; el límite del archivo no es el del cuerpo HTTP que contiene base64 o mappings.

| Dato/solicitud | Límite implementado |
|---|---|
|Original JSON archivado P01 y copia global nativa|32 MiB; perfil global hasta 500 clientes y 100.000 filas de inventario.|
|Append a cliente|1–32 fuentes; suma de originales hasta 32 MiB; resultado combinado y mapa limitados a 100.000 filas/entradas según su perfil. Lote inventariado en un commit, no 32 imports parciales.|
|Replace a cliente|Una fuente; original hasta 32 MiB. El JSON anterior de rescate debe caber en el límite de exportación de cliente.|
|Cuerpo HTTP de staging P01/preview P01 y preview/restore administrativos|45 MiB según `InventoryDataAdministrationEndpoints.MaximumBodyBytes`; el original decodificado sigue limitado a32 MiB.|
|Cuerpo de `POST /customers/{id}/imports/preview`|64 MiB, sólo para esa ruta exacta de preview. No amplía el total de originales ni los límites de inventario.|
|JSON exportado de cliente o rack, snapshot y rescate anterior a replace|4 MiB y 100.000 filas; sin truncar. El componente conectado del rack puede abarcar varios racks y extremos de sala.|
|CSV de importación|4 MiB;1–128 pares;64 columnas;8192 unidades UTF-16 por celda. La nota de conexión tiene límite2000.|
|CSV integrado de cliente/unión|1–500 clientes distintos,10.000 filas y 4 MiB; scope cliente exige exactamente uno. Sin archivo parcial si se rebasa un límite.|
|Cuerpo de intención CSV integrado|65.536 bytes (64 KiB), con UUID/revisiones explícitos; no contiene los bytes CSV.|
|Snapshots|Etiqueta válida1–200 caracteres; página GUI de 20 elementos. La API acepta `limit`1–20. **Veinte no es el máximo de snapshots conservados.**|
|Otras rutas de cuerpo ordinario|16.384 bytes salvo excepciones expresas de `Program.cs`; no se concede el presupuesto grande a commit/cancelación u otras rutas por parecido de nombre.|

Fuentes de estos límites: `InventoryDataAdministrationArchive.cs`, `InventoryJsonExport.cs`, `InventoryRackJsonExport.cs`, `InventoryClientImportEndpoints.cs`, `InventoryCsvImport.cs`, `InventoryReports.cs`, `InventoryRc9CsvExportEndpoints.cs` y los OpenAPI correspondientes. El tamaño de un paquete o una cadena base64 no permite deducir otro máximo para el original.

## Protocolo común de confirmación y recuperación

Una selección o preview no cambia inventario. El éxito de una escritura se anuncia después del commit con recibo, UUID de solicitud/operación y revisión. Los conflictos412 requieren cargar el estado actual y preparar otra revisión; no se reenviará automáticamente el POST anterior con una revisión nueva.

Antes de enviar se guarda una intención opaca propia en IndexedDB. Una respuesta perdida se recupera mediante **GET del UUID original**. `notRecorded` significa que todavía no hay recibo visible: no demuestra rollback, cancelación ni que una solicitud en vuelo haya terminado. No borrar datos del navegador para quitar el aviso.

Para importaciones JSON y comandos CSV, la cancelación explícita solicita una barrera persistente del servidor. Si el commit ya existe, se recupera su recibo; no se revierte. Cancelar nunca es Undo. El efecto SQL de `connections.importCsv` se normaliza a `connections.createBatch` dentro de la transacción para reutilizar Undo/Redo; la huella de idempotencia conserva la intención CSV original. No se vuelve a resolver el archivo al aplicar una inversión histórica: rigen la evidencia tipada y las guardas de revisión existentes.

Los snapshots y otros informes de sólo lectura pueden ofrecer cerrar **sólo una referencia local**, con advertencia explícita de que la solicitud no queda cancelada y su artefacto puede aparecer después. En el fallback, cerrar un export cliente desconocido exige esa casilla y otro GET previo. El cierre usa comparación de referencia para no borrar otra solicitud. Para el backup global existe su cancelación administrativa; una cancelación ya confirmada puede cerrarse tras GET, mientras `notRecorded` conserva la referencia pendiente hasta la acción explícita aplicable.

La revisión de replace es siempre la revisión bloqueada actual del cliente+1, nunca la revisión histórica del archivo. Así se invalidan Undo/Redo y consentimientos anteriores, incluso si vuelven los mismos UUID y valores (caso ABA). No se borran auditorías, evidencias ni fences anteriores.

## Manual de uso y rótulos EN/DE/ES

Estos pasos describen la GUI de la candidata, no la disponibilidad en la instalación manual conservada. Seleccione primero el idioma en Configuración. Los siguientes rótulos proceden de los diccionarios de la candidata; los nombres, notas y etiquetas escritos por el usuario mantienen su texto. Las herramientas de cliente aparecen bajo **Información e informes**, plegadas por defecto.

| Ubicación/acción | English | Deutsch | Español |
|---|---|---|---|
|Herramientas del cliente|Information and reports|Informationen und Berichte|Información e informes|
|Consulta|Browse inventory|Inventar abfragen|Consultar inventario|
|Campo de búsqueda|Literal text|Wörtlicher Text|Texto literal|
|Abrir resultado|Open location|Ort öffnen|Abrir ubicación|
|Sin coincidencias|No results|Keine Ergebnisse|Sin resultados|
|JSON al cliente existente|Import JSON into this customer|JSON in diesen Kunden importieren|Importar JSON a este cliente|
|Modo append|Append inventory|Inventar anhängen|Añadir inventario|
|Modo replace|Replace customer inventory|Kundeninventar ersetzen|Reemplazar inventario del cliente|
|Staging de herramienta|Archive original bytes|Originalbytes archivieren|Archivar bytes originales|
|Preview de herramienta|Request preview|Vorschau anfordern|Solicitar vista previa|
|Commit de herramienta|Confirm import|Import bestätigen|Confirmar importación|
|Archivo de herramienta|Source file|Quelldatei|Archivo de origen|
|Sitio de mapping|Site|Standort|Sitio|
|Edificio de mapping|Building|Gebäude|Edificio|
|Sala de mapping|Room|Raum|Sala|
|Rack de mapping|Rack name|Rackname|Nombre de rack|
|Importación CSV|Import rack connections from CSV|Rack-Verbindungen aus CSV importieren|Importar conexiones CSV al rack|
|Export integrado|Integrated connections CSV|Integriertes Verbindungs-CSV|CSV integrado de conexiones|
|Generar integrado|Generate integrated CSV|Integriertes CSV erzeugen|Generar CSV integrado|
|Snapshots|Customer snapshots|Kunden-Snapshots|Instantáneas del cliente|
|Guardar snapshot|Save snapshot|Snapshot speichern|Guardar instantánea|
|Campo de snapshot|Snapshot label|Snapshot-Bezeichnung|Etiqueta de instantánea|
|Preparar restore|Prepare reviewed replacement|Geprüften Ersatz vorbereiten|Preparar reemplazo revisado|
|Retirar metadatos|Retire snapshot metadata|Snapshot-Metadaten stilllegen|Retirar metadatos de instantánea|
|Importación administrativa nueva|Import into new customers|In neue Kunden importieren|Importar en clientes nuevos|
|Datos administrativos|Data and inventory copies|Daten und Inventarkopien|Datos y copias de inventario|
|Crear copia global administrativa|Create inventory copy|Inventarkopie erstellen|Crear copia de inventario|
|Fallback: cargar|Load authorized recovery|Autorisierte Wiederherstellung laden|Cargar recuperación autorizada|
|Fallback: cliente|Create confirmed customer export|Bestätigten Kundenexport erstellen|Crear exportación confirmada del cliente|
|Fallback: global|Create global inventory backup|Globale Inventarsicherung erstellen|Crear copia global de inventario|
|Fallback: reintentar|Retry application|Anwendung erneut versuchen|Reintentar aplicación|

### A. Buscar y abrir una ubicación

1. Abra el cliente por su tarjeta/UUID. Entre en Información e informes → Consultar inventario → Buscar.
2. Escriba en Texto literal y, si conviene, elija Objeto. La búsqueda de cliente cubre nombres/contexto y campos persistidos de equipo: serie, modelo, IP, firmware, texto de notas, preset/vendor y fabricante/familia/modelo/SKU de identidad hardware. No busca arbitrariamente JSON de extensiones ni originales globales archivados como si fueran del equipo.
3. Sin coincidencias se muestra la consulta literal entre comillas angulares junto a Sin resultados, también en EN/DE/ES. Una cadena como `<img>` es texto; no se interpreta como HTML.
4. Pulse Abrir ubicación en el resultado identificado por UUID. Se abre rack/jerarquía, se despliega el equipo cuando procede y se enfoca/desplaza el objeto. Para puertos `face:auto`, se usa la proyección física adoptada `irPortFace`; un NAS automático puede abrir su cara trasera, no siempre la frontal.
5. El campo Search de la barra del rack es un filtro visual local de equipos. No sustituye a la búsqueda de cliente ni a la pestaña Cables; esta diferencia aparece en la ayuda de consulta. Al volver/iniciar/cambiar cliente se desmonta el panel identificado por actor+UUID, descartando sus filtros/selección/reconexión locales. Los diarios persistidos de solicitudes no se borran por navegar.

La comprobación de unos casos de metadatos, mensaje vacío y foco no acredita por sí sola toda la matriz de navegación/pendientes de O-202; véase la evidencia específica que consolide E5.

### B. Importar JSON en clientes nuevos

1. Abra Administración → Datos y copias de inventario → Importar en clientes nuevos.
2. En Archivo, seleccione el JSON. Pulse Guardar original y comprobar formato. Revise formato, SHA256 y diagnósticos; tener un original archivado no significa tener inventario importado.
3. Declare cada grupo de cliente nuevo y todas las asignaciones de rack. En RC9 revise sitio/edificio/sala/nombre de rack; el nombre del archivo no decide el cliente de destino. Revise también la inspección P02/original cuando sea pertinente.
4. Pulse Crear plan de importación inmutable. Examine UUID nuevos, conteos y mapa; marque la confirmación y pulse Importar plan en clientes nuevos.
5. Ante resultado incierto, use Consultar resultado original y la cancelación confirmada de ese flujo, conservando su UUID. No rehaga el import bajo otro UUID suponiendo que el anterior falló.

### C. Añadir o reemplazar inventario de un cliente existente

1. Abra el cliente correcto → Información e informes → Importar JSON a este cliente. Compruebe **nombre y UUID**, revisión del cliente y del Systemhaus.
2. Elija Añadir inventario o Reemplazar inventario del cliente. El cambio de modo/archivos retira la preparación anterior; no conserva una confirmación obsoleta. Sin `inventory.delete` de destino, replace no está disponible.
3. Seleccione1–32JSON para append o uno para replace. Pulse Archivar bytes originales. Cada original queda identificado por `stageId`/SHA256; no se guarda su contenido en el diario del navegador.
4. Elija cada fuente en Origen. Revise/edite etiqueta de grupo y asignaciones; en RC9 complete sitio, edificio, sala y rack. Las páginas muestran20 asignaciones; recorra todas las que necesite. Marque la revisión explícita y pulse Solicitar vista previa.
5. Examine destino/revisiones, conteos entrantes, inventario que se eliminará, SHA256 del plan y mapa paginado de identidades. `fresh` significa UUID nuevos. `preserveNativeTarget` sólo se ofrece para replace nativo del mismo cliente, después de comprobar colisiones; no se infiere de nombres iguales.
6. Para replace, pulse Descargar inventario inmutable anterior al reemplazo y conserve el archivo. El navegador verifica bytes/hash y permisos actuales antes de permitir la confirmación del plan.
7. Marque la revisión de impacto y escriba **exactamente** `APPEND CUSTOMER INVENTORY` o `REPLACE CUSTOMER INVENTORY`. Son literales de protocolo y permanecen iguales en los tres idiomas. Pulse Confirmar importación.
8. Compruebe el recibo y la revisión nueva. Si queda pendiente, Consultar operación recupera el mismo UUID por GET; la casilla de cancelación habilita Impedir ejecución y cancelar. Un plan412 requiere otra vista previa.

`sourcesSha256` utiliza las tres claves ASCII ordenadas como el servidor (`mappingSha256`, `originalSha256`, `stageId`), manteniendo el orden de las fuentes. Cada `mappingSha256` liga los bytes JSON originales de su mapping; no se canonicaliza el texto del usuario para recalcularlo.

### D. Importar conexiones CSV locales al rack

1. Abra el rack elegido del cliente → Información e informes → Importar conexiones CSV al rack.
2. Seleccione `.csv` o `.txt`, UTF-8 válido, con BOM opcional. Se admiten coma, CR/LF/CRLF, campos entre comillas, saltos dentro de comillas y comillas dobles escapadas.
3. El perfil exige las columnas equivalentes a `From Device`, `From Port#`, `To Device`, `To Port#`; puede usar tipo de extremo, nota y Cross. Cabeceras ambiguas/duplicadas, ancho de fila inconsistente o texto malformado rechazan el conjunto. Rack/patch/Created/color no restauran metadatos físicos: son campos ignorados por este importador.
4. Pulse Archivar bytes originales y después Solicitar vista previa. El diagnóstico JSON de staging **no valida el CSV** y puede indicar formato JSON no admitido; la validación CSV es esta segunda operación.
5. Examine las filas completas: UUID de equipo, grupo y puerto, tipo, `gn`, etiqueta, estado y nota. Nombres de dispositivo y notas conservan espacios significativos. `gn` y tipo se interpretan con sus reglas de formato, pero nunca `gn` solo como identidad global.
6. Cada nombre exacto debe identificar un solo equipo **dentro del rack**, y número/tipo un solo puerto de ese equipo. Se rechazan ambigüedad, Cross no vacío, extremos entre racks, duplicados/ocupados, disabled/faulty y conectores/energía incompatibles. Un texto `false` no vacío en Cross tampoco declara un enlace local válido.
7. Si hay reservados, confirme los UUID mostrados. Marque Confirmar importación y ejecute. El navegador envía rack/stage/hash/reservados; el servidor vuelve a resolver los pares dentro de su transacción, sin fiarse de pares sugeridos por el navegador.
8. Compruebe recibo/revisión y, cuando la elegibilidad lo permita, los controles generales Undo/Redo. Los128 pares se aplican juntos; no hay división automática en bloques ni omisión de filas malas.

### E. Exportar CSV integrado, de un cliente o de varios

1. Abra un cliente autorizado → Información e informes → CSV integrado de conexiones.
2. En Ámbito elija Cliente actual, o Clientes autorizados seleccionados y Cargar clientes autorizados. Filtre por nombre/UUID, marque la selección explícita y revise sus revisiones. Seleccionar todos los clientes autorizados listados significa exactamente esa lista, no toda la organización sin permiso.
3. Marque la confirmación de UUID/revisiones y pulse Generar CSV integrado. Sin permisos actuales de lectura/exportación en un cliente seleccionado se rechaza todo el conjunto.
4. Descargue mediante Descargar CSV verificado. La recuperación histórica vuelve a autorizar **todo** el manifiesto, aunque sus revisiones de origen ya no sean actuales. La descarga no genera otra copia ni modifica inventario.
5. Si se pierde la respuesta, Consultar operación original hace GET; si decide cancelar, use su casilla y Cancelar exportación original. Un commit ya confirmado devuelve el artefacto existente. Cerrar recibo no lo elimina del servidor.

Perfil `rc9-integrated-connections-v1`: BOM UTF-8, coma, todos los campos entre comillas, escape de comillas dobles y CRLF, incluido el último registro. Las once columnas son:

```text
Rack,From Device,From Port#,From Type,To Device,To Port#,To Type,Cable/Note,Cross-Rack,Patch Status,Created
```

La unión añade al principio `Client`, `Kunde` o `Cliente`. Cada conexión aparece una vez. Tipos PT y patch se rotulan conforme al perfil/idioma; nombres y notas conservan su texto. `Created` usa el valor legacy conservado o el timestamp SQL real normalizado; no se inventa una fecha. Dosen/dispositivos finales conservan su ubicación de sala real y no se les inventa un rack.

La codificación declarada `spreadsheet-safe-apostrophe-v1` antepone protección a celdas que empiezan por apóstrofo/TAB/CR/LF o cuyo primer carácter no blanco es `=`, `+`, `-` o `@`. No se retiran apóstrofos indiscriminadamente al importar. Un informe integrado puede tener muchos racks, Cross, más de 128 pares y celdas protegidas; **no se promete su reimportación directa ni un roundtrip CSV general**. Para recuperar inventario completo se usa el contrato JSON, no este informe.

**Adenda de vigencia CSV:** [P05-ALCANCE-CSV-EXPORTACION.md](P05-ALCANCE-CSV-EXPORTACION.md) documentó el hueco antes de implementar; su expresión «sin nuevas rutas implementadas» es histórica. [PLAN-P05-CSV-INTEGRADO.md](PLAN-P05-CSV-INTEGRADO.md) fija el diseño aprobado. En la candidata51-P05-05 existen `InventoryRc9CsvExport.cs`, endpoints/OpenAPI, adaptador y `InventoryRc9CsvExport.jsx`. Esto supera la ausencia de código de O-243/O-244; no convierte aquel mapa previo en una prueba ejecutada ni acredita aceptación.

### F. Snapshots: guardar, descargar, preparar restore y retirar

1. Cliente → Información e informes → Instantáneas del cliente. Escriba Etiqueta de instantánea y pulse Guardar instantánea.
2. Se guarda el inventario SQL actual con revisión/hash/UUID y auditoría/recibo, sin incrementar la revisión de inventario por crear la copia. La lista es propia del actor y cliente, con veinte elementos por página y navegación anterior/siguiente.
3. **Todos los snapshots conservados siguen accesibles mediante paginación; no hay máximo de veinte ni eliminación del vigésimo primero.** Un snapshot retirado sigue mostrando su estado; su artefacto/historial no se borra.
4. Seleccione un recibo para ver revisión y SHA256. Descargar inventario confirmado reconsulta identidad/permisos y recibo antes de liberar bytes. Si la revisión es histórica, se muestra junto a la actual.
5. Para restore marque que quiere preparar el reemplazo de ese UUID y pulse Preparar reemplazo revisado. Sólo prepara el archivo nativo en la herramienta JSON en modo replace: después debe archivarlo, revisar el mapping/plan/impacto, descargar el rescate previo y confirmar como en C. Seleccionar el snapshot no cambia inventario.
6. Para retirar metadatos marque `RETIRE SNAPSHOT` mediante su casilla y pulse Retirar metadatos de instantánea. Es una nueva operación idempotente de metadata, no una eliminación de archivo.
7. Si creación/retirada quedó sin respuesta, consulte su UUID. Cerrar esta referencia local advierte que **no cancela** y que el resultado puede aparecer después en el listado. No hay restore automático ni POST de creación al recargar.

### G. Copia global y restore vacío administrativos

Administración → Datos y copias de inventario → Crear copia de inventario produce el JSON global consistente. Para restaurar, seleccione la copia, pulse Previsualizar archivo, examine conteos/hash y confirme Restaurar inventario **sólo si todo el inventario está vacío**. Una instalación poblada mantiene estas acciones de restore/Demo50 indisponibles. No es un backup PostgreSQL/Windows ni contiene cuentas, contraseñas, permisos, sesiones, MFA, claves, preferencias o plantillas.

### H. Rescate y fallo de render

La aplicación completa está envuelta por `ServerRecoveryBoundary` en la entrada `ServerApp.jsx`; también se conserva el boundary pequeño de las tres herramientas. El externo cubre errores de render de sus descendientes, incluidos rack/inspector/admin. **No es un handler global `window.error`/`unhandledrejection`**, ni cubre por sí solo un fallo de carga del bundle, errores asíncronos de eventos o un fallo dentro de su propio fallback.

1. En Recuperación de RackClick se muestra el código constante `SERVER_UI_RECOVERY`. El objeto Error, su mensaje/pila y la información de React no se guardan ni se exportan como diagnóstico.
2. Reintentar aplicación remonta el árbol con clave nueva. No borra IndexedDB, no reenvía comandos pendientes y no restablece credenciales. Puede perderse un borrador de componentes ya desmontados; no se lo anuncia como respaldado.
3. Cargar recuperación autorizada crea una API independiente y vuelve a leer `/me` usando la cookie vigente. No copia sesiones del árbol fallido; su cleanup puede haber vaciado el singleton anterior. Elija expresamente un UUID con lectura/exportación actuales.
4. Revise su revisión, marque la confirmación y pulse Crear exportación confirmada del cliente. Se reutilizan export y diario P03; un recibo previo se consulta GET. Antes de descargar se vuelven a comprobar identidad/CSRF/permisos y recibo. Un cambio de actor/Systemhaus o desmontaje impide una descarga tardía.
5. Descargar solo referencias de operaciones entrega el formato no restaurable `RackClickOperationReferences`, con `confirmedInventoryIncluded:false` y `restorable:false`. No contiene inventario, archivos, cuerpos de comandos, cookies, CSRF, tokens, contraseñas ni storage arbitrario. Se limita a los tres slots propios P05 del cliente elegido.
6. Si dispone de las cuatro capacidades globales de copia, también aparece Crear copia global de inventario. Su salida32 MiB es inventario SQL confirmado, no cuentas/MFA/originales/borradores. Usa el diario administrativo existente; otra acción administrativa pendiente bloquea un nuevo POST. No se ofrecen restore, Demo50 ni borrar datos desde el fallback.
7. Una exportación cliente no registrada puede cerrarse localmente sólo con la advertencia «Esto no cancela la solicitud…». Para backup global puede pedirse su fence de cancelación. Consultar/cerrar no deben presentarse como restauración ni como éxito de un inventario sin commit.

Los accesos normales JSON/copia de administración y las referencias P05 son el equivalente autorizado del respaldo desde alertas/recuperación. No se promete un botón literal de autosave offline en cada aviso de operación; los permisos, bloqueos y contexto real de la candidata rigen su disponibilidad.

## Diarios y rescate de referencias: fronteras deliberadas

| Diario | Clave de aislamiento y contenido |
|---|---|
|`RackClick.InventoryImport.v1`|Origen+Systemhaus+actor; intención P01, UUID/revisión/hashes y referencias de etapa. No archivo/mapping completo.|
|`RackClick.InventoryTools.v1`|Origen+Systemhaus+actor+cliente+kind. Sólo tres slots: `client`, `csv`, `snapshot`; referencias cerradas. Para CSV pueden persistirse UUID de reservados confirmados para reconstruir su intención de cancelación.|
|`RackClick.InventoryExportReferences.v1`|Origen+Systemhaus+actor+cliente+scope+rack; referencia P03 con revisión/UUID. No bytes del JSON ni nombre del usuario.|
|`RackClick.InventoryRc9CsvExport.v1`|Origen+Systemhaus+actor; UUID/hash de intención, scope/idioma y manifiesto acotado de UUID/revisiones. No CSV, nombres, sesión o cuerpo arbitrario.|
|`RackClick.AdminInventoryData.v1`|Origen+Systemhaus+actor; intención administrativa opaca. El fallback sólo inicia/cancela su acción `backup`, no ejecuta referencias restore/Demo50.|

El rescate P05 lee las tres claves exactas de InventoryTools de **un** contexto; no enumera bases/keys ajenas ni exporta los diarios de comandos completos. No todos los diarios antiguos del producto contienen el mismo esquema, por lo que tampoco se puede volcar todo IndexedDB y llamarlo seguro. No hay cuarentena de inventario raw local que reparar, ordenar, restaurar o borrar como maestro. Si una referencia está corrupta o el almacenamiento falla, se bloquea el nuevo envío y se conserva la información para revisión; no se borra silenciosamente otra referencia.

## Matriz exacta de acciones responsables P-05

Origen: [TRAZABILIDAD-RC10-MAESTRA.csv](TRAZABILIDAD-RC10-MAESTRA.csv), delimitador`;`, filtro exacto `Resultado responsable == P-05`: **33 acciones**. En todas, la fuente conserva `Añade peso=No`. Las disposiciones de la tercera columna son las originales del CSV, no nuevos resultados de QA. O-240–O-244 mantienen P-01/P-02/P-03/P-04 como relacionados. **O-245 no forma parte de esta matriz.**

| ID RC10 | Acción exacta | Disposición CSV | Equivalencia actual y límite que debe verificarse |
|---|---|---|---|
|O-199|Buscar en cliente completo|completar|A: consulta por cliente y campos persistidos de equipo; no búsqueda de JSON arbitrario. Resultados/negativos finales en E5.|
|O-200|Abrir resultado de búsqueda|adaptar|A: UUID, foco/desplazamiento, equipo desplegado y cara por `irPortFace`; homónimos requieren evidencia específica.|
|O-201|Buscar dentro del rack|completar|A: filtro visual local del rack diferenciado de búsqueda de cliente/Cables; no afirmar filtrado global de cables por el campo local.|
|O-202|Limpiar búsquedas al navegar cliente|completar|A: estado del panel por actor+cliente se descarta al desmontar; diarios pendientes persisten. Matriz completa de volver/iniciar/cambiar con draft/reconexión/pendientes a contrastar en E5.|
|O-203|Consultar mensaje de búsqueda vacía|conservar|A: mensaje localizado y consulta literal escapada EN/DE/ES.|
|O-240|Importar conexiones CSV|implementar|D: staging exacto+preview UUID+commit atómico local al rack. No equipos ni lotes parciales.|
|O-241|Resolver puerto CSV por nombre/número/tipo|implementar|D: nombre exacto único y número/tipo inequívoco dentro del rack; grupo/UUID visible. No elegir la primera coincidencia.|
|O-242|Rechazar CSV de enlaces cross-rack|implementar|D: Cross no vacío y extremos fuera del rack se rechazan; no inventar enlaces.|
|O-243|Exportar conexiones del cliente en CSV integrado|completar|E: perfil integrado11 columnas implementado, distinto del CSV nativo y de la entrada de importación. Validación final en E5.|
|O-244|Exportar CSV de todos los clientes|implementar|E: unión explícita de clientes autorizados, hasta 500; permisos sobre todo el manifiesto. «Todos» no concede ámbitos ajenos.|
|O-275|Restaurar autosave válido al arrancar|adaptar|Protocolo SQL: recarga/selección vuelve a leer estado confirmado; no se repone un autosave local sobre PostgreSQL.|
|O-276|Autoguardar cambios del proyecto|adaptar|Comandos con commit/revisión/recibo; la persistencia no depende de exportar un archivo. Fallo/respuesta perdida se consulta por UUID.|
|O-278|Mostrar fallo de autosave|adaptar|Avisos de escritura/journal e incertidumbre; H ofrece recuperación autorizada y referencias, sin afirmar un commit no recibido.|
|O-279|Exportar respaldo desde alerta de autosave|adaptar|G/H y exports P03: inventario confirmado permitido; sin botón rawStorage literal ni respaldo de borradores.|
|O-280|Detectar cambios sin exportar|adaptar|Avisos beforeunload en borradores/solicitudes según flujo; no hay obligación de exportar para que SQL esté guardado. No equiparar filtros locales con escritura pendiente.|
|O-285|Reparar formato de autosave al iniciar|no_copiar_literalmente|H: diagnóstico fijo, relectura y exports SQL; no reparar inventario local como autoridad.|
|O-286|Recuperar copia local si autosave inválido|no_copiar_literalmente|G/H: copia SQL autorizada y canales nativos operativos; no elección automática de copia local.|
|O-287|Detectar orden ambiguo de backups|no_copiar_literalmente|Recibos/revisiones/hashes y manifiestos explícitos; no ordenar strings rawStorage para restaurar.|
|O-288|Arrancar modo seguro con todos los datos inválidos|no_copiar_literalmente|Fallback render con recuperación independiente; no prometer arranque ante bundle/DB irrecuperables.|
|O-289|Pausar autosave ante almacenamiento ilegible|no_copiar_literalmente|Fallo de journal bloquea el nuevo POST; no otro autosave maestro local.|
|O-290|Pausar autosave si falla cuarentena|no_copiar_literalmente|No existe cuarentena raw equivalente; se conserva la referencia y se bloquea el envío inseguro, sin borrar datos ajenos.|
|O-291|Enumerar episodios de cuarentena|no_copiar_literalmente|Recibos propios de operaciones/snapshots consultables; no enumeración global de storage ni episodios inventados.|
|O-292|Descargar episodio completo de cuarentena|no_copiar_literalmente|H: archivo SQL autorizado o referencias cerradas explícitamente no restaurables; no bundle de strings arbitrarios.|
|O-293|Descargar autosave crudo de episodio|no_copiar_literalmente|No hay autosave raw de autoridad; export nativo confirmado cuando los permisos lo permiten.|
|O-294|Eliminar episodio de cuarentena|no_copiar_literalmente|No borrado de namespaces ajenos; cierre local comparado sólo de la referencia propia aplicable. Retirar snapshot es metadata, no cuarentena.|
|O-295|Exportar proyecto visible en recuperación|adaptar|H: se relee cliente/revisión y exporta SQL actual confirmado; no se serializa ciegamente el árbol visible averiado.|
|O-296|Descargar rescate crudo desde recuperación|adaptar|H: copia autorizada o refs-only; no cookies/tokens/cuerpos/storage raw. Se declara qué es restaurable.|
|O-297|Reintentar lectura de almacenamiento|adaptar|Reconsulta acotada de referencias propias y relectura autorizada; no reparación/quarantena ni POST automático.|
|O-298|Mostrar pantalla de recuperación de render|adaptar|Boundary externo de ServerApp con fallback propio; captura render, no handler global de errores asíncronos.|
|O-299|Descargar rescate completo tras excepción|adaptar|H: copia global de **inventario SQL** con cuatro capacidades; no backup completo de servidor/cuentas/MFA/originales/borradores.|
|O-300|Descargar sólo autosave tras excepción|adaptar|H: JSON confirmado del cliente elegido o refs-only claramente identificado; no autosave local oculto.|
|O-301|Reintentar render tras excepción|adaptar|Retry remonta el árbol con clave nueva, mantiene IDB y no repite comandos.|
|O-302|Consultar detalles de excepción|adaptar|Sólo código/diagnóstico constante; no mostrar/exportar mensaje, pila o información React del Error.|

Snapshots, replace y originales completan el método de las familias JSON/recuperación, pero no se convierten en otras filas RC10 ni añaden puntos por cada botón/helper. Las equivalencias `adaptar`/`no_copiar_literalmente` describen una implementación delimitada que debe revisarse; no significan aceptación de Wascar ni dan por resuelta la decisión global130.

## Referencias de implementación y evidencia pendiente

- JSON existente-cliente: `InventoryClientImport.cs`, `InventoryClientImportEndpoints.cs`, `OpenApiInventoryClientImport.cs`, `InventoryClientImport.jsx`, `inventory-client-import.ts`; reutilizan `InventoryImportSource`/P01/P04.
- CSV import: `InventoryCsvImport.cs`, `InventoryCsvImportEndpoints.cs`, `InventoryStore`/`InventoryConnections`, `InventoryCsvImport.jsx`, `inventory-csv-import.ts`; el efecto canónico conserva la infraestructura Undo/Redo.
- CSV integrado: `InventoryRc9CsvExport.cs`, endpoints/OpenAPI y `InventoryRc9CsvExport.jsx`/adaptador/diario propio; CSV nativo permanece en `InventoryReports`/`InventoryReadViews`.
- Snapshots: `InventorySnapshots.cs`, endpoints en `InventoryClientImportEndpoints.cs`, `InventorySnapshots.jsx`, `inventory-snapshots.ts`.
- Consulta y foco: `InventoryReadViews.cs`, `InventoryReadViews.jsx`, `inventory-read-views.ts`, integración `onNavigate` de `InventoryPanel.jsx` y `irPortFace` adoptado.
- Rescate: `ServerRecoveryBoundary.jsx`, `server-recovery.ts`, `server-recovery-words.ts`, wrapper de `ServerApp.jsx`; `InventoryToolsBoundary.jsx` y journal P05 para sus herramientas. Reutiliza exports P03 y administración de datos.
- Investigación: [E5/INVESTIGACION.md](../evidence/s1-20261201/p05-126-131/INVESTIGACION.md), el plan P05 y los dos documentos CSV enlazados. Stack existente .NET10/Npgsql directo/PG17/React, sin una dependencia o migración nueva por este manual.

Pendiente del coordinador: completar E5/RESULTADOS.md con comandos, entorno, hashes y resultados realmente ejecutados; separar GUI vanilla de composiciones con fallos sintéticos; registrar la revisión independiente; conciliar QA/manual y candidata final; y obtener la respuesta de Wascar a130 antes de acreditar el cierre completo de 129/131. Este archivo no altera ledger, métricas ni estados de aceptación.

## Adenda de integración · 02.12.2026

El texto anterior conserva el momento en que se redactó el contrato, antes de terminar la evidencia. El coordinador ya registró los resultados en [E5/RESULTADOS.md](../evidence/s1-20261201/p05-126-131/RESULTADOS.md):96/96focos nuevos,177/177regresión y142/142Node, sin omitidas; fases de navegador válidas en tres laboratorios nuevos con la misma candidata. No hubo una única corrida predeterminada completa verde: los intentos fallidos y las correcciones de sus guiones permanecen documentados. La recuperación de render fue una composición sintética explícita.

El [dictamen independiente](../evidence/s1-20261201/p05-126-131/review/DICTAMEN.md) es favorable para la tanda y las definiciones126–128. El estado conciliado es126–128done,129/131in_progress y130pending por la decisión expresa de Wascar que falta; no ha cambiado ningún contrato o límite de este manual. La aceptación final del usuario y la instalación/adopción de esta candidata permanecen pendientes.

Ruta completa de la fuente transformada de referencia citada al inicio: `development/frontend/rc9-reference/RackClick-v0.9.0-rc9-Adoptada-2026-09-28/evidence/integrated-source.jsx`. Las menciones iniciales a «evidencia pendiente del coordinador» quedan superadas sólo en lo acreditado por ese informe; no resuelven130.


## Adenda: alcance global resuelto - 02.12.2026

Wascar eligió implementar ahora la restauración global poblada. La consulta130 y los estados pendientes129/131 anteriores son historia, superados por el [nuevo manual](P05-RESTAURACION-GLOBAL-Y-POR-CLIENTE.md) y [la evidencia](../evidence/s1-20261202/p05-global-129-131/RESULTADOS.md). La restauración por cliente se conserva; no se amplían los permisos del técnico.
