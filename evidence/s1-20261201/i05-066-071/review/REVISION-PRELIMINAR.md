# Revisión independiente I-05 · pasos66–71

01.12.2026 · revisor `i05_review_20261201`, distinto de los autores. **Preliminar: no acredita checkpoints.** Se espera la estabilización de recibos, guiones visibles y propuesta de ledger del coordinador. Sólo se escribe en este directorio.

## Ejecución propia

- `C:/Python312/python.exe -B evidence/s1-20261201/i05-066-071/review/review_checks.py`: 34 controles PASS. Manifiesto I04/original/copia49, inventario cerrado de77 archivos y todos sus hashes, pins servidor/frontend/esquema49; desarrollo de producto ROOT/R frente a baseline privado; seis créditos originales pending de5/12. Comparadores reales extraídos por AST: orden de transporte permitido, alteraciones de UUID/extremos/nota/color/patch/properties/status/face/grupo/gn/orden/revisión detectadas. Salida `CONTROLES-PROPIOS.json`.
- Node24.21.0 del lock: `--test .local/github-installable-20261112/worktree/development/frontend/tests/connection-batch.test.mjs`: 7/7 PASS,357,6904ms. IDs/grupo/tipo con gn repetido, reserva exacta y rechazos de grupo/tipo/duplicado/vacío/ocupado/disabled/faulty. Salida `connection-batch-output.txt`.
- El primer arranque del script nuevo del revisor encontró un paréntesis sin cerrar (`SyntaxError`, sin ejecución de controles). Se corrigió sólo este script de revisión y se ejecutaron después los34 controles. Una consulta `Get-Command node` confirmó que Node no está en PATH; la ejecución real posterior usa la ruta fijada por el lock. La advertencia `MODULE_TYPELESS_PACKAGE_JSON` de Node se conserva; no motivó cambio de producto.
- Sin ejecución propia de PostgreSQL, Edge, build, instalación, Windows reboot, VM, D, QA instalada ni cuentas. No se consultaron credenciales, logs privados ni resultados personales de Wascar. Leer recibos del autor no se atribuirá como reproducción del revisor.

## Hallazgos preliminares

1. **Media, evidencia; comunicado al autor:** el negativo de creación con origen disabled sólo comprobaba HTTP409/422. Exigir causa exacta `409/port_blocked` y estado transaccional completo antes/después para que otro error no produzca un falso positivo. El coordinador confirmó la corrección del test; pendiente comprobar fuente final y recibo nuevo.
2. **Media, evidencia; comunicado al autor:** `noPost` contaba respuestas de `/commands`, no peticiones salientes. Una ausencia de respuesta no prueba literalmente ausencia de POST. El paso69 ya observa `Network.requestWillBeSent`; reutilizar ese mecanismo en66–68 si se afirmará ausencia de solicitudes. La igualdad final de datos prueba un límite distinto.
3. **Baja, atribución:** la carrera GUI es ordenada: dos borradores auténticos de actores distintos sobre la misma revisión, éxito del segundo antes de enviar el primero. Es correcta para conflicto explicado y conservación del borrador; no declararla simultaneidad del kernel. La carrera API existente usa dos threads del mismo actor administrador. Mantener ambas atribuciones expresas.
4. **Baja, alcance:** la matriz observada inicia el origen free y otra cuenta lo cambia a disabled. La reserva positiva de ambos extremos y la reserva del extremo retenido en reconexión son otros focos. El plan menciona origen reservado que cambia antes del segundo clic: precisar la variante realmente comprobada o cubrirla de manera focal.
5. **Informativo:**69 está limitado a CSV de conexiones con cabeceras técnicas en inglés y HTML cliente en EN/DE/ES. No certificar todos los informes, PDF/SVG/Excel ni traducción de datos de usuario. Cinco comandos GUI reales, paletas personales y otra cuenta están especificados en el test; sus resultados finales aún no se han recibido.

No se ha identificado un defecto de producto reproducido. Esto no sustituye los recibos finales ni constituye aceptación manual.

## Archivos y símbolos contrastados

- `AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, `docs/PLAN-I05-PASOS-066-071.md`, `docs/PLAN-CIERRE-RACKCLICK.json`: tareaI-05, criteriosS15–21/S23 y seis checkpoints con pesos congelados. `docs/ACEPTACION.md`, `docs/CONTRATO-SERVIDOR-v0.1.md`, `docs/IMPLEMENTACION-REV4.md` (C.0), continuidad/progreso y lecturas iniciales obligatorias consultados para contexto y límites.
- `docs/GUI-LOTE-CONEXIONES-57.md`, `docs/QA-CONEXIONES-EDICION-58.md`, `evidence/s1-20261017/quince-tandas-55-59/CIERRE.md`: evidencia histórica atribuida a sus versiones y ejecutores, sin presentarla como ejecución nueva.
- R `development/server/tests/test_i05_connections_gui.py`: `fixture`, `atomic`, `main`; R `development/frontend/tests/browser-i05-connections.mjs`: `port`, `noChange`, `newCable`, `beginReconnect`, `draft`, `api` y escenariosmatrix/reconnect/race.
- R `test_i05_cable_literal_gui.py`: `fixture`, `canon`, `public_rows`, `main`; `browser-i05-cable-literal.mjs`: `palette`, `portLabel`, `literalUi`, `generate`, `renderHtml`.
- R `test_inventory_movement_gui.py`: `fixture`, `durable`, `project_by_id`; `browser-quince-support.mjs`: `CDP`, `runScenario/session`, `snapshot`, `normalize`, `saved`; `test_i03_faces_gui.py`: `configure`; `pg_support.py`: `toolchain`; `test_inventory_postgres.py`: casos de reserva, reconexión, patch/desconexión, lote, frontera de cliente y carreraAPI. Estos últimos se leen; no se ejecutan por el revisor.
- R producto `InventoryConnections.cs`: `Pair`, `ConfirmReserved`, `Connections`, `ConnectionRow`, `InsertConnection`; `InventoryStore.cs`: `Row`, `RequireRead`, `Revision`, `ReadAuthorizedSnapshot`, `Execute`. Validación de pertenencia porSystemhaus/cliente, ocupación/estado, conservación de atributos de reconexión, revisión y commit/auditoría contrastados por lectura.
- R `InventoryPanel.jsx`: `choosePort`, `connectionBatch`, `connectionEditor`; `OperationDialog.jsx`: `inventoryError`, `submit`, revisión/borrador; `inventory-model.ts`: `projectToRc9`; `connection-batch.ts`: `prepareConnectionBatch`; `InventoryReports.cs`: `BuildReportCsv/Safe`; `InventoryPrintableReports.cs`: `PrintableWriter.Text` conHtmlEncoder. El grafo no indexa los tests nuevos deR: se leen directamente; su cobertura best-effort no acredita completitud.
- Baseline privado autorizado: sólo hashes/identidades; `ledger-before-ROOT.json`; manifiestos original49/copia49/I04, `COBERTURA.json`, `FUENTES-EJECUTADAS.json` y `ESCENARIOS.json` deI04; `GUIA-QA-I04.html`/`ABRIR-QA-I04.cmd` leídos para disponibilidad de QA, no ejecutados.

## Pendiente antes del dictamen

Recibos finales pinados de66–69; regresiones pertinentes57/58 y API sin duplicación; causas exactas y noPOST; conservación final; QA visible ligada a49 y a roles efectivos; ledger propuesto sin alterar otras52 tareas/pesos/fingerprint. La integración instalada49 y aceptación deWascar siguen pendientes. Baseline38,9166/100 del cierre restante; esta revisión preliminar no suma puntos ni crea porcentaje global.
