# Dictamen independiente · A-02 · pasos86–90

01.12.2026. Revisor distinto del autor: agente `a02_independent_review`. Encargo limitado a lectura de producto, auxiliares, pruebas y evidencia; única escritura de este revisor: este dictamen. No implementé las correcciones que reviso.

**FAVORABLE_TECNICO_A02_87_89_CON_LIMITES. A-02 permanece abierta.** La evidencia actual permite acreditar87–89 en el alcance técnico descrito.86 sigue en progreso y90 pendiente: Wascar confirmó que todavía no ha realizado el recorrido. Ni disponibilidad, ni este dictamen, ni un PASS automatizado constituyen su aceptación visual.

## Identidad y criterio

- Candidata completa51-A01-01, esquema51,79archivos:61servidor y18frontend. Verificación independiente de todos sus hashes mediante `verify_candidate`.
- Manifiesto `cb7ba29a212a77fed45b4a8c6a74cd07f446e3f5e9ec15bacf30474796c6f618`; DLL `7e5fab714915a74a972dfd94bb938706e8f18e074aea07a6da902abc1a0d1b80`; frontend `edbf01df528315d56f91a9318d90f60c71e46124f6ea58aa81952fa939c3191f`.
- Instancia ofrecida: `manual-qa-a02-23e0a158cf2347b28bdd4703036bb41c`, `http://127.0.0.1:51610`. La guía pública identifica los mismos valores y declara `ready=true`, `manualWascarAcceptance=false`.
- El ledger asigna al desarrollador preparar guiones/cuentas, corregir defectos y documentar disponibilidad; reserva a Wascar ejecutar/aceptar el recorrido visual y sus observaciones. Se conserva esa separación.
- Ratón y teclado son la entrada habitual confirmada para este ensayo. Voz N/A por esa decisión; no se atribuye voz ni lector de pantalla.

| Paso | Dictamen | Evidencia y límite |
|---|---|---|
|86 / A-02.01|`in_progress`, sin crédito|Guía, cuentas, homónimos, UUID y varios padres preparados; relaciones y efectivos probados técnicamente. Falta que Wascar recorra usuario→pertenencias→efectivos y ambos sentidos entre grupos.|
|87 / A-02.02|`done` técnico|`access/browser.json` y fuente ejecutada muestran el mismo navegador autenticado: formulario de rack abierto antes de retirar edición; rechazo del formulario y escritura403, lectura200 por la otra ruta; retirada final con GET/escritura404 y `/me`200. Recarga sin logout elimina cliente/rack de la vista. Ambas membresías restauradas y nombre del rack intacto. No promete borrar páginas/archivos ya recibidos ni push universal.|
|88 / A-02.03|`done` técnico acotado|Cuatro recorridos finales: relaciones, navegación, efectivos y lifecycle. Este último usa selección compartida visible, desactivación/reactivación, conflicto412 de reset, consulta/cancelación de intención anterior, reset nuevo, sesiones, alta de grupo y auditoría/detalle; navegación prueba alta de cuenta y persistencia. Versión/navegador y observaciones quedan registrados. No se declaran siete guiones históricos completos aprobados.|
|89 / A-02.04|`done` técnico acotado|EN/DE/ES y datos literales;390px sin overflow en los escenarios; Enter real en14destinos y Tab entre selectores; conservación de borradores durante navegación. Guía propia con namespace por scope/manifiesto/instancia, importación sin reemplazar conflictos y controles de observaciones diferidas. QA-PRESERVADA registra206casos anteriores exactos y cinco nuevosplanned. Esto no sustituye la valoración habitual de Wascar ni demuestra toda la interfaz sólo con teclado.|
|90 / A-02.05|`pending`, sin crédito|La revisión independiente está registrada, pero el cierre requiere la decisión visual y observaciones resueltas/aceptadas expresamente por Wascar. No se marca Pass humano.|

La conciliación de esos tres checkpoints autoriza matemáticamente `179/4 → 182/4 = 45,50/100` del cierre restante:111done/168pending/1in_progress. No constituye un porcentaje global nuevo del producto ni cierra el resultado A-02. El revisor no modificó el ledger ni sus pesos/textos.

## Hallazgos y resolución

1. **P2 corregido — pérdida de observación durante importación.** En `tools/build_a02_qa_guide.py`, el handler comprobaba `dirty` antes de `await file.text()`; una edición posterior podía ser borrada por `paint()`. Reproduje el fallo con el UI_SCRIPT real y DOM/storage en memoria: borrador no vacío→vacío mientras se anunciaba importación correcta. La versión final vuelve a comprobar el estado después del await y rechaza escrituras si otra pestaña cambió el snapshot guardado. Los focos de importación diferida, borrador y guardado externo pasan; no escribí resultados personales ni ejecuté navegador para reproducirlo.

2. **P2 corregido — apertura alternativa alcanzaba QA anterior.** `Qa-A02.py` interceptaba sólo `sys.argv[1]=='open'`. Reproduje en memoria que `--profile manual open` caía en `Qa-Local.main`; su rama antigua resuelve `GUIA-QA-WASCAR.html`. No ejecuté esa rama contra archivos reales. La versión final parsea primero `action`; reejecuté tres ordenaciones con fronteras sustituidas en memoria y las tres alcanzan únicamente la apertura A02.

3. **P3 corregido — marca sin resultado no cambiaba de idioma.** `translate()` actualiza ahora las marcas de casos sin registro, sin repintar ni perder el borrador. El foco nuevo pasa en la suite final de ocho pruebas.

4. **P3 de compatibilidad de pruebas, registrado.** Los guiones antiguos esperaban12destinos y subselectores de usuario editables; el producto actual tiene14destinos y una selección compartida. Las copias adaptadas esperan `:disabled`, usan `adminSelectedUser` y separan los POST de preferencia de idioma. Los intentos01–06 se conservan; no se convierten en defectos de producto ni en PASS. Lifecycle actual sustituye el intento de ejecutar recorridos antiguos incompatibles. Las fuentes históricas permanecen separadas de las copias ejecutadas.

5. **P3 de captura pendiente de contraste manual.** En `gui-final/relations/relations-en-390.png`, parte del título queda bajo la cabecera fija después del `scrollIntoView({block:'start'})` artificial del runner. El selector mantiene foco visible y los textos/UUID se ajustan. La imagen no demuestra por sí sola el mismo defecto en el recorrido habitual. Registrar la ubicación —Usuarios→Grupos→Relaciones,390px, Edge158.0.4370.45— para el contraste de Wascar; no justifica rediseñar RC9 ni afirmar que toda la legibilidad esté aceptada.

Los desajustes iniciales entre nombre del cliente/lector y guion se corrigieron: el nombre literal coincide; el seed concede lectura al lector sobre el cliente sintético. Se aclara que cg1 tiene dos grupos de usuarios como origen, mientras cg2 comparte cliente sin conceder acceso por sí solo. `FUENTES.json` distingue ya el hash inicial histórico de la entrada de su pin final; se añadió el recibo de efectivos `browser-windows.json`.

No queda P1/P2 abierto identificado en el alcance revisado. Esto no afirma ausencia universal de defectos.

## Archivos y símbolos consultados

R = `C:/RackClick_SVR/.local/github-installable-20261112/worktree`; ROOT = `C:/RackClick_SVR`. Se consultó contenido relevante de:

- Instrucciones y criterio: ROOT/`AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, `docs/CONTINUIDAD-CODEX.md`, `docs/INICIO-IMPLEMENTACION-S1.md`, `docs/PROGRESO-GLOBAL.md`; R/`docs/CONTRATO-SERVIDOR-v0.1.md`, `docs/MAPA-RC9-R3.md`, `docs/ACEPTACION.md`, `docs/EQUIPO-Y-SKILLS.md`, `development/server/README.md`, `docs/PLAN-A02-PASOS-086-090.md` y tarea exactaA-02 de `docs/PLAN-CIERRE-RACKCLICK.json` (`owners`, `closure`, `milestones`, `checkpoints`).
- Entrada: `tools/windows/Qa-A02.py` (`home_identity`, `safe_directory`, `verify_candidate`, `validate_config`, `load`, `seed`, `prepare`, `open_qa`, `bind_base`, `main`); `Qa-Local.py` (`ready`, `owns_listener`, `serve`, `main`); `qa_guide.py` (`guide_path`, `generate`); `ABRIR-QA-A02.cmd` y `DETENER-QA-A02.cmd`.
- Guía: `tools/build_a02_qa_guide.py` (`validate`, `render`, `a02CreateModel`/`checkRecord`/`parse`/`merge`, `translate`, `commit`, handler de importación); `docs/QA-A02-LOCAL.json`, `GUIA-QA-A02.html`, `tools/tests/test_a02_qa_guide.py` y `test_a02_entry.py`.
- Pruebas: `development/server/tests/test_a02_admin_gui.py` (`prepare_scenarios`, `administrative_durable`, `main`), fixture de `test_admin_group_relations_gui.py`; `browser-a02-access.mjs`, `browser-a02-lifecycle.mjs`, `browser-client-changes-support.mjs` (`CDP.field`, `click`, `runScenario`); focos de `browser-admin-group-relations`, `navigation`, `effective-permissions`, `state`, `password`, `sessions` y `audit`.
- Producto leído estáticamente: `AdminUsers.jsx` (`chooseUser`, `navigate`, foco y selección compartida), `AdminSectionNavigation.jsx` (`adminNavigationSections`, `AdminSelectionTarget`), `AdminGroupRelations.jsx` (`showGroup`, estado accesible y enlaces), `AdminGroupMembers.jsx`, `AdminEffectivePermissions.jsx`, `AdminUserState.jsx`, `AdminUserPassword.jsx`, `AdminUserSessions.jsx`, `AdminAudit.jsx` y reglas pertinentes de `server.css`. No los edité ni los recompilé.
- Evidencia final: `GUI-FINAL.json`, `gui/*/fixture.json`, recibos de navegador de relaciones/navegación/lifecycle/efectivos, `access/*`, `GUIA-PRUEBAS.json`, `FUENTES.json`, `QA-PRESERVADA.json`, `LAB-LIFECYCLE.json`, `RESULTADOS.md` y `REPRODUCIR.md`. Inspeccioné cuatro imágenes locales finales: navegación escritorio/móvil, relacionesEN390 y auditoría administrativa. No fue una sesión interactiva manual del revisor.

Se revisaron las [Web Interface Guidelines originales](https://raw.githubusercontent.com/vercel-labs/web-interface-guidelines/main/command.md), consultadas01.12.2026, como apoyo de labels/foco/teclado/overflow. No se adoptó biblioteca ni nuevo diseño.

## Qué ejecuté realmente

- Python3.12 con `-B`, Node24.21.0 privado: `python -X utf8 -B -m unittest tools.tests.test_a02_qa_guide -v`: **8/8PASS** finales. Primer intento anterior:2PASS/1FAIL porque Node no estaba en PATH; al indicar `RACKCLICK_NODE` pasó la suite de tres entonces vigente. No era fallo de producto. Las ampliaciones posteriores se reejecutaron tras las correcciones concretas.
- `python -X utf8 -B tools/build_a02_qa_guide.py --check`: **PASS**, cinco casos/tres idiomas, `ready=true`, ID de instancia correcto; sin escrituras de DB/resultados.
- Controles independientes en memoria sobre la entrada final `add7d05cef055a350db8e8cbae52c159e7c0d176ab397fc4b549da42059e0187`: configuración sintética válida; **15negativos rechazados** de ámbito/perfil/host/puertos/origen/base/pins/conexión/ruta; **tres ordenaciones** de apertura alcanzan la rama A02 propia. Se sustituyeron las fronteras de archivos/procesos: no se leyeron credenciales ni se inició PG/servicio.
- Verificación completa de79archivos de candidata;36sourcePins de `GUI-FINAL.json` coincidentes;12entradas de `FUENTES.json` con copia que coincide; hashes de los recibos de relaciones/navegación coinciden con `GUI-FINAL.json`.

## Evidencia ajena contrastada y límites

El coordinador ejecutó los cuatro recorridos finales Edge158.0.4370.45/Windows11/PostgreSQL17.11, el foco de acceso y stop/start propio. Revisé sus fuentes y recibos; **no los reejecuté**, ni ejecuté PostgreSQL, .NET, compilación, instalación, servicioWindows, VM, D o QA previa. Los laboratorios transitorios figuran detenidos; la entrada persistente queda en marcha para el recorrido humano. `LAB-LIFECYCLE.json` registra73tablas iguales tras reinicio; esa prueba no fue ejecutada por este revisor.

C1TCP15 y Quality59 de A01 se reutilizan con su atribución original; no son pruebas nuevas de A02. El recibo de efectivos es sólo caso1; lifecycle abre detalle de un evento, sin demostrar de nuevo todos los contextos/eventos históricos. Las exclusiones SQL de navegación se limitan a preferencia de idioma del actor, sus operaciones/auditoría y conservan el tema; no se afirma cero escrituras totales al cambiar idioma.

Las acciones de ratón automatizadas usan `.click()`/formularios y settersDOM; Enter/Tab se envían como teclas reales por CDP. No prueban hit-testing de puntero, todos los controles sólo con teclado, todos los tamaños/temas, WCAG completa ni habla de un lector. Las capturas son de datos sintéticos. El frontend permanece fijado; esto preserva su identidad, no certifica por sí solo toda la paridad visual RC9.

QA-PRESERVADA es el recibo del coordinador para los206casos previos; no abrí notas personales ni almacenamientos de Wascar para volver a comprobarlos. La guía usa una clave propia y no importa otros ámbitos/instancias/builds. No hay Pass manual creado por este revisor. HTTPloopback y MFA desactivado se limitan al laboratorio administrativo; no acreditan HTTPS, DPAPI, MFA nativo, despliegue o adopción instalada.

Próximo paso: Wascar abre `ABRIR-QA-A02.cmd`, realiza el recorrido y exporta sus observaciones/decisión identificadas por caso/build/instancia. Hasta entonces86y90 y la aceptación objetivo de A-02 permanecen abiertas.
