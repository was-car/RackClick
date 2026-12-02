# P01 · importación normal de inventario · pasos 101–107

01.12.2026. Manual de la candidata técnica `candidate51-p01-02`, esquema 51, con [dictamen independiente favorable del producto](../evidence/s1-20261201/p01-101-107/review/DICTAMEN.md). Describe el código del worktree aislado y los recibos identificados abajo. No declara disponible esta función en una instalación anterior, ni aceptación de Wascar. La conciliación del ledger corresponde al coordinador.

## Alcance y disponibilidad

Administración → Datos de inventario → **Importar en clientes nuevos** permite guardar el archivo original, declarar destinos, revisar un plan inmutable y confirmar su importación. Crea clientes nuevos con UUID nuevos; conserva separados los clientes existentes. No busca equivalencias por nombre, fusiona clientes, reemplaza inventario ni importa cuentas, permisos, sesiones, MFA, preferencias o el nombre del Systemhaus. Tampoco instala plantillas comerciales a partir de propiedades RC9.

Se requieren simultáneamente estas cinco capacidades **globales**, con sesión vigente: `systemhaus.manage`, `security.manage`, `customer.create`, `inventory.edit` y `reports.export`. Un permiso restringido a cliente no satisface este contrato. El servidor aplica la misma autoridad a stage, preview, commit, consulta, cancelación y descarga; el panel oculto no constituye el control de acceso. El ensayo GUI usó una cuenta administradora sintética y otra sin transferencia; la matriz HTTP cubre las cinco capacidades y sus ámbitos.

La candidata contiene **79 archivos: 61 servidor y 18 frontend**. Manifiesto SHA-256 `2b9c00ebd4068e9e3ee0a52d78666f95ea4839966c6798f01fa884041eeea5cf`. [BUILD.json](../evidence/s1-20261201/p01-101-107/BUILD.json) y [CANDIDATE.json](../evidence/s1-20261201/p01-101-107/CANDIDATE.json) fijan compilaciones y contenido. SQL001–051 y dependencias permanecen sin cambios según esos recibos. Se compiló desde el worktree aislado: [FUENTES.json](../evidence/s1-20261201/p01-101-107/FUENTES.json) identifica la selección reflejada en la raíz y una diferencia previa conservada en `PostgresStore.cs`; no se declara compilado/verificado todo el árbol concurrente. No está instalada ni adoptada; D, VM y QA de Wascar no se usaron en estos ensayos.

## Uso del operador

1. Inicia sesión con la cuenta autorizada y abre el panel. Resuelve primero otras modificaciones administrativas pendientes. Selecciona el JSON de inventario o RC9; comprueba bytes y SHA-256. El selector lee bytes, sin convertir el archivo ni ejecutar su contenido.
2. Pulsa **Guardar original y comprobar formato**. El recibo de stage confirma el original durable, su `stageId`, formato y diagnósticos; todavía no crea inventario. **Descargar original exacto** ya está disponible antes del commit. Si hay diagnósticos bloqueantes, conserva o descarga el original y corrige el origen fuera de este flujo; no hay un botón que fuerce el commit.
3. En RC9, confirma o modifica cada grupo de cliente y cada asignación de rack. Completa cliente, sitio, edificio, sala y nombre del rack. Las claves agrupan; los nombres sólo son etiquetas. Para dos clientes homónimos, añade un grupo independiente y asigna los racks a su clave. Elimina grupos sin asignaciones. Los nombres de ubicación RC9 son sugerencias editables; no determinan autorización.
4. En archivos nativos, escribe expresamente el nombre de cada cliente nuevo. Cada cliente origen mantiene su jerarquía y recibe su propio destino; no se pueden reunir varios clientes nativos en una clave. La GUI no habilita cambiar esas asignaciones ni añadir grupos para nativos.
5. Pulsa **Crear plan de importación inmutable**. Comprueba los UUID de clientes nuevos, orígenes, nueve recuentos, SHA-256 del original, SHA-256 del plan, revisión y **Mapeo de identidades**. Cada unidad debe estar asignada una sola vez. **Editar asignaciones y crear otro plan** vuelve a la propuesta obtenida del stage; revisa de nuevo todos los campos, pues las ediciones previas no se guardan en el diario local. Cada nuevo plan tiene UUID y destinos nuevos.
6. Marca **Confirmo crear estos clientes nuevos e importar el plan completo de forma atómica.** y pulsa **Importar plan en clientes nuevos**. Espera el **Recibo confirmado de commit del servidor**. La aplicación solicita después la recarga del inventario. Comprueba un cliente y su sitio → edificio → sala → rack → equipo → puerto/conexión. Guardar un original o un plan no confirma una importación.
7. Conserva los UUID de solicitud/operación y huellas del recibo para el contraste autorizado. **Cerrar este flujo guardado**, disponible tras stage/preview resueltos, retira el checkpoint del navegador; no elimina el original ni el plan del servidor y no cancela un commit.

### Resultado incierto, recarga y cancelación

El diario IndexedDB `RackClick.InventoryImport.v1` se separa por origen, House y actor. Antes de enviar cada mutación conserva únicamente intención, UUID, revisión y huellas, con tamaño/campos acotados. No guarda archivo, nombres, mapeo completo, cookies, tokens o autoridad. Si no puede escribirlo, no envía otra solicitud.

Ante corte, respuesta perdida o recarga, conserva la solicitud original y usa **Consultar resultado original**. Se consulta el mismo UUID, sin reenvío automático de stage, preview o commit. `notRecorded` significa que no consta un resultado: no demuestra rollback, cancelación ni ausencia de una solicitud todavía en vuelo. Mantiene el bloqueo de las demás modificaciones administrativas.

Para abandonar una solicitud sin confirmar, marca la confirmación de cancelación y pulsa **Cancelar solicitud original**. Usa el UUID, revisión e intención originales del paso. El servidor registra un fence durable si todavía no existe resultado; una llegada tardía de esa misma intención no puede ejecutarse. Si ya había terminado stage, preview o commit, devuelve su recibo original. La cancelación no deshace datos confirmados. Un UUID reutilizado con otra intención se rechaza con409.

Si cambia actor/sesión, se retiran los datos visibles; para resolver la intención anterior vuelve con la misma cuenta y House. Tras401/403, conflicto409/412 o fallo de validación de recibo/descarga, no presupongas éxito. Consulta el resultado original antes de iniciar otro flujo. No borres manualmente el diario para eludir una incertidumbre.

### Controles EN / DE / ES

Los datos escritos por el usuario conservan su idioma y sus caracteres. Los rótulos propios del selector de archivos pueden seguir el idioma del navegador/sistema.

| Acción | EN | DE | ES |
|---|---|---|---|
| Panel | Import into new customers | In neue Kunden importieren | Importar en clientes nuevos |
| Stage | Save original and inspect format | Original speichern und Format prüfen | Guardar original y comprobar formato |
| Preview | Create immutable import plan | Unveränderlichen Importplan erstellen | Crear plan de importación inmutable |
| Commit | Import plan into new customers | Plan in neue Kunden importieren | Importar plan en clientes nuevos |
| Original | Download exact original | Exaktes Original herunterladen | Descargar original exacto |
| Consulta | Check original result | Ursprüngliches Ergebnis prüfen | Consultar resultado original |
| Cancelación | Cancel original request | Ursprünglichen Auftrag abbrechen | Cancelar solicitud original |

**EN — operator guide.** Save the exact original, inspect blocking diagnostics, assign every source once and verify new customer UUIDs, counts and identity mapping. Confirm the full plan before importing. If the result is uncertain, check the original request or explicitly request its cancellation; do not start a replacement request. Existing customers remain separate. The original can be downloaded before commit. This technical candidate has not been installed or accepted by Wascar.

**DE — Bedienhinweis.** Exaktes Original speichern, blockierende Diagnosen prüfen, jede Quelle einmal zuordnen und neue Kunden-UUIDs, Zahlen sowie Identitätszuordnung kontrollieren. Vollständigen Plan vor dem Import bestätigen. Bei unklarem Ergebnis den ursprünglichen Auftrag prüfen oder ausdrücklich dessen Abbruch anfragen; keinen Ersatzauftrag starten. Bestehende Kunden bleiben getrennt. Das Original kann vor dem Commit heruntergeladen werden. Diese technische Kandidatin wurde weder installiert noch von Wascar abgenommen.

## Formatos, conversión y límites

| Origen | Clasificación | Tratamiento |
|---|---|---|
| Proyecto o exportación de cliente RC9 `version:"0.8"` | `rc9-project-0.8` | Comparten forma y carecen de discriminador de alcance. No se infiere proyecto completo/cliente por el nombre del archivo. Cada `rc9rack:<índice>` exige una asignación explícita. |
| Rack RC9 `version:"0.8-rack"` | `rc9-rack-0.8-rack` | Una unidad de rack; el operador proporciona la jerarquía ausente. |
| Rack heredado sin `version`, con `devs` | `rc9-rack-legacy` | Misma exigencia de destino explícito; no es un proyecto multicliente implícito. |
| `RackClickInventoryBackup`, `formatVersion`1/2 | `RackClickInventoryBackup-v1/v2` | Validador nativo cerrado, esquema48/51 respectivamente; cada cliente origen se remapea a uno nuevo. |
| `RackClickInventory`, `formatVersion`1/2 | `RackClickInventory-v1/v2` | Sólo `scope:"customer"`, `customerId` válido e inventario compatible; nombre nuevo explícito. v2 exige `features:["internalTopologyV1"]`. |
| Versión/tipo/contenido incompatibles | Diagnóstico bloqueante; puede conservarse formato reconocido | El stage autorizado guarda el original dentro de sus límites, pero no permite preview/commit. SQL de laboratorio nunca se ejecuta como entrada. |

Se acepta BOM **UTF-8 al principio** para analizar JSON. BOM, espacios, orden y bytes del archivo se conservan exactamente en staging y en la descarga. El SHA-256 del original se calcula sobre todos esos bytes. Un diagnóstico con NUL puede proyectarlo como U+FFFD para compatibilidad con JSONB; esa proyección no altera el original.

Los límites son32MiB para el original, envoltura HTTP grande de45MiB en stage/preview, hasta500clientes y100000filas de inventario. Además, el mapeo admite como máximo **100000entradas de identidad**; los alias del cliente nativo y nodos de topología también consumen ese presupuesto. Superarlo bloquea el plan con `import_mapping_too_large`; consulta/cancela su intención pendiente y divide el origen en grupos completos que preserven sus relaciones. No se ensayó en GUI un archivo del tamaño máximo.

En RC9, `id` se trata como identificador opaco: no se recorta ni cambia de mayúsculas. Se conservan campos modelados y propiedades desconocidas dentro de las validaciones/límite de propiedades de8192bytes. Sitio/edificio/sala pueden compartir ruta dentro de la misma clave de cliente nueva. Los grupos de puertos se resuelven por `groupId` explícito o familia física derivada, junto con tipo/nombre/prefijo compatibles; `gn` sólo numera dentro del grupo. `groups`/`portGroups` a nivel de equipo no reconocidos, duplicados/ambigüedades, tipos incompatibles, referencias colgantes, propietarios erróneos, puertos ocupados y cables entre clientes diferentes bloquean la conversión; no se eliminan cables para hacerla pasar.

Los tipos RC9 admitidos son `rj45`, `rj45_poe`, `sfp`, `sfp28`, `qsfp`, `mgmt`, `console`, `power`, `usb_a`, `usb_c`. Si faltan campos, los defaults declarados son estado `free`, cara `auto`, rol eléctrico `unspecified` y patch `none`; PoE ausente en `rj45_poe` sigue la regla RC9. Se validan presupuesto PoE, pertenencia y extremos. No se inventan bocas, radios, circuitos o hardware comercial para completar una fuente incompatible.

En nativo se remapean referencias tipadas entre las nueve colecciones, montaje padre y nodos/puertos de topología interna v2. La identidad de cada nodo es local a su equipo original. Las propiedades desconocidas permanecen literales: una cadena que parezca UUID dentro de una propiedad no tipada no se reescribe arbitrariamente.

## Contrato técnico y persistencia

| Operación | Petición principal | Garantía/resultado |
|---|---|---|
| `POST /api/v1/imports/stage` | `{contentBase64}` | UUID propio de solicitud = `stageId`. Guarda bytes exactos y devuelve formato, fuentes y códigos bloqueantes, sin insertar inventario. |
| `POST /api/v1/imports/{stageId}/preview` | `{mapping:{customers:[{key,name}],assignments:[…]}}` | Otro UUID de solicitud = `planId`; destinos y mapeo inmutables, catálogo validado, sin insertar inventario. |
| `POST /api/v1/imports/{planId}/commit` | `{planSha256,originalSha256,confirmation:"IMPORT NEW CUSTOMERS"}` | Tercer UUID de solicitud; inserción de inventario, auditoría, recibo y revisión House+1 en una transacción. |
| `GET /api/v1/imports/operations/{requestId}` | Mismo UUID original del paso | `committed`, `cancelled` o `notRecorded`; sólo recibo seguro del actor/House. `committed` de stage/preview confirma ese paso, no importación de inventario. |
| `POST /api/v1/imports/operations/{requestId}/cancel` | Intención original del paso | Fence de la misma intención o recuperación de recibo ya existente; no undo. |
| `GET /api/v1/imports/{stageId}/original` | Stage propio, autoridad vigente | Attachment `application/octet-stream`, `nosniff`, bytes exactos con longitud/SHA contrastados también por el cliente. |

Las mutaciones requieren sesión/Origin/CSRF vigentes, `X-RackClick-Actor`, `If-Match` e `Idempotency-Key`. La cancelación exige que el UUID de cabecera coincida con el de la ruta. Se conserva la revisión original al consultar/repetir/cancelar la intención. `Stage`/`preview` no incrementan revisión; commit exige la revisión ligada al plan. Reutilizar el UUID con distinto cuerpo/intención produce409; revisión distinta produce412.

La cancelación de stage lleva `{step:"stage",originalSha256}`; preview, `{step:"preview",stageId,mappingSha256}`; commit, `{planId,planSha256,originalSha256}`. **`mappingSha256` es SHA-256 de los bytes UTF-8 del fragmento JSON exacto de `mapping`, incluido su orden de claves y representación**. El frontend toma un snapshot con `JSON.stringify`; el servidor usa `GetRawText()`. No debe sustituirse por ordenar/canonicalizar las claves para preview o su cancelación. `planSha256` es otra huella: liga el documento de plan con actor/House, revisión, original, archivo preparado y decisión mediante la función canónica interna. Las huellas del protocolo se expresan en hexadecimal minúsculo.

Los UUID de destino dependen del `planId`, tipo, `sourceKey` e identidad de origen en una representación JSON sin alias de concatenación. Repetir la misma intención recupera las mismas identidades; otro plan crea un espacio nuevo. No se utilizan nombres como identidad ni UUID globales compartidos entre importaciones independientes.

`operation` conserva envelopes privados `inventoryImportStage`, `inventoryImportPlan`, `inventoryImport`, `inventoryImportCancelled`, sin migración nueva. El primero contiene el original base64; el segundo, documento/archivo preparado. `ImportReceipt` devuelve sólo campos permitidos. `PostgresStore.RejectReportOperation` impide exponerlos por la recuperación genérica; el acceso correcto es la API de importación con las cinco capacidades. Auditoría contiene metadatos/huellas/conteos, sin base64 ni documento original. Los valores externos se insertan mediante parámetros Npgsql y las colecciones/identificadores SQL proceden de listas internas.

Las acciones de auditoría son `inventory.import.stage`, `inventory.import.preview`, `inventory.import.commit` e `inventory.import.cancel`. Conservan metadatos internos seguros; su contexto público permanece `notRecorded` bajo el perfil A03 existente. P01 no amplía las21formas públicas ni reescribe el censo histórico de acciones A03. El recibo específico de importación sigue siendo la vía para consultar su resultado.

Se bloquean solicitud y House dentro de la transacción; se verifican original, plan, archivo preparado, referencias y catálogo, y se revalida sesión/capacidades tras esperar locks y antes del commit. Si falla la inserción o la auditoría, se revierte ese commit completo, conservando el original y el plan previamente confirmados. El recibo sólo se presenta después de confirmar la transacción. Los fences y recibos de operación no tienen una purga automática nueva: se mantiene el contrato A04 de conservación mínima30d, sin prometer antireplay tras pérdida de testigos o restauración a un estado anterior. Una copia de inventario no equivale a backup integral de estos testigos.

## Evidencia y límites de aceptación

[RESULTADOS.md](../evidence/s1-20261201/p01-101-107/RESULTADOS.md) separa las ejecuciones del coordinador, revisión GUI y comprobación documental. [QUALITY-FOCAL.json](../evidence/s1-20261201/p01-101-107/QUALITY-FOCAL.json) registra30nuevos casos PASS:16puros+14HTTP, no toda la suite Quality. [NODE.json](../evidence/s1-20261201/p01-101-107/NODE.json) registra40PASS:24nuevas+16existentes, repetidas por revisor sin doble cómputo. [REGRESION.json](../evidence/s1-20261201/p01-101-107/REGRESION.json) confirma29casos legacy distintos al final:18nativos y11decompensación; conserva dos intentos con fixture incompleto antes del11/11final, sin cambios de producto/aserciones. No se descubrieron pruebas bajo el nombre histórico `InventoryJsonExportTests`; no se atribuye esa suite. El recibo [GUI final06](../evidence/s1-20261201/p01-101-107/gui/result.json) registra Windows11/Edge158/PostgreSQL17.11, diez jerarquías/140identidades, original BOM exacto, respuesta de commit perdida recuperada sin otro POST, otra sesión y rechazo403. Los intentos01–05 permanecen atribuidos en [attempts-sanitized.json](../evidence/s1-20261201/p01-101-107/gui/attempts-sanitized.json).

Las cuatro capturas reales sintéticas fueron inspeccionadas por el agente documental; muestran estados concretos, no prueban por sí solas todas las transiciones ni constituyen puntos adicionales:

![Selección de archivo, EN](../evidence/s1-20261201/p01-101-107/gui/p01-file-en.png)

![Asignaciones con claves independientes, EN](../evidence/s1-20261201/p01-101-107/gui/p01-assignment-en.png)

![Plan inmutable con UUID nuevos, DE](../evidence/s1-20261201/p01-101-107/gui/p01-plan-de.png)

![Diez clientes importados y nombres literales, ES](../evidence/s1-20261201/p01-101-107/gui/p01-ten-clients-es.png)

El ensayo GUI sólo utiliza proyectoRC9 0.8 sintético; formatos nativos/rack, revocación y fallo a mitad corresponden a pruebas separadas. No se ejecutaron instalación/actualización nativa, servicio/HTTPS real, proveedor MFA nativo, reboot, VM/D, backup real de Wascar ni su recorrido manual. ObservaciónP3: el nombre sintético SVG largo produce desplazamiento horizontal en navegación; permanece escapado. No hay comparación de esa entrada con la candidata anterior para atribuir una regresión nueva.

Se conservan candidata01 y sus recibos históricos. Candidata02 incorpora las correcciones de minúsculas de hash, proyección NUL de diagnóstico, cancelaciones stage/preview, asignación nativa1:1, presupuesto total de identidades y contrato OpenAPI de cancelación. El BOM no se registra como un defecto corregido: su conservación/aceptación está cubierta por los casos y la descarga exacta.

El [dictamen independiente](../evidence/s1-20261201/p01-101-107/review/DICTAMEN.md) cubre el alcance técnico101–107 de la fuente/candidata congelada, sin hallazgos bloqueantes abiertos. Sus R1–R5 se contrastaron cerrados; el revisor repitió las mismas40Node y comprobó500pines/79miembros, sin ejecutar personalmente PG/Edge/C# ni certificar manuales posteriores. No acredita P02/P03completos, merge/reemplazo o aceptación final.

No se declara cierre por sumar capturas, botones o pruebas. La base anterior era48,25/100 del **cierre restante**, no un porcentaje global del producto; la conciliación posterior del coordinador debe vincular esta evidencia y el dictamen. Paso90, aceptación final A04 y adopción de Wascar permanecen pendientes.
