# Archivos y símbolos consultados

R = `C:\RackClick_SVR\.local\github-installable-20261112\worktree`. Salvo indicación, documentación/evidencia en ROOT `C:\RackClick_SVR`; código y arneses inspeccionados en R. Se registran lecturas, no ejecuciones funcionales del revisor.

| Archivo | Símbolos / decisión contrastada |
|---|---|
| `AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, `docs/EQUIPO-Y-SKILLS.md` | Continuidad, autorización S1 histórica, revisión distinta, conservación, alcance del coordinador y disponibilidad honesta. |
| `docs/PLAN-I04-PASOS-064-065.md` | Alcance64→65, apertura visible de infraestructura, adaptación explícita de cuatro columnas hardware, S08/S09/S25 y restricciones. |
| `docs/PLAN-CIERRE-RACKCLICK.json` | I-04 completo, criterios/closure/milestones/checkpoints, reglas de puntuación, congelaciónv4 y revisión obligatoria. |
| `tools/progress_report.py` | `scope_fingerprint`; sólo esta función pura se ejecutó por AST para comprobar el contrato congelado. |
| `docs/CONTRATO-INVENTARIO-S1.md`, `docs/ACEPTACION.md` | Paridad RC9, UUID, reducciónU, remapeo, impacto, permisos y S08–12/S24–25/S27–29. |
| `docs/C2-CATALOGO-JERARQUIA-25-10-2026.md`, `evidence/s1-20261025/c2-catalogue-codex/CATALOGO.json` | 19 familias/23 comandos históricos; `rack.assignRoom` sólo API; límites del catálogo. |
| `docs/C2-NOMBRES-DESTINOS-RACK-25-10-2026.md`, `docs/C2-DUPLICADO-VARIANTES-25-10-2026.md` | Nombres literales/UUID, ocupación/preset, duplicación sin/con cables y confirmación de UUID reservado original. |
| `docs/C2-ORDEN-TACTIL-25-10-2026.md`, `docs/C2-PERMISOS-BORRADO-25-10-2026.md`, `docs/C2-BORRADO-IMPACTO-25-10-2026.md` | Cancelación táctil, borrado sin edición, cinco conjuntos de impacto, vecinos/cables conservados y antecedentes sin nueva atribución. |
| `evidence/s1-20261130/i03-05-gui/RESULTADOS.md`, ambos `CANDIDATA-LAB49.json` de I03/I04 | Identidad77 archivos, DLL92b5/frontend5294/CSS259d/SQL49; laboratorio ≠ distribuciónWindows. |
| R `development/frontend/src/InventoryPanel.jsx` | `InventoryPanel`, `panelOrigin`, `panelContext`, `panelInContext`, `refresh`, `open`, `hierarchy`, `rackEditor`, `removeEntity`, `duplicateRack`, `deviceEditor`, `moveDevice`, `reorder`, `onTouchCancelCapture`, bloque `data-hierarchy-details`, permisos de borrado y edición. |
| R `development/frontend/src/ServerApp.jsx` | `IRClientNavigation`, selección por UUID, `InventoryPanel` con key usuario+cliente, `committed`, renombrado y visualización literal. |
| R `development/frontend/src/inventory-choice-labels.ts` | `inventoryEntityOption`, `inventoryOptionLabel`; nombres como datos y traducciones internas cerradas. |
| R `development/frontend/src/inventory-operation-permission.ts` | `deleteTypes`, `inventoryWriteCapability`; recuperación según cuerpo original y extensión compensationV2. |
| R `development/server/src/RackClick.Server/InventoryStore.cs` | `Apply`, autorización edit/delete, replay/revisión y commit; las23 entradas históricas se conservan; hardware posterior separado. |
| R `development/server/src/RackClick.Server/PostgresStore.cs` | `Customers`, `CreateCustomer`, `RenameCustomer`, `Mutate`; filtro por ámbito, identidades nuevas y `UPDATE` parametrizado por UUID/house. |
| R `development/server/tests/test_i04_final_candidate_gui.py` | `CASES`, `main`, `actual_browser`, `current_sql_rows`; candidata fijada, adaptación visible y comparación completa conservada. |
| R `development/server/tests/test_i04_customer_identity_gui.py` | `auth_rows`, `main`; filas de cliente, nueve tablas inventario y cinco autorización, negativos403/404 y reinicio propio. |
| R `development/frontend/tests/browser-i04-customer-identity.mjs` | `runScenario`, helper `project`, helper `rack`; homónimos reales, selección/Click-Click, A→B→A, renameGUI, otra cuenta y recarga. |
| R `development/server/tests/test_i03_faces_gui.py`, `test_i03_group_role_matrix.py` | `configure`, `MatrixLab.create_database`, `grant_runtime`, `environment`; laboratorio49 y runtime separado, MFA expresamente desactivado. No se ejecutan estos arneses por el revisor. |
| R `development/server/tests/test_quince_frontend_gui.py`, `development/frontend/tests/browser-hierarchy-edit59.mjs` | Caso59, `fixture`, `state`, `main`, `edit`; jerarquía, ubicaciones ocupadas, segunda sesión y persistencia. |
| R `development/server/tests/test_rack_variants_gui.py` | `canonical`, `new_sql_rows`, `main`; preset y columnas. Sólo `canonical` se ejecutó en memoria por AST. |
| R `development/server/tests/test_duplicate_variants_gui.py` | `assert_sql_variants`; expected de filas originales+mapas, IDs disjuntos, atributos/extremos y tiempo nuevo de cable. Lectura, sin ejecución propia. |
| R `development/server/tests/test_order_variants_gui.py` | `assert_order_sql`, `main`; nueve tablas, UUID/metadatos/cables y movimiento. La función pura se sometió a cinco mutaciones propias en memoria. |
| R `development/server/tests/test_delete_impact_variants_gui.py` | `deleted_inventory`, `audit_counts`, `main`, barrerasSQL; derivación desde pertenencias originales y cable protegido. La función pura se ejecutó con una semilla propia en memoria. |
| `docs/QA-CASOS-WASCAR.json` | 189 IDs distintos al preflight, QA118/121/122/123 planned y guiones previos. Huellas semánticas por caso en `QA-ANTES.json`, sin resultados personales. |
| R `development/server/tests/test_i04_room_final_gui.py`, `scenarios/room-navigation.diff`, `room-adapter.json` | `visible_browser`; añade apertura/espera de la navegación real EN/DE/ES, sin cambiar las expectativas del traslado. |
| ROOT/R `tools/windows/Qa-I04.py` | `safe_directory`, `verify_candidate`, `validate_config`, `load`, `prepare`, `artifact_directory`, `bind_base`, `open_qa`, `main`; separación del laboratorio y guardas por scope, perfiles, ruta, runtime y 77 archivos. Cuatro funciones puras comprobadas por AST con configuraciones ficticias; no se ejecuta la entrada por el revisor. |
| ROOT/R `tools/windows/Qa-Local.py` | `healthy`, `owns_listener`, `ready`, `control`, `serve`, `running`, `main`; reutilización de bloqueo/supervisor/JobObject/pg_ctl por directorio propio; el original permanece intacto. |
| ROOT/R `tools/tests/test_i04_manual_qa.py` | `EntryGuards`; revisión de pruebas del autor y de las fronteras entre mocks y arranque real. No se repite esta suite. |
| ROOT/R `tools/build_i04_qa_guide.py`, `docs/QA-I04-LOCAL.json`, `GUIA-QA-I04.html` | `render`; ocho casos, escape de textos, disponibilidad propia, nombres de controles corregidos, generación exacta y enlaces. Sólo `render` puro se ejecuta por AST. |
| ROOT/R `ABRIR-QA-I04.cmd`, `DETENER-QA-I04.cmd` | Entradas start/open/stop con rutas explícitas; revisión estática, sin ejecutarlas. |
| `ESCENARIOS.json`, `FUENTES-EJECUTADAS.json`, `INTENTOS.json` y `scenarios/*-receipt.json`, `*-invocation.json`, `*-browser.json` | Nueve focos, bytes de fuentes/artefactos, adaptaciones, resultados, negativos, segunda cuenta/recarga/reinicio y distinción de fallos de observador. Cotejo automatizado propio en `check_receipts.py`; ejecuciones funcionales del autor. |
| `qa-entry/lifecycle.json`, `runtime.json`, `write/resume-browser.json`, `write/resume-sql.json`, `source-pins.json`, `receipt.txt` y salidas unitarias | Arranque/parada/reanudación propios, cuatro roles, runtime sin DDL, tabla/SQL/marker persistente y frontera open visible mockeado. No se leen configuraciones/credenciales privadas del laboratorio. |
| `screens/rack-edited.png`, `screens/customer-identity.png` | Inspección visual propia de capturas sintéticas: nombres HTML/Unicode como texto, equipo de catálogo, clientes separados y GUI existente. No prueba manual nueva en vivo ni comparación píxel a píxel RC9. |

La baseline privada se consulta sólo para cotejar hashes/rutas permitidas; no se copia, modifica ni publica su contenido. No se leyeron credenciales ni logs privados de autenticación. La existencia de los antecedentes I04.01–05 se comprobó sin convertirlos en pruebas nuevas.
