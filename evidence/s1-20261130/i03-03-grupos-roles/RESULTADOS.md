# Paso60 / I-03.03 · Grupos repetidos, conservación y roles

**Seis casos focales distintos satisfechos en PostgreSQL17.11 + HTTP sobre DLL49 pinada.** Revisión independiente63 y decisión de cierre pendientes del coordinador. No se modifica ledger ni se acredita un porcentaje desde este informe.

## Qué se ejecutó

Se añadieron únicamente `development/server/tests/test_i03_group_role_matrix.py` enR, esta evidencia y archivos privados propios. Se reutilizaron los helpers de inventario y PostgreSQL existentes. Sin build, instalación, cambios de producto/SQL/dependencias, GUI, QA, D, VM, commit o push.

Entorno medido: Windows, Python3.12.3, SDK10.0.401 y PostgreSQL17.11. DLL49 SHA256 `92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d`; igual antes/después de ambas ejecuciones. Los pins de binarios/configuración/fuentes de producto se conservaron. Se usaron dos clústeres y siete DB con cuentas nuevas; ambos clústeres y todos los servidores propios quedaron detenidos.

`author-01`: 30.11.2026 22:20:28–22:21:46 UTC medidos; 6casos,5PASS,1fallo de expectativa del fixture,0errores. `author-02-scope`: 22:22:13–22:22:33 UTC; repetición exclusiva del caso afectado,1PASS,0fallos/errores. Son **7ejecuciones y6casos distintos satisfechos**, no dos regresiones completas ni seis verdes de una sola ejecución. Los resultados históricos consultados no se cuentan.

| Caso satisfecho | Evidencia | Rev. cliente final | Puertos / cables | Operaciones / auditorías finales |
|---|---|---:|---:|---:|
| UUID/rango con dos gruposRJ45 `gn1..4` repetidos y siete lotes inválidos | author-01 | 7 | 8 / 0 | 7 / 7 |
| Crecimiento de ambos grupos, orden invertido y conservación; PoE off; reinicio y lector scoped | author-01 | 13 | 15 / 2 | 13 / 13 |
| Roles genéricos compatibles; lote incompatible sin parciales; reinicio | author-01 | 11 | 4 / 1 | 11 / 11 |
| Cambio de tipo del grupo revalida el cableAC y revierte el lote incompatible | author-01 | 9 | 5 / 1 | 9 / 9 |
| Rol y estructura de hardware sellados; metadatos compatibles y peer genérico | author-01 | 10 | 30 / 1 | 10 / 10 |
| Editor scoped, lector sin edit, cliente/UUID ajenos y lectura oculta | author-02-scope | 7 | 12 / 0 | 13 / 13 |

Los conteos de operación/auditoría abarcan la DB sintética completa, incluidas las altas de clientes; el último caso contiene dos clientes, por eso su revisión no coincide con el total global de operaciones.

Los negativos compararon en memoria el proyecto entero y las filas exactas de33tablas: `customer`, todas las `inventory_*`, `operation` y `audit_event`, incluidas las21tablas de evidencia49. Los positivos focales exigieron revisión+1, una operación y una auditoría, actor/requestId/operationId y revisiones exactos. El JSON conserva sus hashes/conteos y los IDs sintéticos; no publica dumps, contraseñas, conexiones, CSRF o logs completos.

Cada caso verificó runtime separado del owner, sin superusuario/CREATE/CREATEDB/CREATEROLE/replicación/BYPASSRLS, DDL realmente denegado y21tablas49 con SELECT/INSERT sin UPDATE/DELETE. Se usó `--compensation-schema` / `prepare-runtime` antes del servidor y se exigió `compensation_runtime_prepared`. MFA se desactivó explícitamente sólo en estos procesos nuevos; transporte Development HTTP loopback.

## Hallazgos y tratamiento

| Gravedad | Hallazgo | Evidencia / decisión |
|---|---|---|
| P2 · fixture, corregido | La primera expectativa exigía403 para un cliente oculto. El servidor responde correctamente404/not_found para evitar enumeración. | `InventoryStore.RequireRead` y `test_customer_scopes_read_write_and_group_revocation` ya especifican404. Se cambiaron sólo tres líneas de expectativa/registro del nuevo runner; [diff exacto](scope-expectation.diff). Se conserva `author-01` fallido y su runner original privado verificado por hash. Scope pasó en nuevaDB; las cinco pruebas ajenas al cambio se reutilizan con pins explícitos. |
| P2 · fixture compartido, mitigado localmente | `pg_support.Lab.grant_runtime` concede DML amplio y sus nombres antiguos no cumplen el contrato del CLI49. | Adaptación sólo en la subclase del runner: identidades nuevas con sufijo32 y CLI aprobado `prepare-runtime`. El helper compartido y el producto quedan intactos; ACL/DDL se miden en cada caso. |
| Sin defecto de producto observado | No se observó pérdida de UUID/atributos/cables, selección por `gn` ambigua, parcial de lote o bypass de ámbito en este foco. | Afirmación limitada a estos seis casos y al binario pinado. No certifica la totalidad del producto. |

## Archivos y símbolos consultados

`R = C:/RackClick_SVR/.local/github-installable-20261112/worktree`. Los pins de las fuentes principales constan en ambos JSON.

| Archivo | Símbolos / material consultado |
|---|---|
| `R/development/server/tests/test_inventory_postgres.py` | `InventoryPostgres.setUp/tearDown`, `snapshot`, `command`, `device`, `port_changes`, `desired_groups`, `add_user`; casos `same_gn_batches_target_ids_and_explicit_group_type`, `edit_groups_add_two_preserves_ids_attributes_and_connection`, `port_poe_off_preserves_watts_and_face_identity`, `power_roles_revalidate_existing_link_and_do_not_accept_poe`, `customer_scopes_read_write_and_group_revocation`. |
| `R/development/server/tests/pg_support.py` | `Lab`, `Database`, `Server`, `Client`, `toolchain`, `protect_directory`, `literal`, `grant_runtime`. |
| `R/development/server/tests/test_postgres.py` | `EvidenceResult`. |
| `R/development/server/tests/test_hardware_fixed_power_role.py` | `main`, rechazo `hardware_metadata_immutable`, mismo rol y rol genérico. |
| `R/development/server/tests/test_hardware_mounting_gui.py` | `fixture`; sólo inspección, ningún navegador ejecutado. |
| `R/development/server/tests/test_hardware_catalog17.py` / `test_hardware_mounting.py` | `state`, `runtime_sql`, `TABLES`; sólo reutilización conceptual, no ejecución de sus suites. |
| `R/development/server/src/RackClick.Server/InventoryImpact.cs` | `EditPortGroups`, retención por UUID, `sort_order`, asignación `gn`, `ValidateExistingPower`. |
| `R/development/server/src/RackClick.Server/InventoryDevices.cs` | `UpdatePorts`, ámbito grupo/tipo, rol/cara sellados, revalidación posterior al lote. |
| `R/development/server/src/RackClick.Server/InventoryConnections.cs` | `PowerSystem`, `ValidateExistingPower`, `Pair`. |
| `R/development/server/src/RackClick.Server/InventoryInversePhysicalValidation.cs` | `ValidateGroupInversePhysicalAsync`, `ValidateInversePhysicalAsync`; sólo inspección, no se afirma ensayo nuevo de inversas. |
| `R/development/server/src/RackClick.Server/InventoryStore.cs` | `Row`, `RequireRead`, `Revision`, `Execute`, commit y auditoría/operación. |
| `R/development/server/src/RackClick.Domain/InventoryRules.cs` / `FamilyLRules.cs` | `Family`, `PowerRole`, `RequirePowerPair`, `PowerPair`. |
| `R/development/server/src/RackClick.Server/InventoryHardwareMounting.cs` / `InventoryJson.cs` | `RequireLegacyMutableDevice`, `Ids`, `Properties`. |
| `R/development/server/src/RackClick.Server/CompensationSchemaCommand.cs` / `CompensationSchemaAdministration.cs` | `prepare-runtime`, `Connection`, `GrantRuntimeAsync`, `ValidateRestoreAsync`, contrato de identidades/permisos. |
| `tools/verify_inventory_compensation_roundtrip.py` | `native_database`, `cli`, `prepare`, receta aprobada de laboratorio49. |
| `R/development/server/database/049-inventory-compensation-v2.sql` | Nombres de tablas49; lectura exclusivamente. |
| `R/development/server/src/RackClick.Server/Program.cs` / `MfaWindowsHostComposition.cs` | `MfaKeyStore:Enabled`, rama Disabled; sólo configuración de laboratorio. |
| `development/toolchain.lock.json`, `R/development/server/global.json` | Herramientas fijadas y SDK. |

Documentación consultada: `AGENTS.md`, `BRIEFING-MAESTRO`, `CONTINUIDAD-CODEX`, `INICIO-IMPLEMENTACION-S1`, `CONTRATO-SERVIDOR-v0.1`, `MAPA-RC9-R3`, `ACEPTACION`, `S1-FUNDAMENTO`, `HOJA-DE-RUTA-MAESTRA`, `PROGRESO-GLOBAL`, `EQUIPO-Y-SKILLS`, `INVESTIGAR-ANTES-DE-IMPLEMENTAR` y `PASO-058-MATRIZ-RC9-CONECTORES`. Skills leídas: using-superpowers (contiene excepción para agentes delegados), verification-before-completion y systematic-debugging para investigar la expectativa fallida antes de corregirla.

## No ejecutado / límites

No se ejecutaron GUI/Click-Click, HTTPS productivo, instaladores, MFA, VM, D, QA personal, regresión exhaustiva de conectores/fabricantes o suites históricas completas. AST, `--help` y rechazo de pin falso se comprobaron sin crearPG. La enumeración RC9 y las pruebas anteriores se consultaron, sin presentarlas como nuevas.

No se revalida desde aquí la correspondencia fuente/binario mediante build: se prueba el artefacto existente pinado. No hay publicación, adopción o aceptación de Wascar. El coordinador conserva continuidad, contabilidad/progreso y cierre; este informe queda listo para su revisión63.

[Resumen estructurado](SUMMARY.json) · [Primer intento completo](author-01.json) · [Repetición focal de ámbito](author-02-scope.json) · [Preparación/receta](PREPARACION.md)
