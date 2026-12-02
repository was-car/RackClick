# I06 · inversa focal del traslado de AP físico

01.12.2026. Revisión independiente del cambio funcional: este agente sólo añadió `development/server/tests/test_i06_hardware_move_compensation.py` al worktree coordinado. No modificó aplicación, SQL, otros tests, ledger ni entregas. Sin build, instalación, commit o publicación.

## Resultado medido

`run02-public.json`: **2/2 PASS**, cero fallos/errores, Windows11 y PostgreSQL17.11, esquema50. Candidata completa78archivos verificada antes/después mediante autoridad SHA256 externa del manifiesto `120919074a8b8591f16e3676d68838808bbc979183426edbcb9a3eff5fc1acb7`; DLL `e66b56d22ee7bec817474ca20a4951b8f3daf099972e63439ed47555737de3f2`. Frontend conservado `5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e`.

Un AP U7Outdoor sintético con perfil `selected-nb-bd9d2291941ee640`/`selected506l-20261101-v1`, un RJ45 real y un cable externo se mueve por HTTP a otra sala/edificio/sede, con ocupante previo para comprobar orden1. Preview2/journal/original y transporte `native-uuid-stream-v1`, lectura del impacto exacto de una fila y ACK nuevos preceden Undo/Redo. Nueve tablas nativas quedan exactamente iguales a cada estado esperado; perfil, grupos, puertos, UUID, extremos y atributos del cable se conservan. Se comprueban rutas de puertos/conexiones/búsqueda en origen, traslado, Undo, Redo y reinicio propio de ASP.NET. Preview/ACK no cambian proyecto ni tablas nativas. No se fabrican recibos ni se reutilizan logs para ejecutar acciones.

Nueve payloads estructurales (`name`, `properties`, `poeBudget`, `sizeU`, `rackId`, `mountParentId`, `mountSlotKey`, `profileKey`, `profileVersion`) reciben422 `hardware_operation_unsupported`; todas las filas de inventario, compensación, revisión, operación y auditoría permanecen exactas. En ambas bases nuevas se verifican flags restringidos, ausencia de propiedad/CREATE, SELECT/INSERT sin UPDATE/DELETE/TRUNCATE en21tablas de compensación y denegación real de CREATE TABLE usando la identidad runtime. Cada laboratorio se cierra; la candidata queda intacta y los servidores propios detenidos.

## Hallazgos y gravedad

- **Informativo, contrato histórico:** `compensation-journal-effect-v2.sql:80` rechaza el movimiento de hardware en49. No se atribuye soporte inverso previo a esa versión. La migración50 aditiva conserva el validador49 y añade una firma cerrada de traslado de hardware autónomo de sala.
- **Baja, arnés corregido:** `run01-public.json` conserva2casos con1fallo/1PASS. El test consultaba `rc_comp_journal_effect_valid` después del commit y esperabatrue. El wrapper50 termina con `rc_comp_journal_scope_valid`, que requiere `rc_comp_journal_live_valid` y el mismo `capture_xid`; esa consulta histórica era un esperado incorrecto. Se reemplazó únicamente por `rc_comp_journal_storage_valid` para verificar la fuente persistida; la elegibilidad actual se probó después con preview/ACK reales. El intento fallido no se presenta como fallo del producto ni como prueba completada de Undo/Redo.
- **Sin hallazgo de producto** en estos dos focos. El negativo de payload no sustituye los ensayos SQL de firmas estructurales/coherencia de la migración50, propiedad del revisor de DB.

## Archivos y símbolos consultados

- `AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, `docs/CONTINUIDAD-CODEX.md`, `docs/PROGRESO-GLOBAL.md`, `development/server/README.md`: continuidad, aislamiento y límites de aceptación.
- `docs/PLAN-I06-PASOS-072-076.md`, `docs/CONTRATO-GUARDAS-INVERSAS-I02.md`: conservación de sala/topología y guardas por filas completas.
- `test_i06_room_support.py::RoomSupport.test_i06_fixed_room_hardware_move_preserves_profile_ports_cables`: perfil existente y esperado físico.
- `test_compensation_v2_gui.py::grant_compensation_runtime`, `test_i03_faces_gui.py::configure`, `test_i03_group_role_matrix.py::MatrixLab.create_database/grant_runtime/environment`, `pg_support.py::Lab/Client`: arnés existente, herramientas instaladas del ROOT y archivos privados redirigidos a una salida nueva del worktree.
- `test_inventory_postgres.py::InventoryPostgres.setUp/command/hierarchy/device/connect/snapshot`; `test_inventory_read_views.py::InventoryReadViewsPostgres.view/tables`: API y comparaciones SQL existentes.
- `CompensationInverseHttpTests.cs::Harness.Preview/Ack`: protocolo HTTP preview→reservas→ACK→cabecera de consentimiento.
- `InventoryHardwareRoomMove.cs::MoveRoomHardware`, `InventoryDevices.cs` despacho de hardware; `InventoryForwardCompensationEvidence.cs::PublishForwardCompensationEvidence`.
- `InventoryCompensationV2.cs::PrepareInverse/PreviewCompensationV2/AcknowledgeCompensationV2/ExecuteCompensationV2`, `InventoryCompensationEligibilityV2.cs::ReadCompensationEligibilityV2`, `InventoryCompensationEndpoints.cs::MapInventoryCompensation`, `InventoryCompensationImpactV2.cs::WriteCompensationImpactV2`.
- `CompensationJournalTransition.cs::ApplyAsync`, `CompensationOperationStore.cs::Validate`, `CompensationNativeConsentStore.cs::Profile`; `InventoryInversePhysicalValidation.cs` validación física actual.
- `050-room-hardware-move-journal.sql::rc_comp_journal_effect_valid`; componentes49 `compensation-journal-effect-v2.sql`, `compensation-journal-scope-v2.sql::rc_comp_journal_live_valid/rc_comp_journal_scope_valid`, `compensation-row-journal-v2.sql::rc_comp_journal_storage_valid`, `compensation-journal-transition-v2.sql`, `compensation-consent-native-v2.sql`, `compensation-operation-metadata-v2.sql`.

Se reutilizan investigación y contratos existentes, PostgreSQL17 JSONB y ALTER FUNCTION citados en50 ([JSON](https://www.postgresql.org/docs/17/functions-json.html), [ALTER FUNCTION](https://www.postgresql.org/docs/17/sql-alterfunction.html)). Sin nuevas bibliotecas, licencias, descargas o versiones. Estas fuentes justifican el método; el PASS procede exclusivamente de la ejecución actual.

## Ejecución reproducible y límites

Desde `C:/RackClick_SVR/.local/github-installable-20261112/worktree`:

```powershell
C:/Python312/python.exe -B development/server/tests/test_i06_hardware_move_compensation.py --workspace C:/RackClick_SVR --candidate C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/i06-7276-20261201/candidate50-i06 --expected-manifest-sha256 120919074a8b8591f16e3676d68838808bbc979183426edbcb9a3eff5fc1acb7 --output <directorio NUEVO bajo este worktree/.local>
```

Logs, contraseñas y conexiones sólo en las salidas privadas nuevas `.local/i06-inverse50-20261201-01` y `-02`. El test no contiene ni selecciona un DLL histórico. AST y CLI `--help` pasaron; un SHA externo incorrecto se rechazó antes de crear salida/laboratorio (`preflight.json`).

No ejecutado aquí: Edge/GUI, SQL de mutaciones estructurales o eventos netamente cancelados, matriz de concurrencia/reservas/legacy, todos los modelos físicos, HTTPS/MFA instalado, instalador/Restore, D, VM, QA real o aceptación de Wascar. Dos clusters nuevos separados, no una prueba multiusuario. Métrica/global y pesos sin cambios; este foco no acredita por sí solo el cierre I06.
