# P02 · previsualización íntegra de fuentes incompatibles · pasos 108–113

01.12.2026. Manual de la candidata técnica `candidate51-p02-02`, esquema51, con [dictamen independiente favorable para108–113](../evidence/s1-20261201/p02-108-113/review/DICTAMEN.md). Las pruebas focales, regresión y GUI finales tienen recibos; se identifican abajo. La candidata01 conserva valor diagnóstico; no es una entrega. No declara disponible P02 en el laboratorio manual P01/Demo50 ni en una instalación de Wascar. [Plan](PLAN-P02-PASOS-108-113.md), [investigación](../evidence/s1-20261201/p02-108-113/INVESTIGACION.md) y [resultados y límites](../evidence/s1-20261201/p02-108-113/RESULTADOS.md).

## Alcance y acceso

Administración → **Datos y copias de inventario** → **Importar en clientes nuevos** incorpora **Inspeccionar fuente** después de guardar un original. Permite revisar objetos, conexiones, referencias y el archivo original aunque la fuente sea incompatible. Cada aparición conserva su posición y literal; una identidad repetida no hace desaparecer las demás apariciones. La inspección es de sólo lectura y no cambia inventario, revisión o auditoría.

Se mantienen las cinco capacidades globales de P01: `systemhaus.manage`, `security.manage`, `customer.create`, `inventory.edit` y `reports.export`, con sesión vigente. Un permiso limitado a cliente no satisface este requisito. El servidor relee el stage del mismo actor y Systemhaus y verifica su hash; ocultar el panel no sustituye esa autorización. Cambiar de cuenta no transfiere el original ni permite resolver la intención de otro actor.

P02 reutiliza el guardado exacto, clasificación, mapeo, plan inmutable, commit atómico, consulta y cancelación de [P01](P01-IMPORTACION-NORMAL-101-107.md). Sólo se crean clientes nuevos mediante un plan compatible confirmado. Los datos incompatibles quedan pendientes: el operador corrige el origen y guarda una etapa nueva. La etapa anterior se conserva. La proyección de inspección nunca se convierte en inventario ni elige automáticamente un cable.

## Uso del operador

1. Inicia sesión con la cuenta autorizada. En **Importar en clientes nuevos**, selecciona el archivo y pulsa **Guardar original y comprobar formato**. Comprueba longitud, SHA-256 y códigos bloqueantes del recibo. Un original guardado no confirma una importación de inventario.
2. Despliega **Inspeccionar fuente**. Pulsa **Todos los registros** para ver las apariciones reconocidas, incluidas filas `null`, escalares, objetos repetidos e IDs duplicados. Cada ficha indica aparición, ámbito, ruta, colección y tipo de valor JSON. **JSON original del registro** y **Apariciones de campos de identidad** muestran literales, no valores reconstruidos.
3. Pulsa **Todas las conexiones**. Revisa todos los campos de extremo presentes: RC9 `fp`/`tp`; nativo `fromPortId`/`toPortId`. Incluso los campos repetidos conservan su ordinal. El inspector no selecciona el primer propietario o el primer cable cuando hay ambigüedad.
4. En un extremo o en **Grupos de referencias**, compara **Propietarios de puerto** y **Usos en conexiones**. Los grupos incluyen referencias sin propietario, con uno o con varios, y usos únicos o múltiples. **Ver todos los propietarios de puerto** abre todos los registros de puerto coincidentes; **Ver todos los usos en conexiones** abre todos los enlaces que utilizan la referencia. Recorre sus páginas. **Quitar filtro de referencia** vuelve al listado completo de esa vista.
5. Usa **Página anterior**, **Página siguiente** o **Desplazamiento (desde cero)** → **Ir al desplazamiento**. Los listados estructurados de la GUI usan25 elementos por página. El intervalo y total pertenecen a la vista o filtro actual; los tres recuentos generales se muestran por separado. Una página vacía no significa que se hayan descartado apariciones del original.
6. Pulsa **Ver texto / bytes originales completos**. Si todos los bytes son UTF-8 válido, se muestra el texto literal por páginas, incluido un BOM inicial cuando existe. Si la codificación es inválida, se muestran los bytes en hexadecimal con desplazamientos. Usa sus controles de página o descarga mediante **Descargar original exacto**. Esta descarga conserva los bytes y SHA-256 del archivo, aunque JSON sea inválido.
7. Ante un aviso de recorte, consulta el original. Si se alcanza el presupuesto estructurado, la proyección se anuncia incompleta; no la interpretes como un inventario íntegro o como autorización para importar parcialmente. Si JSON es inválido, revisa el código, línea y posición de byte desde cero; no se inventan registros para completar la pantalla.
8. Si hay incompatibilidades, conserva o descarga el original, revisa todos sus enlaces y corrige el archivo de origen expresamente. Tras resolver cualquier solicitud incierta, **Cerrar este flujo guardado** retira el checkpoint local resuelto; no borra el original del servidor. Selecciona la corrección y guarda otra etapa. La fuente incompatible anterior permanece consultable por su actor y UUID; el panel actual sólo muestra el flujo seleccionado, sin un catálogo nuevo de etapas históricas.
9. Para una fuente compatible, continúa las asignaciones y el plan de P01. Si cambia la revisión del Systemhaus, aparece **Cambió la revisión del Systemhaus…**, se desmarca y bloquea la confirmación. Usa **Editar asignaciones y crear otro plan**, revisa de nuevo todos los campos y solicita un plan nuevo. El servidor vuelve a validar revisión, actor y permisos antes del commit.

Si una operación queda incierta, conserva su UUID y usa **Consultar resultado original** o la cancelación explícita de P01. `committed` en la consulta de stage/preview confirma ese paso, no una importación de inventario. Sólo el recibo `inventoryImport` confirma el commit de inventario. Tras401/403, cambio de actor/sesión o fallo de integridad, no uses una respuesta antigua como prueba de acceso o de éxito.

## Rótulos e instrucciones EN / DE / ES

Los nombres y datos escritos por el usuario conservan sus caracteres e idioma. Los metadatos de resumen se acotan a160 caracteres por valor; el inspector y el original dan acceso al contenido completo. Los controles propios del selector de archivos pueden seguir el idioma del sistema.

| Acción | EN | DE | ES |
|---|---|---|---|
| Abrir visor | Inspect source | Quelle prüfen | Inspeccionar fuente |
| Registros | All records | Alle Datensätze | Todos los registros |
| Conexiones | All connections | Alle Verbindungen | Todas las conexiones |
| Referencias | Reference groups | Referenzgruppen | Grupos de referencias |
| Propietarios | Show every port owner | Alle Port-Eigentümer anzeigen | Ver todos los propietarios de puerto |
| Usos | Show every connection use | Alle Verbindungsverwendungen anzeigen | Ver todos los usos en conexiones |
| Original | View complete original text / bytes | Vollständigen Originaltext / Bytes anzeigen | Ver texto / bytes originales completos |

**EN — operator guide.** Save the exact original, open **Inspect source** and review every record, connection and reference group. Follow both owner and connection-use lists through every page. A duplicate ID never selects one owner automatically. Open the complete original text/bytes or download the exact file when a displayed literal is truncated or the projection is incomplete. Incompatible input stays pending: correct the source and upload a new stage. Valid JSON syntax does not mean a valid import. A changed Systemhaus revision withdraws confirmation and requires a new plan. This technical candidate has not been installed or accepted by Wascar.

**DE — Bedienhinweis.** Exaktes Original speichern, **Quelle prüfen** öffnen und alle Datensätze, Verbindungen und Referenzgruppen prüfen. Sowohl die Eigentümerliste als auch die Verbindungsverwendungen vollständig durchblättern. Eine doppelte ID wählt keinen Eigentümer automatisch aus. Bei gekürzten Werten oder unvollständiger Projektion den vollständigen Originaltext beziehungsweise die Originalbytes anzeigen oder die exakte Datei herunterladen. Inkompatible Daten bleiben ausstehend: Quelle korrigieren und einen neuen Stand hochladen. Gültige JSON-Syntax bedeutet keinen gültigen Import. Eine geänderte Systemhaus-Revision nimmt die Bestätigung zurück und verlangt einen neuen Plan. Diese technische Kandidatin wurde weder installiert noch von Wascar abgenommen.

## Contrato de lectura

`GET /api/v1/imports/{stageId}/inspection?view=records&offset=0&limit=25`

La query sólo admite una aparición de cada clave `view`, `offset`, `limit` y `reference`. `view` es `records`, `connections` u `occupations`; por defecto `records`. `offset` es un entero decimal no negativo representable por `Int32`; por defecto0. `limit` está entre1 y50; por defecto25. `reference` se omite, está vacía o es una clave SHA-256 de64 dígitos hexadecimales minúsculos. Filtra `records` a **todos** los propietarios de puerto y `connections` a **todos** sus usos. **`occupations` con `reference` no vacía se rechaza con422**; esa vista enumera los grupos, sin filtro. Claves desconocidas/repetidas o límites/valores incompatibles producen422 `request_invalid`.

La respuesta declara `kind:"inventoryImportInspection"`, `inspectionVersion:1`, `stageId`, `originalSha256`, `byteLength`, `normalization:"notApplied"`, `view`, `offset`, `limit`, `total`, `nextOffset`, `parse`, `recordsComplete`, `rawTextLimit:8192`, `counts:{records,connections,occupations}` e `items`. `nextOffset:null` indica el final de la vista. El adaptador valida formas, enteros, huellas, longitud y pertenencia a la etapa antes de mostrar la respuesta. El endpoint emite `Cache-Control:no-store` y `X-Content-Type-Options:nosniff`.

| Elemento | Campos y significado |
|---|---|
| Registro | `index` estable por aparición; `sourceKey`; `path`; `collection`; `valueKind` minúsculo; `rawJson`, `rawLength`, `rawTruncated`; `ids`. `index` y ordinales empiezan en0. |
| Identidad | `ids:[{field,ordinal,rawJson,rawLength,rawTruncated}]`. `id`, campos RC9 de relación y sufijos `Id` se conservan como literales; un valor no se impone sobre otro con el mismo campo. |
| Conexión | Campos de registro más `endpoints:[{field,ordinal,referenceKey,rawReference,referenceTruncated,uses,owners}]`. No añade campos de propietario inventados a la conexión. |
| Grupo de referencia | `referenceKey,sourceKey,rawReference,referenceTruncated,uses,owners`. `owners` cuenta apariciones de registros de puerto; repetir el mismo `id` en un único registro no duplica ese propietario. `uses` cuenta apariciones de campos de extremo. |
| Sintaxis | `parse:{validJson,code,lineNumber,bytePositionInLine}`. JSON inválido o UTF-8 inválido devuelve `import_inspection_json_invalid`, posiciones finitas desde0 y ninguna fila fabricada. JSON válido no afirma normalización válida. |

Las rutas contienen ordinales de propiedad (`/p<ordinal>:<nombre>`) y de array (`/i<índice>`), por lo que distinguen propiedades duplicadas. El recorrido reconoce `customers` y las ocho colecciones de su inventario nativo: `sites`, `buildings`, `rooms`, `racks`, `devices`, `portGroups`, `ports` y `connections`, junto con RC9 `racks`, `devs`, `ports`, `conns` y `crossConns`. Las extensiones no reconocidas siguen accesibles en el original; no se convierten en colecciones ficticias. En puertos nativos la pertenencia al grupo usa `groupId`, según el contrato de inventario; no se exige un campo `portGroupId` inventado para inspeccionar el literal.

Las referencias RC9 conservan mayúsculas y espacios y se agrupan en el ámbito del proyecto; su ubicación se conserva por rack. En nativo se usa la aparición del cliente; dos clientes con el mismo UUID no reúnen propietarios. GUID válidos nativos se comparan por su representación canónica; otras referencias siguen siendo opacas y conservan sus literales. La clave de referencia es diagnóstica, derivada del ámbito/tipo/representación/identidad: distingue cadenas decodificadas de literales que no se pueden decodificar. No es una clave SQL ni una decisión de reparación.

Los recibos nuevos con clientes nativos de UUID duplicado dan claves de fuente únicas y un código bloqueante `import_original_id_duplicate`, para poder inspeccionarlos. La recuperación de un recibo histórico con ese problema proyecta claves distintas de forma determinista y añade el bloqueo. No reescribe el recibo almacenado, envelope, original, hash o intención idempotente; tampoco autoriza importar esos clientes incompatibles.

## Límites, arquitectura y operación

El original admite1–33554432bytes (32MiB), como P01. Sus bytes exactos y el hash se preservan antes de cualquier plan; eso no garantiza que el contenido pueda normalizarse. El visor estructurado tiene un presupuesto de100000 registros. Al superarlo devuelve `recordsComplete:false` y `import_inspection_record_limit`, conservando el acceso al original completo. Los recuentos estructurados corresponden a la proyección recogida, no afirman contar todo el archivo cuando es incompleta.

Cada literal de registro/ID/referencia muestra como máximo8192 posiciones UTF-16 y señala el recorte. `rawLength` mide el literal en posiciones UTF-16, no bytes. El original de texto se pagina en hasta8192 posiciones UTF-16 sin partir un par de sustitución; el hexadecimal, en hasta2048bytes por página,16bytes por línea. El texto se obtiene por decodificación UTF-8 estricta con BOM conservado, sin `JSON.parse` ni serialización que colapse propiedades duplicadas. Para comparar bytes se utiliza siempre la descarga exacta y su hash, no una copia del texto visible.

`InventoryImportInspection.cs` obtiene los bytes mediante `ReadInventoryImportOriginal` y construye una proyección temporal por aparición con `JsonDocument.EnumerateObject` y `GetRawText`. No escribe filas ni materializa productos cartesianos entre todos los propietarios/usos. La GUI usa el escape normal de React para literales y metadatos; no inserta HTML del origen ni crea otro inventario/diario local. Cada lectura se liga a la etapa/huella, API, actor, sesión y capacidades vigentes; las respuestas tardías de un contexto anterior se descartan.

Persistencia y protocolos de mutación siguen siendo los de P01, con Npgsql parametrizado, recibos privados y originales en `operation`; auditoría sólo de metadatos de los pasos de mutación. La inspección es un GET sin una nueva escritura de auditoría. El esquema sigue siendo51; no necesita migración ni dependencia nueva. Desarrollo usa el SDK fijado10.0.401 y Node24.21.0; esos SDK no son requisitos nuevos del operador final.

No se ejecutan instalaciones, actualización de VM/D, servicios, TLS/MFA nativo, backup/restore integral o publicación como parte de este visor. El laboratorio manual P01/Demo50, sus cuentas, datos y resultados se conservan. P02 no se habilita allí por existir código o una compilación aislada. El paso90 aplazado y la aceptación final del producto siguen pendientes de Wascar.

## Evidencia y aceptación

La construcción completa `candidate51-p02-02` contiene79 archivos:61servidor y18frontend, esquema51. [BUILD.json](../evidence/s1-20261201/p02-108-113/BUILD.json) y [CANDIDATE.json](../evidence/s1-20261201/p02-108-113/CANDIDATE.json) fijan el contenido. SHA-256 del manifiesto: `8759547a33a0f60928c2ddc9b02cfccd75c7c7c51a51fe28d865bad78be31a6a`; DLLservidor: `f86406945808a5cf82ec38bf4b7e6de85fc2a73af4eb3a6de5795786d74ac664`; `app.js`: `053219318a194307eb061b687b819169a39c9774ccdb2150e5ace96fbaae53b4`. SQL001–051 y dependencias se conservan según el recibo. La candidata01 permanece separada como reproducción de defectos y no está instalada.

[QUALITY-FOCAL.json](../evidence/s1-20261201/p02-108-113/QUALITY-FOCAL.json) registra38/38 PASS:22 casos puros y16 HTTP sobre PostgreSQL17.11, ligados a la DLL/manifiesto02. Incluye fuentes incompatibles simultáneas, claves/IDs duplicados, recuperación histórica sin reescritura, paginación, límites, consulta cerrada, pertenencia/autoridad y revisión del plan tras una carga real. Es una selección focal, no toda la suiteQuality. [NODE.json](../evidence/s1-20261201/p02-108-113/NODE.json) registra la ejecución propia del revisor:54/54 PASS,14P02+24P01+16Data; las repetidas no se cuentan como nuevas. [SECUENCIA.json](../evidence/s1-20261201/p02-108-113/SECUENCIA.json) conserva rojos y fallos de fixture anteriores, sin ocultarlos ni convertirlos en resultados finales.

[REGRESION.json](../evidence/s1-20261201/p02-108-113/REGRESION.json) registra59/59 PASS finales del coordinador:30P01,18Datos y11Compensación;0 fallos/omitidos y mismo testDLL, servidor y manifiesto02. Se reutilizan las garantíasP01 pertinentes de revalidación, locks, rollback a mitad/auditoría, consulta/cancelación y original exacto. Es una regresión de capacidades existentes, sin nuevo crédito por repetirlas. Entradas intactas y laboratorio propio detenido según el recibo.

El [recibo GUI final](../evidence/s1-20261201/p02-108-113/gui/result.json), ejecutado por el agenteQA distinto del implementador, registra Windows11/Edge158/PostgreSQL17.11:35 registros,30 conexiones y58 grupos recorridos en todas sus páginas; filtros con2 propietarios y3 usos; extremos literales, originalUTF-8/BOM y hexadecimal completo, descarga exacta, EN/DE/ES y pruebaXSS. Guardó4 etapas y1 plan; una cargaDemo50 sólo en la base nueva del ensayo cambió la revisión y retiró la confirmación. API rechazó el plan obsoleto con412 en dos variantes; otra cuenta sin transferencia recibió403. Hubo0 commits de importación y0 auditorías de esos commits. Login, idioma, etapas, plan y cargaDemo50 fueron escrituras intencionadas del ensayo; no se afirma que toda la corrida fuese de sólo lectura. Laboratorio/servidores propios quedaron detenidos; el laboratorio manualP01/Demo50 se conserva aparte.

El agente documental inspeccionó las nueve capturas reales sintéticas. Estos encuadres muestran estados concretos, no todas las filas ni todas las transiciones:

![Visor EN, última página de conexiones y aviso de sintaxis sin normalización](../evidence/s1-20261201/p02-108-113/gui/p02-connections-en.png)

El mismo estado tiene rótulos [DE](../evidence/s1-20261201/p02-108-113/gui/p02-connections-de.png) y [ES](../evidence/s1-20261201/p02-108-113/gui/p02-connections-es.png).

![Filtro ES con total de dos propietarios y primera ficha visible](../evidence/s1-20261201/p02-108-113/gui/p02-two-owners-es.png)

El [filtro de tres usos](../evidence/s1-20261201/p02-108-113/gui/p02-three-cables-es.png) muestra su total y primera ficha. El recorrido completo de ambas listas se acredita en el recibo del ensayo, no en un solo encuadre.

![JSON y UTF-8 inválidos: diagnóstico y encabezado del visor hexadecimal](../evidence/s1-20261201/p02-108-113/gui/p02-original-hex-es.png)

La captura anterior muestra el título y el intervalo del visor; los bytes quedan bajo el borde del encuadre. [JSON inválido con textoUTF-8](../evidence/s1-20261201/p02-108-113/gui/p02-malformed-original-es.png) muestra posición de error y página final del original. El PNG llamado `p02-original-text-es.png` encuadra una lista de usos y no muestra el texto original; su nombre no se usa como prueba visual del contenido.

![Plan obsoleto ES: aviso, confirmación retirada y commit desactivado](../evidence/s1-20261201/p02-108-113/gui/p02-stale-plan-es.png)

Observación visualP3 diferida: se ve una barra horizontal de página a1440px con contenido largo. No hay medidasDOM, ensayo390px ni comparación con baseline para atribuir origen/regresión; no se anuncia responsive universal. [InformeGUI](../evidence/s1-20261201/p02-108-113/gui/RESULTADOS.md) separa las mediciones de los encuadres.

El [dictamen independiente](../evidence/s1-20261201/p02-108-113/review/DICTAMEN.md) es favorable para el cierre técnico108–113, sin bloqueantes abiertos en el alcance revisado. La consolidación del ledger/QA/continuidad/changelog corresponde al coordinador; este manual no atribuye aceptación aWascar. Las pruebasP01 se citan con su actor y alcance, sin nuevo crédito. [RESULTADOS.md](../evidence/s1-20261201/p02-108-113/RESULTADOS.md) recoge la atribución y los ensayos no ejecutados.

La conciliación del coordinador acredita sólo los seis checkpointsP02: índice anterior `2183/44=49,61/100` → `2243/44=50,98/100` del inventario de cierre restante, incremento `15/11`,135done/145pending y22resultados puntuados. [PROGRESO-GLOBAL.md](PROGRESO-GLOBAL.md) mantiene el criterio de esta métrica. No existe un porcentaje global nuevo del producto y ninguna captura, botón o repetición de prueba suma puntos por separado. Siguiente114/P-03.01; paso90 y aceptación/adopción deWascar siguen pendientes.
