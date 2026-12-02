# P03 · exportación actual y original exacto · pasos 114–119

01.12.2026. Ejecución solicitada por Wascar sobre el contrato servidor, S-34/S-35/S-37 y los seis checkpoints P-03. Reutilizar P01/P02 y las exportaciones actuales; conservar D, todas las VM y el laboratorio manual P01/Demo50. Sin commits, push, instalación, cambio de dependencias, migraciones o limpieza.

## Diseño y decisiones de implementación

Cliente actual: ya existe `RackClickInventory-v1/v2`, snapshot SQL autorizado, ocho colecciones, UUID estables, 4 MiB/100000 filas, recibo/auditoría y consulta propios. Copia global: ya existe `RackClickInventoryBackup-v1/v2`, 32 MiB/500 clientes/100000 filas, sólo inventario, sin cuentas/MFA. Original exacto: ya existe la procedencia persistida y descarga autorizada P01/P02. No se reconstruyen estos subsistemas ni se vuelven a acreditar sus pruebas históricas como nuevas.

Falta el rack actual. Decisión rutinaria del coordinador: **rack y componente conectado**, explícito antes de generar y en el archivo. Recortar conexiones externas perdería cables; exportar todo el cliente siempre ignoraría la selección. Se parte de los dispositivos del rack elegido y se cierra transitivamente por conexiones físicas y montajes padre/hijos. Se incluyen todos los puertos/grupos de los dispositivos seleccionados, las conexiones incidentes (con ambos extremos), racks de pertenencia y antecesores de sala/edificio/sitio. No se añaden equipos desconectados de otros racks ni se infieren conexiones desde nombres, `gn`, radios o metadatos desconocidos. Un componente muy conectado puede abarcar todo el cliente; el aviso y los conteos lo declaran. El rack vacío sigue siendo exportable con su jerarquía.

Identidad exportable = UUID servidor, sin regeneración ni mapeo por nombre. Los ID legacy y extensiones ya presentes permanecen datos dentro de `properties`. Un import posterior en clientes nuevos usa el mapeo persistido P01 y UUID nuevos; no equivale a preservar identidad entre instalaciones ni cierra el merge/round-trip completo P04.

## Contrato nuevo por rack

- `POST /api/v1/customers/{id}/racks/{rackId}/exports/inventory-json`, cuerpo cerrado `{formatVersion:1,scope:"rack"}`; headers actor, CSRF, If-Match de revisión del cliente e Idempotency-Key, Origin vigente.
- `GET /api/v1/customers/{id}/racks/{rackId}/exports/inventory-json/operations/{requestId}`: sólo recibo propio y permisos actuales `inventory.read` + `reports.export` sobre cliente; no requiere que el rack histórico siga existiendo para leer un recibo previamente confirmado.
- Recibo `InventoryRackJsonExportResult`: `kind:"inventoryRackExport", customerId, rackId, revision, requestId, operationId, archive`. Estado: `state:"committed"|"notRecorded",customerId,rackId,requestId,operation`. `notRecorded` no prueba cancelación. Replay devuelve el archivo histórico exacto, no un snapshot nuevo. Las rutas genéricas de operaciones no pueden extraer este artefacto.
- `archive` usa los mismos campos que `InventoryJsonArchive`: `format:"RackClickInventoryRack-v1"|"RackClickInventoryRack-v2",scope:"rack",filename:"rackclick-rack-{rackId}-r{revision}.json",contentType:"application/json; charset=utf-8",encoding:"utf-8",rowCount,byteLength,sha256,contentBase64`.
- Documento UTF-8 sin BOM: `{formatVersion:1|2,kind:"RackClickInventoryRack",scope:"rack",customerId,rackId,revision,closure:"connectedComponentV1",inventory:{sites,buildings,rooms,racks,devices,portGroups,ports,connections}}`; v2 añade `features:["internalTopologyV1"]` como cliente actual. Campos presentes y valores del inventario se copian literalmente desde el snapshot, no desde el archivo importado o localStorage.
- Máximo de salida: 4 MiB y100000 filas, sin truncar. El análisis del snapshot fuente se acota a32 MiB/100000 filas; excederlo falla cerrado. Datos incompletos/identidad o relación inconsistente no producen una descarga aparentemente correcta.
- P01 reconoce el formato nativo de rack y lo envuelve en su importación normal de clientes nuevos; valida `rackId` presente, alcance/closure/perfil cerrado y los datos físicos con el validador existente. No fusiona en un cliente existente. P02 puede inspeccionarlo como fuente nativa. No nueva SQL ni dependencia.

Cliente y rack utilizan generación, consulta, validación de hash/longitud/perfil y descarga como pasos distintos. El original importado sigue el botón **Descargar original exacto** y su UUID de etapa; no se asocia a un cliente sólo porque sus nombres coincidan. El rótulo de consulta de exportación se ajusta para no sugerir que descarga el original de importación.

La referencia de exportación pendiente/confirmada en GUI se recupera mediante un diario acotado, sin bytes, nombres, credenciales, CSRF o inventario: origen + House + actor + cliente + alcance/rack + revisión + UUID de solicitud. Se confirma la persistencia del diario antes del POST. Tras recarga sólo se consulta GET; ningún POST automático. Cambio de actor/sesión/permisos descarta respuestas tardías y obliga a revalidar antes de descargar. Una respuesta incierta mantiene la intención consultable; no se afirma cancelación ni éxito de descarga a partir del commit.

## Archivos y responsabilidades

- Backend: nuevos `InventoryRackJsonExport.cs`, `InventoryRackJsonExportEndpoints.cs`, `OpenApiInventoryRackJsonExport.cs`; modificaciones focales a `InventoryJsonExportEndpoints.cs`, `OpenApiInventoryJsonExport.cs`, `InventoryImportSource.cs` y la lista cerrada de artefactos de `PostgresStore.cs`. Reutilizar helpers de snapshot, revisión y autorización; pruebas puras nuevas `InventoryRackJsonExportTests.cs`.
- Frontend: nuevos `InventoryRackJsonExport.jsx`, `inventory-rack-json-export.ts`, vocabulario propio y diario de referencias de exportación; cambios focales a `InventoryPanel.jsx`, componente/adapter/palabras de cliente y lista de formatos `admin-inventory-import.ts`. Pruebas Node propias. Sin rediseñar GUI/CSS, seguridad, catálogo o MFA.
- QA: nueva clase HTTP P03 y guion GUI/PG17 separado, sin modificar pruebas/harness compartidos o producto. Ensayo original guardado → importación → edición real → actual distinto → original exacto → reinicio host → recibos/descarga persistentes. Cobertura de autorización/revocación/bypass/replay/locks/rollback y límites.
- Coordinador: baseline y construcción privada completa desde worktree existente; una regresión pertinente al estabilizar. Conserva binlogs y diagnósticos bajo `.local`. Cierre documental y ledger sólo después de revisión distinta.

## Secuencia y pruebas

- [x] 114 / P-03.01: contrastar el contrato cliente/rack/backup, revisión y UUID; registrar formatos, fronteras y límites. No reabrir decisiones MFA.
- [x] 115 / P-03.02: negativos antes de implementar rack; cierre por conexiones/montajes y snapshot autorizado. Casos: rack vacío, sala, cross-rack, cadena, montaje, duplicados/relaciones inconsistentes y componente separado excluido.
- [x] 116 / P-03.03: reutilizar original P01 y demostrar bytes/hash sin cambios tras edición y exportaciones actuales, con permisos vigentes.
- [x] 117 / P-03.04: actor/ámbito/CSRF/Origin/revisión, recibo/auditoría, concurrencia, consulta/replay y recuperación GUI sin POST automático ni filtración por rutas genéricas.
- [x] 118 / P-03.05: longitud/hash/nombre seguro/descarga, exceso sin restos, fallo de auditoría, revocación tras espera y reinicio; GUI real EN/DE/ES sobre PG17 de laboratorio nuevo.
- [x] 119 / P-03.06: revisión independiente de candidata completa y evidencia, manual/QA/continuidad/changelog. Aceptación final de Wascar separada; paso90 aplazado intacto.

## Investigación antes de implementar

Mapa de sólo lectura del agente `p03_export_map`: código/recibos de cliente, copia global, P01/P02 y exportación histórica del02.11.2026, sin nuevas ejecuciones atribuidas. El registro histórico acredita cliente, no rack ni cierre entero de P03. Se adapta código propio con Npgsql directo y System.Text.Json ya fijados; sin bibliotecas o código externo nuevos.

Fuentes primarias consultadas: [bloqueos PostgreSQL17](https://www.postgresql.org/docs/17/explicit-locking.html), [consistencia con bloqueos explícitos](https://www.postgresql.org/docs/17/applevel-consistency.html), [SerializeToUtf8Bytes](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonserializer.serializetoutf8bytes?view=net-10.0). Se conserva ReadCommitted con bloqueo compartido de revisión del cliente antes de Snapshot y autorización actual al final; no se presupone que una secuencia SQL sin ese bloqueo sea un snapshot coherente. Investigación proporcional, sin instalar versiones o exigir una nueva biblioteca.

## Resultado final técnico

32/32 pruebas nuevas,97/97 de regresión pertinente,54/54Node propios del revisor, flujo cliente actual y GUI Edge/PG17 PASS. Siete transferencias porGUID en seis rutas, cuatro recibos y dos originales exactos después de reiniciarASP.NET. [Resultados](../evidence/s1-20261201/p03-114-119/RESULTADOS.md) y [dictamen independiente favorable](../evidence/s1-20261201/p03-114-119/review/DICTAMEN.md). Candidata51-P03-02 no instalada; D,VM,laboratorio manualP01/Demo50 y paso90 conservados. Aceptación deWascar pendiente.
