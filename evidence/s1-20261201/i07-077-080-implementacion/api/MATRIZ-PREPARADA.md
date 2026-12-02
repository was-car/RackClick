# I07 · matriz API y ejecuciones por candidata

Archivo asignado único: `R/development/server/tests/test_i07_topology_api.py`. AST de Python3.12 y CLI `--help` válidos.51-01 bloqueada en bootstrap;51-02 ejecutó14focos con12PASS/2FAIL;51-03 repitió sólo los2afectados y ambosPASS. **Regresión final51-04:14PASS/0fallos/0errores.** Los intentos y fuentes exactas se conservan por separado; no se atribuye una regresión14a03.

| Caso CLI | Cobertura escrita | Ejecución actual |
|---|---|---|
| data-minimal | Dose2RJ45,2cables, persistencia tipada, ruta bidireccional conIDs y tipos de salto exactos | Rojo50; PASS51-02/04 |
| data-idc-catalog | Panduit24pares sellados, resolución servidor, DoseRJ45/IDC,3cables+2pasos, rechazo409 del cableRJ45/IDC | FAIL51-02; PASSfocal51-03 y final04 |
| ac-directed | PDU1:2 con3cables, ATS2alternativas dirigidas, servicio/suministro no verificados | PASS51-02/04 |
| invalid-atomic | JSON cerrado/versiones/IDs/referencias/terminal compartido/clave reservada/reorder | PASS51-02/04 |
| ac-invalid | Selección, cantidades, roles, tiposDC/datos y repetición inválidos | PASS51-02/04 |
| authorization | Lectura/edición, scopes, origen ajeno, revocación y If-Match | PASS51-02/04 |
| lifecycle-duplicate | Retipo/reducción rechazan sin efectos; retirada explícita; copia remapeaUUID de nodos/puertos | PASS51-02/04 |
| replay-persistence | Replay con recibo/filas exactos, conflicto, otra cuenta y reinicio propioASP.NET | PASS51-02/04 |
| compensation | Preview/impacto/ACK y Undo/Redo nativos conservan mapa y cable | PASS51-02/04 |
| legacy-reserved | Archivo1/schema48 válido como control; clave reservada añadida debe422 | Rojo50; PASS51-02/04 |
| archive-roundtrip | Exportglobal/percliente1→2 confeature; restoreHTTP enhousevacío deotraDB yUUID/mapas exactos; usuarios destino intactos | PASS51-02/04 |
| continuity-controls | Óptica sin mapa, hardwareactivo no puente, ciclo documentado permitido y trazado acotado/puro | PASS51-02/04 |
| duplicate-compensation | Rackgenérico2puertos+mapa, UUID de copia remapeados, original íntegro, Undo/Redo del journal de duplicación | PASS51-02/04 |
| catalog-compensation | Adopción24pares sellados del catálogo mediante actualización tipada y Undo/Redo nativos, metadatos/puertos originales exactos | FAIL51-02; PASSfocal51-03 y final04 |

Formato de ruta fijado por el coordinador: cada path contiene `status,portIds,hops`; hops con `kind,id,fromPortId,toPortId,deviceId,fromRoute,toRoute`. AC añade `energization:not_verified,activeFeed:not_determined`. Entrada manual del nodo es la declaración pasiva explícita del genérico, sin marcador nuevo enproperties. Exportpercliente mantiene request1/scopecustomer y selecciona automáticamente el formato del resultado. Estos detalles proceden del coordinador, no de endpoints inventados por el test.

Reutilización aislada: `InventoryPostgres`, `MatrixLab`, `configure`, `pg_support` y `EvidenceResult`. `candidate_inputs` exige manifestSHAexterno y todos sus archivos exactos antes/después, candidata50o51 dentro deR.local; cada output y laboratorio deben ser nuevos. Los asserts negativos comparan snapshot/revisión y tablas nativas de inventario, diario, operaciones y auditoría. Rawlogs/credenciales sólo privados.

Fuentes consultadas: AGENTS, BRIEFING, continuidad y documentos de inicio/fundamento/contrato general/mapa/aceptación/README/equipo; decisión y contratoI07; propuesta/ejemplosI07; contratos y fuentes de soporteI06. Símbolos de apoyo: `InventoryPostgres.setUp/command/snapshot/hierarchy/device/connect/desired_groups/add_user`, `MatrixLab.create_database/grant_runtime/environment`, `configure`, `Lab.bootstrap/start_server/close`, `Client.login/request`, `EvidenceResult`. Para transportar se consultaron `PreviewInventoryData`, `ExecuteInventoryData`, `ParseInventoryData`, `ValidateInventoryDataCustomer`, `BuildInventoryJson`, `ValidateInventoryJsonRequest`; reglas externas existentes `RequireConnectorPair`. No se editó ninguno.

Límites de esta QA: no matrizSQLdirecta51 independiente, concurrencia realI07, propagación ainstaladores/lectores, pg_dump/restore nativo, GUI, informes, traducciones, HTTPS/MFAinstalado, VM/D/QAmanual ni adopción. Los dos rojos y suspins se registran por separado y no se convierten en verificaciones de la fuente ampliada. No modificaciones del producto o dependencias, instalaciones, builds, commits/push por este agente. I07peso0; índice43,50/100 sin incremento.

Ampliación autorizada antes de51-01:14focos, fuente ejecutada `91d608461e352f3296ca49e6132a695d6d0b0ca6937ca9f0be4f8771a4aa8483`. Corregida sólo una expectativa de fixture antes de correr: conexiones comparadas porUUID porque Snapshot ordena porUUID, no pororden de creación. Las fuentes y resultados congelados de ambos rojos permanecen intactos.

Después del fallo de preparación, el runner conserva bootstrapstdout/stderr privados, cuenta fixtures verificados y detiene la suite si un setUp falla. Añadidos negativos para `device.reorder` con campo tipado ajeno al comando y asserts del formato real en audit de backup/restore. Evidencia estática previa en51-01-static-before.json: guard tipado después del return de reorder; metadata global con formato1 fijo. Son hallazgosP2estáticos, **sin reproducciónHTTP de esos dos defectos en51-01**, porque su bootstrap impide alcanzarlos. Su comportamiento corregido sí se verificó porHTTP real en51-02. No se convierte una comprobación textual de fuente en prueba funcional.
