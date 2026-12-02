# Revisión independiente I07 · DB y límites de persistencia

01.12.2026. Revisor distinto de los implementadores DB/backend. Producto sólo lectura; autoría exclusiva de `review-db/*`. Alcance elegido por Wascar1+2, según decisión y contrato vigentes. No es aprobación funcional, instalación ni prueba PostgreSQL.

## Resultado y hallazgos

**P2 abierto: el campo tipado se ignora en device.reorder.** En `InventoryDevices.cs:35–46`, `Device` procesa y retorna `device.reorder` antes de la guardia de `internalTopology` de las líneas49–50. El contrato y la guardia añadida limitan el campo a `device.update`, pero esa rama lo acepta como dato desconocido.

Reproducción derivada del control de flujo, pendiente de ejecutar HTTP: obtener un rack y su conjunto completo de UUID de dispositivos; enviar comando `device.reorder` con `rackId`, todos los `deviceIds` válidos y `internalTopology:{version:1,nodes:[]}`, revisión actual y clave nueva. La rama ejecuta el reorder y devuelve éxito sin procesar ni rechazar el campo tipado. Esperado:422/internal_topology_command_required sin audit/revisión/operación nuevos. La guardia debe preceder la rama temprana. No he observado esa respuesta en una ejecución; la conclusión se deriva de la rama y el control estático propio20/21.

**P1 encontrado y corregido durante la revisión: firma del helper de archivo.** La primera lectura de `InventoryInternalTopologyTransport.cs:11–15` declaró retorno `JsonObject` y devolvió `Properties(ordinary)`, cuyo resultado es string. Informado inmediatamente al coordinador; relectura y control independiente confirman ahora retorno `string`. No atribuyo compilación exitosa: el coordinador ejecuta el build.

No encontré otro P1/P2 concluyente en el recorrido revisado. Esto no sustituye los ensayos de concurrencia, migración, rollback y restore indicados abajo.

## Fuentes fijadas

Se revisó R=`C:/RackClick_SVR/.local/github-installable-20261112/worktree`. El agente DB comunicó finalización del helper de presupuesto antes de esta comprobación final. Los cuatro archivos coinciden con sus hashes entregados:

| Archivo | SHA256 |
|---|---|
| `database/051-inventory-internal-topology.sql` | `7bd9ef0e8f83599ef7695be94e53ad69229ff0c15af269485db57ec540774905` |
| `SchemaMigrations.cs` | `d7a2778823af93d17f43d1723d2f227279a2a67a8965c1eacbf4195108dc0b87` |
| `CompensationSchemaAdministration.cs` | `b92553986823f366d29a140756fc403b35ebe0485af0e275fdb9e3e7f9bfa7ad` |
| `CompensationSchemaCommand.cs` | `e300bd98e2e8e6890971527e3819b5f7e868efbe8282ca613f07a2273cd83d83` |

El resultado estático registra además SHA256 de20fuentes y comprueba que no cambian durante esa ejecución. Los hashes identifican los archivos revisados; no demuestran comportamiento. Se reutilizó el estudio anterior de17puntos/fuentes de arquitectura y se releyeron las implementaciones afectadas.

## Recorrido revisado

- **Colisión/atomicidad:** SQL051:11–17 toma lock de tabla antes del preflight y rechaza cualquier presencia de la key, incluso null/mapa aparentemente válido. No contiene DELETE/UPDATE para limpiar legados. `SchemaMigrations.Apply` ejecuta SQL y receipt dentro de la transacción suministrada; el fallo debe revertir todo. No se añade tabla/columna ni perfil de journal. El lock SHARE ROW EXCLUSIVE bloquea escrituras concurrentes; el contraste con [PG17, locks de tabla](https://www.postgresql.org/docs/17/explicit-locking.html) apoya ese razonamiento, sin acreditar su ejecución.
- **Forma y ocupación:** `rc_internal_topology_valid`(SQL051:52) cierra keys/tipos/versiones, UUID canónicos/no vacíos,256nodos y512miembros totales. `port_ids` acumula todos los miembros y rechaza reutilización bilateral entre nodos. Lookup exige house/customer/device y grupo/tipo del puerto; no usa nombre/cara como identidad. La ocupación externa sigue en el UNIQUE de SQL002, independiente de esta pertenencia JSON.
- **Datos y fuente sellada:** matriz interna cerrada RJ45–RJ45/RJ45–IDC; manual de datos rechazado en hardware. Fuente catálogo exige definición sellada/revisión exacta, grupos por orden definido, cantidades/ordinales, claves físicas/metadatos y pareja declarada en hardware_passthrough. Un campo libre declaredPassthrough no se consulta como autoridad. `InventoryInternalTopology.cs`, `InternalTopologyProperties`, resuelve fromCatalog con `ReadHardwareDefinition`; la key se rechaza en patches ordinarios de `InventoryJson.Properties`.
- **AC:** source manual, selection unknown,1–8inputs/1–256outputs; type power y roles inlet/outlet exactos. El nodo almacena un conjunto, no Npares que reutilicen falsamente un input. `InventoryInternalTopologyTrace.ProjectTrace` agrega output→inputs al subir e input→outputs al bajar; no crea input→input ni selecciona una fuente. Conserva energization:not_verified/activeFeed:not_determined. Lectura estática, sin afirmar prueba ATS/PDU ejecutada.
- **Triggers/concurrencia:** `rc_internal_topology_lock_owner`(SQL051:180) cubre BEFORE I/U/D de los tres tipos y bloquea owners viejo/nuevo ordenados por UUID, incluso antes de existir un mapa. Rechaza mutaciones con mapa fuera de ReadCommitted. `rc_internal_topology_check_final`(:208) consulta fila viva final, no el OLD/NEW encolado; seis triggers incluyen tres constraints inicialmente diferidos. Un device eliminado con sus hijos no deja un mapa huérfano. El supuesto RC y el tratamiento RR son coherentes con [PG17, aislamiento](https://www.postgresql.org/docs/17/transaction-iso.html); no afirmo ausencia de deadlocks/serialización por esta lectura.
- **Cuotas:** `rc_internal_json_compact_size`(:24) cuenta tokens sin quitar espacios de literales, limita profundidad64 y satura65537. Presupuestos separados8192ordinarios/65536mapa. La representación JSONB puede normalizar números y escapes; los bordes Unicode/numéricos requieren prueba. No se amplía globalmente el presupuesto HTTP.
- **Hardware y journal:** SQL051:251 renombra wrapper50 y delega primero al50. Excepción nueva exige una única Udevice, sólo name/properties; fuera de notes/color/key todo exacto, perfil/revisión sellados, mapa válido y scope completo. `UpdateHardware` permite el campo tipado pero sigue restringiendo patches ordinarios a notes/color. Native capture49 y transición siguen transportando la fila device completa con properties;36frames/9tablas se conservan. SQL049/050 no fueron editados por esta revisión.
- **Lifecycle:** `DeleteInventory` captura properties del device en Before y elimina conexiones/puertos/grupos/aparato bajo la transacción existente; token de impacto vinculado a revisión. Retype/reducción inválidos son rechazados por el constraint final, sin retirar nodos ocultamente. `DuplicateRack` remapea después de crear todos los puertos y genera UUID nuevos de nodos mediante `RemapInternalTopologyForDuplicate`; no conserva terminales del original. Constraints diferidos permiten la inserción temporal previa al rebind; hay que probar su reducer/Undo/Redo real. Plantillas privadas: `PrivateDeviceTemplates.Capture` proyecta únicamente campos lógicos explícitos, no copia properties/mapa; shared usa esa definición validada.
- **Import/export/restore:** `ParseInventoryData` exige formato2/schema51/feature exacta para la key y rechaza esa key en legado o colecciones distintas de devices. `ValidateInternalTopologyArchive` comprueba referencias/tipos/fuente; inserción ordenada device→puertos termina con constraints diferidos. `ValidateRestoreAsync` incluye escaneo explícito de mapas vivos contra el mismo validador SQL y cuota ordinaria, necesario porque pg_restore puede crear triggers después de cargar DATA. El esquema se verifica1..51 antes de Apply/digests, sin upgrade silencioso desde50 al preparar runtime.
- **ACL:** funciones051 SECURITY INVOKER, ningún SECURITY DEFINER nuevo. `GrantRuntimeAsync` comprueba runtime sin propiedad/DDL/superuser/herencia y conserva permisos append-only de la evidencia; sólo el consent_lock existente retiene su autoridad específica. El validador restore verifica owner y ACL de ese definer. `ReadAuthorizedSnapshot` y Execute conservan autorización por cliente/sesión antes de entregar/commit. No se demuestra la ACL efectiva sin ejecutar el laboratorio runtime.

## Comprobación propia y límites

Comando ejecutado:

`C:/Python312/python.exe -B evidence/.../review-db/check_static.py --source R --output evidence/.../review-db/static-result-01.json`

Resultado: **20/21 comprobaciones estáticas**; observación única guardia posterior a reorder. Script y JSON conservados junto a este informe. Comprueba consistencia/orden/firmas/presencia de barreras; no interpreta PL/pgSQL ni ejecuta endpoints. Revisados directamente los símbolos anteriores, también `InventoryStore.Execute/ReadAuthorizedSnapshot`, `CompensationJournalTransition.ApplyAsync`, `rc_comp_journal_transition_profile`, `InventoryImpact.ImpactFor/EditPortGroups` e `InventoryInversePhysicalValidation`.

No hay llamada específica al nuevo mapa en el validador físico virtual previo; no identifiqué una transición legítima que eluda las anclas exactas y deje un target inválido, y el constraint final sigue siendo obligatorio. El coordinador debe contrastar preview/eligibility además del rechazo final, especialmente retype/reducción y restauración inversa de dispositivo/puertos. No lo clasifico como defecto demostrado.

**No ejecutado por el revisor:** build, pruebas CLR/API, PostgreSQL, migración/collisionrollback, SQL runtime, dos sesiones RC/RR, dump/restore, navegador o instalaciones. Root coordina esas ejecuciones; no presento sus logs como propios. Pendientes especialmente: preflight null y mapa válido con tablas/receipts exactos; reducción/borrado/retype atómicos; carrera map↔portdelete desde ambas sesiones; RR previo al mapa; Undo/Redo hardware y rack duplicado; restauración con triggers creados trasDATA; ACL real runtime y budgets Unicode/espacios/números. Sin cambios en producto, VM/D/QA, Git o commits por este agente.
