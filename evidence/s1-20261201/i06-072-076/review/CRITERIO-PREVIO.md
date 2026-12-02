# Revisión independiente previa · I06 / 72–76

01.12.2026. Revisor `i06_review_20261201`, distinto del coordinador y del autor del paso73. Sólo evidencia bajo `review/`; sin cambios de producto, ledger, QA, bases, VM, D o credenciales.

## Dictamen de contrato y diseño

**Favorable a corregir el traslado simple del hardware `endDevice` independiente entre salas. No constituye todavía aprobación del código o cierre I06.**

`CONTRATO-INVENTARIO-S1.md`, secciones «Dosen y dispositivos finales», catálogo `device.create/update/move/reorder/delete` y casos8–9, exige objetos de sala, pertenencia verificada y conservación de UUID/puertos/enlaces al mover. `GUI-TRASLADO-SALA-S1.md` concreta el payload exclusivo `id+roomId`, cambio de `room_id/sort_order`, rutas actuales y ausencia de U ficticia. `ACEPTACION.md` S-07/S-21/S-23/S-24 mantiene ámbito, literalidad, identidad y traslado.

`CONTRATO-HARDWARE-MONTAJE-v1.md` §Montaje y `TANDA-HARDWARE-MONTAJE-30-10-2026.md` §Pendientes2 protegen ensamblajes y cambios estructurales no soportados; el segundo documento nombra expresamente «Mover/reubicar/duplicar ensamblajes». No autorizan retirar un traslado simple que ya ofrece la GUI para un final independiente. La revisión histórica que rechaza movimiento de perfiles describe el ensayo de cuatro perfiles v1: no convierte ese rechazo en decisión de Wascar de aplazar todas las operaciones futuras de sala.

La excepción propuesta a la guardia histórica es estrecha: sólo `device.move`; fila `kind=endDevice`, `room_id` real y `rack_id/mount_parent_id/mount_slot_key/size_u` nulos; cuerpo cerrado `id,roomId`; pareja perfil/revisión exacta y `ReadHardwareDefinition`; `FamilyLRules.IsRoom`; destino del mismo cliente y Systemhaus; SQL parametrizado que cambia únicamente sala y orden. Se conservan permisos/revisión/idempotencia/transacción/auditoría/compensación existentes. Revisaré que el diff y pruebas cumplan estos límites; no se aprueba habilitar movimientos de ensamblajes, conversión de tipo, grupos o campos físicos.

I-06.05 es una condición: exige decisión expresa **si** se propone retirar alcance. Conservar todo el CRUD/conexiones externas no exige inventar un aplazamiento. I-07 conserva cuatro checkpoints pendientes de peso0: terminales/pasos internos físicos no decididos; no acredita continuidad entre dos puertos de una Dose ni radios como conectores. I-06.02 ya acreditado no se vuelve a contar.

## Hallazgo reproducido por el autor

**P1 funcional dentro del alcance I06:** el AP comercial U7 Outdoor creado en sala tiene la acción Mover visible, pero `InventoryDevices.Device` llama `RequireLegacyMutableDevice` y rechaza `422 hardware_operation_unsupported` por `hardware_profile_key`. Impide la operación autorizada. No hay evidencia de pérdida de datos: el rechazo ocurre antes de mutar.

Recibo leído del autor: `R/.local/i06-7276-20261201/hardware-red-01/result.json`, una prueba, un fallo, cero errores; DLL `92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d`, app.js `5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e`;77archivos inmutables, PG17.11, procesos/laboratorio detenidos. Fuente test SHA256 `75bc130b43b80a396aee26aa9fc81c56c5e68d6ab9c854aee09a1f7d07d970fc`. **No es una ejecución propia del revisor.**

## Archivos y símbolos contrastados

- `AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, `docs/PLAN-I06-PASOS-072-076.md`, ledger I-06/I-07 y criterios de aceptación citados.
- Contratos de inventario, hardware/montaje y revisiones; GUI de traslado; revisiones históricas C2 e I06.02; continuidad/progreso vigente consultados por foco.
- En R: `InventoryDevices.cs` (`Device`, `NextOrder`); `InventoryHardwareMounting.cs` (`RequireLegacyMutableDevice`, `CreateHardware`); `InventoryHardwareCatalog.cs` (`ReadHardwareDefinition`); `InventoryFamilyLMounting.cs` (`CreateFamilyHardware`); `FamilyLRules.cs` (`IsRoom`); clasificación `device.move` en `InventoryCompensationEffects.cs`.
- Pruebas nuevas `test_i06_room_support.py` (caso hardware-move y negativos), `test_i06_room_routes_gui.py` (`endpoint_checks`, comparación SQL y revocación), `browser-i06-room-routes.mjs`; recibos routes73-01 revisados como evidencia del autor.
- MCP CodebaseMemory: cobertura de `InventoryDevices.cs` sin incidencias registradas y búsqueda de los dos métodos de hardware. Índice en shadow `C:/Users/w.p/AppData/Local/RackClick/CodebaseMemory/source`, generación `2026-12-01T00:07:40Z`: apoyo de navegación; las conclusiones de fuente se contrastan directamente en R por ser otro árbol y poder cambiar concurrentemente.

## Fuentes y pruebas

Lectura de [PostgreSQL17 constraints](https://www.postgresql.org/docs/17/ddl-constraints.html) el01.12.2026: constraints rechazan filas incompatibles independientemente del origen SQL; no prueba el esquema RackClick. Lectura de [MDN403](https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Status/403):403 expresa rechazo y404 puede ocultar un recurso; no sustituye pruebas de autorización del producto. Reutilización de las investigaciones locales del plan y routes73; sin dependencia, licencia o versión nueva.

Ejecutado propio hasta este dictamen: lectura directa, inspección Git de ambos árboles y contraste de recibos/contratos/código. No ejecutados propios: PostgreSQL/Edge, build, instalación, suite general o aceptación manual. El informe final separará pruebas propias de recibos recibidos. Los errores iniciales de búsqueda con glob literal en Windows fueron corregidos usando `rg -g` y no se consideran pruebas del producto.

Métrica vigente recibida:41,42/100 del cierre restante tras I05; este dictamen no acredita puntos ni crea porcentaje global.

## Segundo rechazo observado y cambio de hipótesis

Recibo posterior del autor `support-green-01/result.json`: seis de siete casos correctos; hardware-move falla con `422 compensation_journal_evidence_invalid`, cero errores de arnés, procesos detenidos. DLL `89c8b7191846539d0f6e1d83c5c690ea1a0059e5f16b25921fe18da532364d73`; el negativo demuestra que la corrección del dispatch aislada no alcanza el commit.

La lectura directa de SQL049, `rc_comp_journal_effect_valid`, línea2095, confirma una segunda guardia histórica que rechaza todo `device.move` cuyo estado previo contiene perfil de hardware o padre de montaje. `InventoryStore.Execute` publica evidencia del journal antes de commit y propaga ese rechazo, por lo que la transacción permanece protegida. La fila `Change.After` directa no es la causa: los detalles se capturan desde filas y el journal usa el ResourceId y capturas transaccionales.

**No se aprueba la candidata49 corregida como producto funcional.** `candidate-check-01.json` sólo acredita integridad/procedencia de sus artefactos, no corrección en ejecución. La solución requiere evolucionar la validación del journal conservando SQL049 aplicada: migración aditiva050 y nueva candidata/esquema con pruebas propias del alcance. El coordinador asignó esa evolución al autor DB; revisión final pendiente. No se autoriza omitir la captura ni desactivar la guardia general para lograr el traslado.

P2 de trazabilidad corregido antes de ensayos: el nuevo manifiesto inicialmente había heredado fecha30.11 y `buildExecuted:false`; ya registra01.12, `true` y recibo BUILD. Manifiesto original49 exacto. Publicación01 con layout de apphost equivocado quedó rechazada/conservada; publicación02 produce los59 archivos de servidor esperados. Los dos binlogs siguen privados. La comparación independiente de77+77 artefactos y los metadatos corregidos pasó; frontend y SQL históricos exactos.

Controles propios ya ejecutados: `check_route_oracle.py`,20 comprobaciones, incluidas13 mutaciones rechazadas sobre recibos sintéticos de rutas; `check_accounting.py` referencia53 tareas/195casos QA y nueve controles previos al crédito; `check_candidate.py` hashes y metadatos de ambas candidatas. Sin ejecución propia de PG, Edge o build. Primer intento del auxiliar de contabilidad falló porque supuso un campo QA `status` inexistente; se ajustó al contrato `feature`, conservando el error como fallo del auxiliar, no del producto.

La inspección visual propia de `current-route-notice.png` muestra el área de informes, no el aviso que queda fuera del viewport; el soporte del aviso procede de DOM/recibos y no se atribuye a esa captura. Ninguna de estas comprobaciones asigna resultados manuales de Wascar ni puntos.
