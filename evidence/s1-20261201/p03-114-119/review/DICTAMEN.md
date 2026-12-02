# P03 · revisión independiente · pasos 114–119

01.12.2026. Revisor: agente `/root/p03_export_map`, distinto de los implementadores de backend/frontend, del ejecutor QA y del coordinador. **Dictamen técnico favorable para P03, pasos114–119, sobre candidata02; sin hallazgos bloqueantes abiertos en el alcance revisado.** Candidata, fuentes estabilizadas, selección Node propia, recibos focales32/regresión97, exportador cliente, GUI final03 y documentación final contrastados. No constituye aceptación de Wascar, adopción o autorización de instalación.

## Alcance y trabajo propio

Leídos P-03/S-34/S-35/S-37 del ledger, contrato servidor y `docs/PLAN-P03-PASOS-114-119.md`. Inspeccionadas las exportaciones actuales de cliente y backup global, el original de P01/P02 y sus pruebas/evidencias históricas. El mapa previo fue sólo lectura; no se ejecutaron esas pruebas durante el mapa ni se vuelven a acreditar como nuevas.

El revisor tiene una única zona de escritura: este dictamen. No modifica producto, pruebas compartidas, plan, ledger o documentación común. No compila ni publica candidatas, ejecuta PostgreSQL/HTTP/GUI, consulta credenciales o accede a D, VM o laboratorio manual P01/Demo50. Las ejecuciones ajenas que se reciban se atribuyen a sus actores. Ejecutó un foco Node propio rojo y, una vez estabilizado el frontend02, la selección final Node de54 casos.

## Contrato contrastado

- Exportación actual desde snapshot SQL autorizado, revisión del cliente bloqueada en modo compartido y autorización actual al final; una secuencia ReadCommitted sin ese bloqueo no se trata como snapshot coherente.
- Rack con `closure:"connectedComponentV1"`: partir de los dispositivos del rack elegido y cerrar por conexiones físicas y montajes padre/hijos; conservar todos los grupos/puertos, enlaces con ambos extremos, racks de pertenencia y antecesores. Un componente muy conectado puede abarcar el cliente completo. Un rack vacío sigue presente con su jerarquía.
- Identidad exportable igual al UUID servidor. IDs legacy y metadatos desconocidos permanecen datos. P01 vuelve a mapear identidades al importar en clientes nuevos; no se afirma merge o round-trip íntegro P04.
- Original persistido, byteidéntico y rotulado como función distinta. No se asigna un original a un cliente sólo por coincidencia de nombre ni se reconstruye desde el estado actual.
- Generación, consulta de recibo y descarga son hechos distintos. Recibo propio histórico continúa accesible con permisos actuales aunque el rack ya no exista; no se toma un snapshot nuevo para el replay.
- Diario GUI acotado a referencias opacas, persistencia confirmada antes del POST y recarga sólo GET. Sin bytes/nombres/tokens/CSRF/inventario en el diario. Cambio de contexto invalida respuestas tardías.

No se identifica un bloqueante del diseño fijado. Esto no sustituye la revisión de las fuentes ni su ejecución sobre candidata.

## Contraste de los seis criterios de cierre

| Criterio | Contraste y disposición técnica |
|---|---|
| 114 / P-03.01 | **Cubierto.** Plan/manual fijan los perfiles separados cliente/rack/backup y original, revisión fuente y UUID estable. Archivo nativo de rack con cierre declarado y consumo P01 en cliente nuevo; no identidad por nombre ni reconstrucción RC9. |
| 115 / P-03.02 | **Cubierto.** Fuente de snapshot bajo bloqueo compartido; cierre transitivo por cables/montajes, grupos/puertos completos y antecesores exactos.32 casos focales incluyen sala/cross-rack/cadena, montajes, rack vacío, referencias/duplicados y componente desconectado excluido; GUI final19filas y casos de rechazo sin artefactos parciales. No se afirma un modelo de circuitos eléctricos ni continuidad pasiva deducida. |
| 116 / P-03.03 | **Cubierto.** Original exacto P01/P02 reutilizado con autoridad actual; los ensayos HTTP/GUI muestran edición real, export actual distinto y original de igual SHA/bytes. Después del reinicio real de ASP.NET se conservan dos originales y cuatro recibos. |
| 117 / P-03.04 | **Cubierto.** Actor/cliente/rack exactos, sesión/capacidades después de esperar, CSRF/Origin/revisión, replay/consulta propios y guardas genéricas contrastados en fuente y recibos. Auditoría/recibo transaccionales con rollback forzado. Node propio y GUI acreditan diario opaco/CAS, fallo local antes dePOST, respuestas tardías rechazadas y recarga sóloGET. Rack borrado recuperable desde su referencia propia sin nueva generación. |
| 118 / P-03.05 | **Cubierto.** Bytes/hash/perfil/nombre/UTF-8 y límites sin truncar; defectosR1/R2/R3 cerrados;32 focales,97 de regresión, exportador cliente actual y GUI final03 con descargas completed y medición de archivo, EN/DE/ES, revocación y reinicio del host. No prueba TLS/servicio/reinicioWindows o QA personal. |
| 119 / P-03.06 | **Cubierto técnicamente.** Candidata completa, pines/recibos del mismo alcance, revisión distinta y manual/resultados contrastados. La consolidación posterior de ledger/QA/continuidad/changelog y manifiesto de evidencia corresponde al coordinador; no cambia este dictamen sobre la candidata. Aceptación final de Wascar separada. |

La lista inicial se comunicó como focos, sin contar hipótesis como defectos: no exigir existencia actual del rack antes de recuperar un recibo histórico; validar completamente el archivo persistido; no devolver artefactos por rutas de operaciones con otra autorización; no ocultar enlaces externos ni ampliar el rack silenciosamente; no enviar POST automático tras recarga o fallo de IDB. Sólo las reproducciones concretas de la tabla siguiente se trataron después como hallazgos.

## Hallazgos y reproducciones durante la revisión

| ID | Hallazgo y estado |
|---|---|
| R1 | **Media; cerrado técnicamente en02.** La primera `ImportNativeArchive` comprobaba rack raíz presente y literal de `closure`, pero no que el inventario fuese exactamente el componente y sus antecesores. Negativo con rack desconectado válido falla en01 y pasa en02. La corrección valida físicamente primero y compara el inventario completo con su cierre reconstruido; no cambia los metadatos ni normaliza sus literales. |
| R2 | **Media; cerrado técnicamente en02.** Reconstruir sólo el grafo no validaba todos los campos requeridos de las filas de un recibo persistido. Negativo quitando nombre/tamaño/propiedades del rack y recalculando el hash falla en01 y pasa en02. Además, `inventory:null` alcanzaba una desreferencia antes del validador; el coordinador reprodujo NullReferenceException. El segundo valor del bucle de prueba, una colección nula, no se alcanzó en ese rojo; sólo se acredita su cobertura verde. Ahora se delega en el perfil nativo completo antes de acceder a las colecciones, sin capturar globalmente esa excepción. Los modos pasan en las32 focales finales. |
| R3 | **Media; cerrado técnicamente en02.** En el adaptador rack inicial, `validateComponent` validaba conjuntos de dispositivos/racks pero omitía el cierre exacto de sala/edificio/sitio. Un recibo con rack vacío válido más un sitio no referenciado, y bytes/longitud/SHA/recuento correctos, fue aceptado en vez de `response_invalid`. La corrección contrasta los conjuntos exactos rooms→buildings→sites. Los tres negativos propios del implementador por profundidad pasan en la selección final ejecutada por este revisor. Es validación del perfil, no una demostración de fuga desde SQL. |

Foco propio R3: Node24.21.0 `--input-type=module -e` importó el adaptador de R, construyó un recibo sintético en memoria y primero validó el control de rack vacío. Después añadió un sitio válido que no es antecesor de ningún objeto del componente y recalculó todos los metadatos de integridad. Salida observada: `{"control":"PASS","extraUnreferencedSiteRejected":false,"expected":"response_invalid","secretsUsed":false,"dbUsed":false}`; exit1. No se alteró producto, no se usó DB y no se guardó un archivo de prueba. El warning heredado `MODULE_TYPELESS_PACKAGE_JSON` no fue la causa del fallo.

## Ejecución Node final propia

Desde el worktreeR completo, Node24.21.0:

```text
node --test --test-reporter=spec development/frontend/tests/inventory-rack-json-export.test.mjs development/frontend/tests/inventory-json-export.test.mjs development/frontend/tests/admin-inventory-import.test.mjs
```

**54/54 PASS**, exit0,0FAIL/0SKIP/0cancelled:24 nuevasP03,6 de exportación cliente y24P01 existentes. Una ejecución final del revisor, distinta de la del implementador; repetir una prueba histórica no la vuelve nueva. Comprobados antes/después los12 hashes siguientes, sin cambios durante la ejecución. SHA-256 de la concatenación capturada stdout+stderr: `219e6a3a1fcff6ffeaf94d86f84e6887277b0604ee8b5870858facd2bd4ae3ca`. Esa salida se capturó en memoria y no se guardó como archivo aparte; los contadores/comando quedan registrados aquí. No se usó DB ni navegador/VM.

| Fuente | SHA-256 |
|---|---|
| `development/frontend/src/InventoryJsonExport.jsx` | `4c400b1ea365a508c42323ff1b3c7eefc11b669d6fc29b18f14feb43e5973854` |
| `development/frontend/src/InventoryRackJsonExport.jsx` | `1b4e0a238725a6b786030dbaf73dd959243eff7f9445b0eb54405424f3c258df` |
| `development/frontend/src/InventoryPanel.jsx` | `d34bbad969e3cefa3fab57bf03d771633bd30c6315e78a863c5d23ee184d6158` |
| `development/frontend/src/inventory-json-export.ts` | `7f91feed50fb2f2b8ae5cd528d6887b713d6333db760af2de93a420bf821d3a4` |
| `development/frontend/src/inventory-rack-json-export.ts` | `cfd08716619f6871ab100915ba3bed242f5cd3c6ec4afbe20c41fa750f73b4b7` |
| `development/frontend/src/inventory-json-export-journal.ts` | `d7759e0d81f0524993fd4b8158897b4ca0b8a3a2802f943026802726cf825e99` |
| `development/frontend/src/inventory-json-export-words.ts` | `a2d55d4809512d3b8ed7e3a920f5b7311669d6ef6c3790c5d8c263098b01af7f` |
| `development/frontend/src/inventory-rack-json-export-words.ts` | `05b5b86a3d11bac0d841b3d4f9d3d3654af4c78abfbcc671e7289fe67bdff670` |
| `development/frontend/src/admin-inventory-import.ts` | `d5ed00291b2ae6ef36fa60bd4b0248a70e8f1b604867daf19f64733fb1a57657` |
| `development/frontend/tests/inventory-rack-json-export.test.mjs` | `41d0d2f791fffbde79ce02b0910b0cc27cd35dba549624a15b7ad5b962cade12` |
| `development/frontend/tests/inventory-json-export.test.mjs` | `ee45b1e63e1d8ae9f8041bdae98308a6fb91804bfc645733db864637e5309780` |
| `development/frontend/tests/admin-inventory-import.test.mjs` | `ef73d0d2dfbdd335684d0993737180e32c3b2ba81d3c31c02c00454e664dbce7` |

La ampliación decidida por el coordinador para referencias de rack borrado se revisó en fuente: wrapper montado aun sin rack actual, lista sólo por prefijo origen/House/actor/cliente con límite1000 y validación cerrada, selector manual que fija UUID de solicitud, y posterior consulta GET. El componente no genera una petición para un rack inexistente. Los casos Node de recarga/almacenamiento/CAS/actor y selección manual pasan; el recorrido real final03 también tiene recibo PASS, atribuido al agenteQA.

## Candidata y recibos contrastados

Contraste propio: **511/511 pines** coinciden entre el worktreeR y la copia de fuentes del build02; **79/79 miembros**, tamaños y hashes coinciden con `CANDIDATE.json`, sin entradas extras. Manifiesto02: `98622d91deb232255184b4b04c0f6c7561c119446bf283734c553628a08fd880`; DLL servidor `7988dbf5f5761cef3a7050bb17a7d81f79e46e6c6e8c47a6dcc850a1956c0362`; app.js `a15db10b797f5fd3a00dfe511a3c32c458859431ad3b4cfb9d23162999e0e47a`. Los72 archivos existentes seleccionados de SQL/proyectos/locks/toolchain de R conservan sus hashes de baseline. No se convierte esa comparación en una compilación del revisor.

También se contrastaron los21 archivos finales de [FUENTES.json](../FUENTES.json) contra ambos árboles:20 pares exactos y la diferencia previa declarada de `PostgresStore.cs`. Revertir en memoria únicamente el nuevo literal `inventoryRackExport` en cada árbol reproduce exactamente su hash de baseline propio; no se sobrescribió la diferencia previa. Estos contrastes no afirman que ROOT sea equivalente al árbol completo compilado.

| Recibo | Ejecutor y resultado | Contraste del revisor |
|---|---|---|
| [QUALITY-FOCAL.json](../QUALITY-FOCAL.json) | Coordinador:32/32 PASS,17 puros+15 HTTP,0FAIL/SKIP, PG17 nuevo; DI MFA sintética y runtime restringido donde el fixture lo declara. | Casos finales únicos, DLL/manifiesto02 y testDLL `77a249cff2e1f7d3fd69635d6a80b9563be6b7866e629987a7117f850204a3a0` exactos; inputs sin cambios y clúster propio detenido. R1/R2 y nulidad están presentes y PASS. No ejecución C#/PG personal ni suite Quality completa. |
| [REGRESION.json](../REGRESION.json) | Coordinador:97/97 PASS,0FAIL/SKIP:38P02+30P01+18Datos+11Compensación. | Misma testDLL y producto/manifiesto02 que las32 focales, inputs sin cambios y clúster propio detenido. Son97 casos existentes repetidos sobre02, no97 pruebas nuevas P03. |
| [PRIMERA-30.json](../PRIMERA-30.json), [REVISION-01-3.json](../REVISION-01-3.json) | Coordinador:01 produjo26PASS/4FAIL; segunda selección sobre01 dio2PASS/1FAIL, con nulidad aún fallando. | Los fallos de perfil/closure y nulidad se separan de los ajustes de fixture en revocación/sesión. No son resultados finales ni pruebas nuevas adicionales. |
| [RED-PURO.json](../RED-PURO.json), [RED-HTTP.json](../RED-HTTP.json), [RED-WAIT.json](../RED-WAIT.json) | Coordinador/QA según recibos:14 puros ausentes en referenciaP02;13 de14 HTTP fallaban y1 pasaba; foco de espera también fallaba en la referencia. | Fuente y nombres de los casos leídos; no se cuentan intentos repetidos como casos distintos ni se atribuye toda fase roja a defectos ya existentes. |
| [LEGACY-CLIENTE.json](../LEGACY-CLIENTE.json) | Coordinador:exportador cliente histórico ejecutado ahora sobre02/esquema51, PG17.11 PASS, sin GUI en esta ejecución. | Snapshot de ocho colecciones, hardware/montajes, seguridad excluida, replay/concurrencia, autorización/bypass, audit rollback, exceso de tamaño, cabeceras y recibo tras cambio/reinicio; laboratorio y servidores detenidos. Herramientas sólo reubicadas por wrapper privado, harness compartido sin editar. El primer intento directo falló en preflight sin clúster. |
| [gui/result.json](../gui/result.json), [resumen](../gui/RESULTADOS.md) | AgenteQA distinto del producto:GUI final03 PASS, Windows11/Edge158.0.4370.45/PG17.11 y runtime restringido. | Misma candidata02,11 pines del guion vigentes contrastados, fuentes/candidata sin cambios y servidores/laboratorio detenidos.19 filas del componente,2racks/3equipos/6puertos/2cables; original exacto, EN/DE/ES, recuperación sólo GET tras respuesta perdida/recarga, N histórico distinto del actualM, cliente y copia global actuales. Rack vacío exportado y borrado: referencia propia/descarga histórica exactas, nueva generación bloqueada. Lector sin controles y403. |

La GUI midió **siete transferencias con GUID distintos y evento completed, en seis rutas de descarga**, con longitud/hash/bytes medidos después de cada transferencia. No son siete nombres de archivo diferentes: el segundo N sobrescribe la misma ruta bajo la configuración CDP del ensayo. La leyenda «Descarga iniciada» no se usa como prueba de descarga completada. Después, el guionPython reinició realmente ASP.NET, comprobó PID distinto y recuperó cuatro recibos y dos originales exactos por HTTP; leídas las aserciones de esas operaciones en `test_p03_export_gui.py:199–213`. No es reinicio de Windows ni una ejecución de este revisor.

Inspección visual personal de `p03-old-receipt-after-write-es.png` y `p03-deleted-rack-historical-es.png`: la primera muestra19 filas/2racks/3equipos/2cables y revisión histórica1 frente a actual2; la segunda advierte rack ausente, muestra4filas/1rack/0equipos/0cables y revisión2 frente a3. En esta última el selector histórico queda fuera del encuadre; la selección se atribuye al guion/DOM, no al PNG. Las10 imágenes fueron inspeccionadas por el agenteQA según su recibo; no se atribuyen personalmente al revisor las otras ocho. Se observa una barra horizontal en la lateral con literal largo; sin medición responsive/390px o contraste de baseline que atribuya origen/regresión, observación menor diferida.

[GUI-INTENTOS.json](../GUI-INTENTOS.json) conserva dos intentos anteriores fallidos: selección de archivo antes de habilitarse el control, y oráculo que confundía transferencia nueva con ruta nueva para un nombre repetido. Se ajustaron los guiones/oráculo y se usó otro laboratorio; el producto y la candidata02 no cambiaron por esos fallos. Las sondas de descarga anteriores sin página cargada se excluyen como medición.

El censo externo A03 anterior no se reescribe ni se acredita de nuevo: la nueva acción `inventory.rack.json.export` se contrasta aquí por su auditoría y recibo, con metadatos y sin el archivo en la auditoría. La evidencia histórica conserva su alcance.

## Contraste documental final

Leídos el [manual P03](../../../../docs/P03-EXPORTACION-ACTUAL-Y-ORIGINAL-114-119.md), [RESULTADOS.md](../RESULTADOS.md), [INVESTIGACION.md](../INVESTIGACION.md) y [SECUENCIA.json](../SECUENCIA.json) finales. Los rótulos y pasos concuerdan con las fuentes EN/DE/ES revisadas; perfiles/límites, UUID, formas de recuperación, atribución de32/97/54/cliente/GUI, tres hallazgos con sus modos y fallos de fixture quedan diferenciados. Las afirmaciones de las capturas distinguen encuadre, DOM, eventos de descarga y bytes medidos.

Se pidió y comprobó una corrección únicamente documental: el paso4 del manual ya no presenta longitud/UUIDcliente/rack como campos renderizados de la GUI. Remite a los conteos/revisión/SHA visibles y separa el contraste de UUID/nombre/longitud en el archivo o recibo técnico. No se cambió producto ni se repitió build/suite por esta corrección de texto.

## Límites materiales y aceptación

El componente de un rack puede abarcar todo el cliente; el aviso lo declara. Fuente del rack32MiB/100000 filas y salida4MiB/100000 filas; no se afirma streaming o una garantía universal de memoria de la consulta SQL. Las referencias locales se limitan a1000 registros propios en un contexto de cliente, no son un catálogo global de servidor ni un backup. Los archivos actuales no contienen seguridad/MFA/Windows y no equivalen a copia operativa PostgreSQL.

D, VM y el laboratorio manual P01/Demo50 permanecen fuera del alcance. No se acredita instalación, servicio/TLS/MFA nativo, reboot de Windows, P04 completo, una nueva retención de artefactos, accesibilidad/responsive universal o aceptación/adopción de Wascar. El paso90 aplazado y la aceptación objetivo siguen pendientes. La observación visual menor se conserva como diferida. Este dictamen no modifica pesos o métrica ni asigna puntos por pruebas repetidas, botones o capturas.
