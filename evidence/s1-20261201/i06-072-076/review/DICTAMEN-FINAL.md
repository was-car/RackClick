# Dictamen independiente · pasos72–76 / I06

01.12.2026. Revisor `i06_review_20261201`, distinto de autores de código, migración, pruebas y entrada QA. **Favorable para el cierre técnico de los cinco checkpoints pendientes y del criterio externo I06.** Sin P0/P1/P2 abiertos en este alcance. No es aprobación de instalación, publicación o aceptación de Wascar. El coordinador puede aplicar exclusivamente los cinco créditos originales tras conservar este dictamen; el revisor no ha editado el ledger.

| Checkpoint | Dictamen y evidencia |
|---|---|
|72 / I-06.01|PASS. La matriz JSON/MD separa genérico, BASE AP, privada/compartida V1 y hardware físico. API50 pasa8/8 con tipos, ubicación, puertos, nuevas identidades/reset y traslado del AP conectado. Se conservan las limitaciones de las plantillas lógicas y L59-02; no se atribuye el modelo comercial a una captura V1.|
|73 / I-06.03|PASS. Recorrido Edge/PG50: movimiento GUI Dose/final, UUID/cables/propiedades exactos, consultas y rutas actuales, dos CSV y HTML español, segundo actor, avisos por DOM y15 rechazos tras revocar. SQL negativo compara14 tablas; recarga/reinicio propios y denegaciones posteriores correctos. La información ya entregada no se declara borrada retroactivamente.|
|74 / I-06.04|PASS. Prueba API y UNIQUE nativa rechazan doble ocupación. Dos cables usan dos puertos explícitos distintos; frente/trasera conserva el UUID y la ocupación. No hay enlace interno automático entre puertos, radio como boca ni inferencia por gn.|
|75 / I-06.05|PASS. Se conserva el CRUD/conexiones externas del contrato; no se propone aplazamiento. La cláusula condicional no exige inventarlo. El PLAN histórico contradictorio no retira ese alcance. I07 conserva sus cuatro pendientes de peso0 y su decisión física propia.|
|76 / I-06.06|PASS técnico. Se contrastó el criterio completo, los cinco guiones y una entrada QA50 real separada con ciclo de vida probado, pruebas actuales y reutilizadas, intentos fallidos y límites. La propuesta contable conserva otras52 tareas, I06.02, textos/pesos/fingerprint y195 casos anteriores. Cinco QA nuevos quedanplanned, sin resultados personales asignados.|

**Criterio íntegro:** «Operaciones externas de Dose/final probadas como objetos de sala con topología/ámbitos exactos y QA; cualquier aplazamiento tiene decisión expresa.» La evidencia satisface su cierre técnico: identidades y pertenencia externas, cambios persistidos de sala, puertos y cables, proyecciones actuales y permisos, guiones y laboratorio manual utilizable. No sustituye la aceptación manual ni la integración instalada. I06.02 permanece exacto y no se vuelve a acreditar.

## Corrección y hallazgos

P1 funcional corregido: Mover visible del U7 Outdoor independiente rechazaba primero `hardware_operation_unsupported`; la primera corrección se revirtió después por `compensation_journal_evidence_invalid`. Los negativos previos y la candidata intermedia fallida están conservados, sin presentarlos como aprobados. La candidata final50 resuelve la operación completa antes del commit.

La rama `MoveRoomHardware` sólo admite `id+roomId`, `endDevice` con sala y sin rack/U/padre/slot; resuelve perfil/revisión exactos y definición sellada de tipo de sala, verifica destino propio y actualiza sólo `room_id/sort_order`. El flujo común conserva permisos, revisión, idempotencia, auditoría y transacción. Los detalles de cambio se capturan desde filas; la forma directa de `Change.After` no evita la captura del journal.

SQL050 es aditiva: conserva la función49 por renombrado y delega todo TRUE histórico. La extensión admite únicamente un evento U de `inventory_device`, imágenes completas iguales salvo sala/orden, perfil/revisión inmutables sellados y tipo de sala, ambas salas propias y scope válido. No desactiva el journal ni abre ensamblajes. La rama nueva es de captura dentro de la transacción original; no se afirma que el validador sea histórico postcommit. El recorrido inverso separado verifica preview/ACK reales, Undo/Redo, nueve tablas exactas, extremos/rutas y reinicio;9 payloads estructurales HTTP quedan rechazados.

P2 de trazabilidad corregido antes de ensayos: la candidata intermedia heredó fecha/bandera de build de49. El manifiesto nuevo se corrigió y vincula su recibo de compilación. La publicación inicial de layout equivocado se rechazó antes de crear candidata. Los intentos están declarados en `INTENTOS.json`/`PUBLICACION-INTENTO01.json`; logs/binlogs privados.

La anotación anticipatoria de `inverse/run02-public.json` que remitía mutaciones SQL a otros tests queda corregida por `ACLARACIONES.md`: los9 negativos son HTTP y los8 CLR son migración/grants. **No se ha ejecutado ni se acredita una matriz de journals falsificados por SQL.** No se modifica el recibo congelado.

## Verificación independiente propia

- `check_route_oracle.py` sobre recibos49 y después50:20 controles cada uno;13 alteraciones deliberadas de pertenencia/extremos/rutas/ocupación detectadas en cada foco. Valida la sensibilidad del comprobador, no ejecuta el producto.
- `check_candidate.py` y `check_candidate50.py`: hashes reales y lista exacta de77 originales y78 finales, metadatos/recibos coherentes,001–049 fuentes/artefactos exactos,18 frontend y dependencias exactos. Sólo cambian DLL/PDB/manifiesto staticwebassets y se añade050. Se fijaron los hashes de las cinco fuentes C# revisadas y SQL050.
- `check_accounting.py`: referencia propia cotejada con baseline del coordinador, nueve controles del estado previo y nueve de la propuesta; sólo cinco pending→done, otras52 tareas e I06.02 exactos, I07 exacto, textos/pesos/fingerprint intactos,195 casos previos exactos y196–200planned. La propuesta no se ha aplicado por el revisor.
- Lectura completa del helper/050 y flujos relevantes, pruebas y documentos; inspección visual de capturas49. La captura de aviso muestra informes fuera del área del aviso: el aviso se acredita por DOM/recibos. La captura revocada conserva tarjetas/cables previamente leídos; el cierre lo explica y sólo acredita404 actuales, retirada de consultas/informes/avisos y exclusión del cliente tras recarga.

Los primeros fallos de los auxiliares propios fueron supuestos incorrectos del auxiliar (campo QA status y conteo de SQL incluyendo components); se corrigieron y pasaron. No se presentan como fallos del producto ni como nuevas pruebas de PG.

## Ejecuciones recibidas y comprobadas, no ejecutadas por el revisor

| Recibo | Resultado y alcance |
|---|---|
|`SOPORTE-API50.json`|8/8 PASS;140,953s, PG17.11, incluidos49→50 explícito/repetición/digests/usuarios/v49prosrc, soporte y AP conectado/negativos/reinicio.|
|`EDICION-REGRESION50.json`|PASS42,438s;16 commits GUI, todos los campos ofrecidos de Dose/final, roles en power sin cable,7 negativos y persistencia. Reutiliza I06.02 sin crédito nuevo.|
|`routes50/result.json`|PASS48,672s; Edge/PG, consultas/reportes/avisos/revocación,14 tablas negativas exactas y reinicio.|
|`MIGRACION-GRANTS-CLR50.json`|8 CLR reales PASS32,891s desde fuente48; aditividad49+50, rollback, digests, repetición, propietario/runtime/grants. No es Restore completo50.|
|`inverse/run02-public.json`|2/2 PASS50,984s; Undo/Redo y9 negativos HTTP, identidad física/9 tablas/rutas y reinicio.|
|`qa-entry/lifecycle.json`|PASS65,5s; cuatro cuentas/roles independientes y AP creado por HTTP, traslado por GUI, runtime DDL efectivamente rechazado,14 tablas exactas tras stop/start; final detenido y datos/puntero/cuentas conservados. Abrir ventanas sólo mocks; Edge real headless.|

Fuentes ejecutadas congeladas conservadas. El cambio posterior del docstring de `test_i06_room_support.py` está declarado; no cambia aserciones ni se presenta el SHA final como el ejecutado. Los intentos de fixture/observación fallidos permanecen identificados. Los recibos enlazan la misma DLL/manifiesto50.

## Archivos, símbolos y fuentes

Contratos/criterios: `AGENTS.md`, `BRIEFING-MAESTRO.md`, `PLAN-I06-PASOS-072-076.md`, ledger I06/I07, `CONTRATO-INVENTARIO-S1.md`, `GUI-TRASLADO-SALA-S1.md`, `CONTRATO-HARDWARE-MONTAJE-v1.md`, contrato de revisiones, `ACEPTACION.md` S-07/S-21/S-23/S-24, continuidad/progreso y evidencia C2/I03/I04/I05 por foco. Salidas: matriz soporte JSON/MD, informe72–76, QA-I06-LOCAL/GUIA-QA-I06, plan/excepción/ACLARACIONES e intentos/recibos citados.

Fuente directa R/ROOT: `InventoryDevices.Device/NextOrder`, `InventoryHardwareRoomMove.MoveRoomHardware`, `InventoryHardwareMounting.RequireLegacyMutableDevice/UpdateHardware`, `InventoryHardwareCatalog.ReadHardwareDefinition`, `InventoryFamilyLMounting.CreateFamilyHardware`, `FamilyLRules.IsRoom`; `InventoryStore.Execute`, `InventoryChangeDetails.CaptureChangeDetails`, `InventoryInverseAuthority.AcquireAsync`, `InventoryForwardCompensationEvidence.PublishForwardCompensationEvidence`; journal capture/transition, `InventoryInversePhysicalValidation`, `PrivateDeviceTemplates.Capture`, `InventoryPrivateTemplateDevices.CreateFromTemplateDefinition`; `SchemaMigrations`, `CompensationSchemaAdministration.Schema50/GrantRuntimeAsync/ValidateRestoreAsync`, diagnóstico CLI; SQL049 effect/storage/live/scope y SQL050 wrapper. Nuevos tests soporte/rutas/inversos y sus escenarios browser; `Qa-I06.py` y sus restricciones de home/puntero/artefactos.

MCP CodebaseMemory se usó para navegación con comprobación de cobertura de `InventoryDevices.cs`. Su shadow no es R: las conclusiones de fuente y hashes finales proceden de filesystem directo, sin atribuir frescura del índice al cambio50.

Fuentes primarias consultadas: [PostgreSQL17 constraints](https://www.postgresql.org/docs/17/ddl-constraints.html), [ALTER FUNCTION](https://www.postgresql.org/docs/17/sql-alterfunction.html), [operadores JSONB](https://www.postgresql.org/docs/17/functions-json.html) y [MDN403/404](https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Status/403),01.12.2026. Sustentan el contraste de constraints/renombrado/comparación/rechazo; no demuestran la ejecución RackClick. Sin librerías, licencias o versiones nuevas.

## Límites y contabilidad

Sin ejecución propia de PostgreSQL, Edge, build o instalación por este revisor. No pruebas nuevas de toda combinación modelo/cara/operación/idioma, SQL malicioso contra el journal, carrera del kernel o circuito eléctrico. Un AP físico representativo no acredita todos los modelos comerciales. Datos/PoE/AC y terminales/pasos internos no se infieren de apariencia o de dos puertos explícitos.

Candidata técnica50:78 archivos, DLL `e66b56d22ee7bec817474ca20a4951b8f3daf099972e63439ed47555737de3f2`, manifiesto `120919074a8b8591f16e3676d68838808bbc979183426edbcb9a3eff5fc1acb7`. HTTP loopback/MFAfalse sólo del laboratorio. Instaladores/lectores backup fijados a49, Restore completo50, Windows/servicio/HTTPS/MFA nativo e instalación/adopción no están acreditados por I06. D/VM/QA previa/RC9/candidatas anteriores y datos de Wascar se conservan; sin commits/push/publicación.

Eligible para el coordinador: cinco créditos5/12, total25/12, `497/12→87/2`,41,42→43,50/100 **del cierre restante**,99done/181pending y17resultados técnicos completos tras aplicar. No nuevo porcentaje global. La adenda posterior comprobará la aplicación efectiva y conservación en ROOT/R.
