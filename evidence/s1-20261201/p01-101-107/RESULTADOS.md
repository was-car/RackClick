# P01 · resultados y atribución · 101–107

01.12.2026. Consolidación documental; candidata completa `candidate51-p01-02`, esquema51. **Alcance técnicoP01 revisado favorablemente, sin bloqueantes abiertos.** Se limita a los recibos contrastados; la conciliación de estados/crédito corresponde al coordinador. No declara adopción o aceptación de Wascar.

## Identidad de candidata y compilación recibida

| Elemento | Valor |
|---|---|
| Archivos | 79:61servidor+18frontend |
| Manifiesto SHA-256 | `2b9c00ebd4068e9e3ee0a52d78666f95ea4839966c6798f01fa884041eeea5cf` |
| DLL servidor | `e2ac336b9a02b4b2b01d7b58c586ef6b4b6ed8f8e0bb14906d006f9faed528c2` |
| app.js | `b02b312b47b936131dbe451ef7880117b4031676c9d88779426d55f0efb9253d` |
| CSS | `e6a3c8747c5ed9f3928a46cfa36c6c421b6676a8a1f963a4088ab316515bbbd4` |
| Entorno de build registrado | Release/SDK10.0.401/Node24.21.0 |
| Contrato conservado según recibo | SQL001–051 y dependencias sin cambios; bins/dist por defecto no usados/sobrescritos |

[BUILD.json](BUILD.json) registra frontend-build/server-restore/server-publish, cada uno con salida0 y huellas de logs/binlogs privados. [CANDIDATE.json](CANDIDATE.json) enumera los79archivos. Son ejecuciones del coordinador, **no builds nuevos del agente documental**. No se copian logs privados, binlogs, originales, credenciales o cabeceras a esta evidencia.

[FUENTES.json](FUENTES.json) fija16fuentes propias y su reflejo seleccionado en raíz. Conserva una diferencia anterior de `PostgresStore.cs` relativa a `inventoryData`, además de los cuatro kinds P01 añadidos; no se declara igualdad ni compilación del árbol concurrente completo. La candidata procede del worktree aislado.

`BUILD-01.json`/`CANDIDATE-01.json` se conservan históricos. La02 incorpora correcciones de hash en minúsculas, proyección NUL, fences stage/preview, asignación nativa1:1, presupuesto de identidades y contrato OpenAPI de cancelación. La conservación de BOM es cobertura positiva, no un fallo de producto BOM atribuido a01.

## Ejecuciones recibidas

| Foco | Resultado disponible | Atribución y alcance |
|---|---|---|
| P01 Quality | **30/30 PASS**, salida0 | [QUALITY-FOCAL.json](QUALITY-FOCAL.json):16puras+14HTTP nuevas. Fuentes/candidata fijadas, laboratorioPG17nuevo, DI MFA sintética; no suite Quality completa ni servicio/TLS. |
| Node seleccionado | **40/40 PASS**,0fallos/omitidas | [NODE.json](NODE.json):24nuevas+16históricas, Node24.21.0. El revisor repitió las mismas40; no son80pruebas distintas ni40nuevas. |
| GUI final06 | **PASS**, salida0 | [gui/result.json](gui/result.json) y [REVISION-GUI.md](gui/REVISION-GUI.md), ejecución distinta Windows11/Edge158.0.4370.45/PG17.11. ProyectoRC9 0.8 sintético, no archivo de Wascar. |
| GUI intentos01–05 | FAIL conservados | [attempts-sanitized.json](gui/attempts-sanitized.json):01–04 sincronización/expectativas de harness;05GUI PASS con comparador SQL fallido;06corrige el arnés y pasaGUI+SQL/API. No se suman ni se borran estos intentos. |
| Regresión seleccionada | **29casos legacy distintos PASS al final**,18nativos+11compensación | [REGRESION.json](REGRESION.json):primer intento18PASS/11FAILpor precondición de fixture; segundo11FAILpor falta deEXECUTE en `rc_comp_consent_lock` (42501); tercero11/11PASScon fixture completo51/owner/runtime y helperGRANToriginal. Ningún producto/binario/aserción cambió. No es una única ejecución29/29. |
| Revisión distinta del producto | **Dictamen técnico favorableP01**, sin bloqueantes abiertos | [review/DICTAMEN.md](review/DICTAMEN.md), agente distinto de implementadores. Comprobó500pines/79miembros y repitió40Node; leyó recibos PG/Edge, sin atribuirse esas ejecuciones. No certifica manuales posteriores ni adopción. |

Quality incluye originales exactos con BOM/espacios/NUL, clasificación, nativo v1/v2 y rack, grupos/identidades opacas, homónimos, cobertura de asignaciones, SQL literal, incompatibilidades/ocupación, guardas de cabeceras/cinco capacidades globales, replay/consulta/cancelaciones de las tres fases, revocación/sesión después de locks y rollback por fallo de inserción/auditoría. Son las afirmaciones del recibo y sus casos nominales; no una ejecución documental adicional.

El comando Node registrado es `node --test development/frontend/tests/admin-inventory-import.test.mjs development/frontend/tests/admin-inventory-data.test.mjs`. La regresión usa la misma DLL de pruebas SHA-256 `03af1cf0bba517608144fdb1d6610d64a053c59af4b888da7f830cda65da034c` y candidata02 en los tres intentos. Sólo se adaptó el harness privado para suministrar el fixture y su permiso de función originales. No se descubrieron pruebas bajo el nombre histórico `InventoryJsonExportTests`: no se atribuye una suite de exportaciónJSON separada.

Las nuevas acciones de auditoría `inventory.import.stage`, `inventory.import.preview`, `inventory.import.commit` e `inventory.import.cancel` conservan metadatos internos seguros. Su contexto público continúa `notRecorded` bajo A03: no se amplían sus21formas ni se modifica el censo histórico por añadir estas acciones. La consulta específica de importación conserva su propio contrato de recibo seguro.

El recibo GUI final06 registra10clientes/10sitios/10edificios/10salas/10racks/20equipos/20grupos/40puertos/10conexiones. Las140identidades y20extremos se compararon con SQL/API; se verificaron campos nativos, metadatos y pertenencia. Descarga de31033bytes BOM exacta, stage interceptado antes de servidor→`notRecorded`→cancelación confirmada→reenvío tardío409; commit interceptado después deHTTP200→sin falso recibo→recarga→GET con mismoUUID y **0POST nuevos**. Otra sesión lee los diez clientes; una cuenta sin transferencia no ve panel y recibe403. Configuración de seguridad y nombreHouse iguales; logins/preferencias de idioma propios sí tienen escrituras esperadas. Laboratorio/servidores propios cerrados, candidata/fuentes iguales según recibo.

## Comprobación de los siete criterios

Esta tabla permite revisar el resultado; **no cambia estados del ledger**.

| Paso/criterio | Evidencia contrastada | Límite para el cierre |
|---|---|---|
| 101 / P-01.01:clasificación | `ImportFormat`/`InspectImportSource`, casos puros/HTTP de formatos | Ambigüedad proyecto/cliente0.8 explícita; formatos nativos/rack no recorridos en GUI final06. |
| 102 / P-01.02:plan/original | Stage durable+descarga exacta antescommit; claves/UUID y mapeo; casos de homónimos | Creación aditiva; no merge/reemplazo. Límites500clientes/100000filas/100000identidades. |
| 103 / P-01.03:API/guardas | Cabeceras/cinco capacidades globales; locks/revalidación; replay/cancelaciones/rollback | DI MFA/HTTP de laboratorio; no instalación/TLS/proveedor MFA real. |
| 104 / P-01.04:adaptación | Validador/inserción nativos reutilizados, conversiónC#, diagnósticos/grupos/extremos | SQL lab nunca entrada ejecutable; contenido incompatible bloquea. |
| 105 / P-01.05:GUI | Diario/intenciones, preview/confirmación/recarga; GUI06EN/DE/ES | Sólo proyecto0.8sintético por GUI; cuatro capturas no equivalen a suite de paridad completa. |
| 106 / P-01.06:E2E/fallos/revisión | Quality14HTTP, GUI independiente10clientes/140identidades; regresión29distintas final y dictamen favorable | No se convierte esta tabla en aceptación manual ni paridadRC9 completa. |
| 107 / P-01.07:criterio/evidencia | Manual/nota de investigación/matriz presente; revisionesGUI y técnica del producto registradas | Conciliación del coordinador; aceptación manual sólo por su actor autorizado. |

## Hallazgos con gravedad

- **P3, visual, no bloqueante:** nombre sintético largo con SVG literal provoca scroll horizontal en navegación izquierda. La capturaES y revisiónGUI confirman que el contenido permanece texto escapado. No hay baseline de la misma entrada para atribuir una regresión nueva deP01; no se modificó la GUI para ocultarlo.
- **Fallos de fixture resueltos, sin gravedad de producto atribuida:** los11casos `CompensationControl` fallaron en dos preparaciones incompletas antes de su11/11PASSfinal. Se conservan precondición/falta deEXECUTE42501, adaptación exclusiva del harness y binarios/aserciones iguales; no constituyen22defectos funcionales ni22pruebas distintas nuevas.
- **Hallazgos del borrador cerrados en candidata02:** el dictamen registraR1/Alta(NULjsonb),R2/Alta(salida durable stage/preview),R3/Alta(aplanamiento nativo),R4/Media(presupuesto identidades),R5/Media(respuesta OpenAPI cancelación). Su disposición final está contrastada en la fuente congelada y los recibos; además confirma el hash en minúsculas corregido por el coordinador. No quedan bloqueantes abiertos en el alcance revisado.
- No se reprodujo P0/P1/P2 de producto en la revisiónGUI acotada. El dictamen técnico es sobreP01; no certifica el producto completo, P02/P03completos o la aceptación final.

## Trabajo documental propio y pruebas no ejecutadas

El agente documental comprobó el estadoGit antes de crear archivos; el árbol contenía cambios concurrentes y se respetaron. Leyó plan, criterioP-01, fuentes/recibos y los cuatro PNG mediante inspección de imagen. Creó únicamente [manual](../../../docs/P01-IMPORTACION-NORMAL-101-107.md), [INVESTIGACION.md](INVESTIGACION.md) y este documento. Archivos/símbolos consultados se detallan en la investigación.

No ejecutó nuevas pruebas.NET/Node/PostgreSQL/HTTP/navegador, builds, instalaciones, servicios, VM/D, QA de Wascar, reboot o proveedor MFA nativo. No modificó producto, SQL, dependencias, ledger, notas personales, catálogoQA, continuidad/changelog ni manifiestos ajenos. El coordinador integra los registros compartidos y sella la evidencia después de su revisión.

Verificación documental propia mediante script de sólo lectura enviado a `C:/Python312/python.exe -B -`: **PASS**,3archivos UTF-8 sin NUL/fences de código desequilibrados,30enlaces locales existentes, siete criterios101–107 presentes y conteos de los recibos Quality/Node/regresión/GUI concordantes. Se inspeccionaron además las cuatro imágenes reales con `view_image`. Este control no equivale a pruebas funcionales nuevas ni sustituye el sello final del coordinador.

Métrica base leída: **48,25/100 del cierre restante**,122done/158pending, sin porcentaje global nuevo. Este encargo documental no acredita puntos. Paso90, aceptación finalA04 y adopción permanecen pendientes. No hay commit, publicación, despliegue o instalación.
