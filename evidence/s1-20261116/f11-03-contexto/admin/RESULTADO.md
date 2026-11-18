# F11.03 · lifecycle de administración

16.11.2026. Subtarea del coordinador sobre el worktree privado autorizado. Implementación pendiente de revisión independiente e integración del coordinador; no acredita ledger ni cambia porcentaje.

## Investigación y decisión

Se reutiliza el scope capturado de `AdminUsers.jsx` y los adaptadores/journals existentes. La documentación primaria [React useEffect](https://react.dev/reference/react/useEffect), consultada el16.11.2026, confirma cleanup al cambiar dependencias y al desmontar y la necesidad de impedir resultados de esperas anteriores. La documentación consultada muestra React19.3; no implica actualizar la versión aprobada del proyecto. No se copia código externo, añade biblioteca, instala dependencia ni modifica locks/licencias. Esbuild0.25.10 existente sólo se usa para parsear los tres JSX en memoria.

Hipótesis contrastada: `live.current` y `locked.current` compartidos sobreviven al cambio de actor. Al regresar A→B→A, el `live` antiguo vuelve a true y la continuación anterior puede despachar, aplicar o desbloquear la vista nueva. `journal.write` carecía de barrera antes del primer POST; `confirmed` eliminaba el diario antes de comprobar vigencia; `login`, `refresh` y consulta de sesiones tenían efectos tardíos sin protección suficiente.

## Archivos y símbolos

Modificados únicamente:

- `development/frontend/src/AdminUserPassword.jsx`: `AdminUserPassword`, `scopeRef`, `scope`, `sameScope`, `current`, `locked`, `load`, efecto de lectura, `confirmed`, `run`, `refresh`, `login`.
- `development/frontend/src/AdminUserState.jsx`: mismos símbolos de lifecycle, junto con reset de `stateDirty` al cambiar scope.
- `development/frontend/src/AdminUserSessions.jsx`: mismos símbolos, más callback real de `data-session-select`.
- `development/frontend/tests/admin-actor-lifecycle.test.mjs`: arnés de prefijos/efectos/callbacks reales con hooks, diario y adaptadores como seams declarados.
- Esta carpeta de evidencia propia.

Consultados sin editar: `AdminUsers.jsx` (`scopeRef`, `current`, `reauthenticate`), `AdminSectionNavigation.jsx` (`useAdminSelectionGuard`), `admin-user-password.ts` (`resetUserPassword`, `passwordStatus`, `cancelPassword`, `passwordJournal`), `admin-user-state.ts` y `admin-user-sessions.ts` y sus suites; `reauthentication-families.test.mjs`, `package.json`; `AGENTS.md`, briefing/continuidad, planF1103, documentos de inicio/contrato/mapa/aceptación/hoja de ruta y procedimiento de investigación/equipo.

## Hallazgos corregidos

- **Alta / P1:** el diario escrito podía reanudar una acción administrativa abandonada antes del primer envío. Ahora se comprueba el scope y actor después del write durable; la intención queda recuperable y sin despacho obsoleto.
- **Media / P2:** resultados, errores, limpieza del diario/UI y desbloqueos antiguos podían afectar la nueva vista A→B→A o API sustituta. Cada scope tiene su bloqueo y las continuaciones comprueban identidad del scope capturado antes de aplicar, limpiar o notificar `onChanged`.
- **Media / P2:** login tardío podía recargar o ejecutar logout de una identidad distinta fuera de su scope. Se comprueba el scope antes de cualquier continuación; el finally de logout tampoco borra los campos de la API después de cambiar de scope. Un segundo negativo detectó que un logout fallido podía limpiar credenciales nuevas sobre la misma instancia sin cambiar el scope visual; la limpieza manual también exige el actor/CSRF capturados antes de ese logout. La API del coordinador ya protege su propia limpieza mediante generación de autenticación; no se modificó aquí.

El scope se renueva por actor o instancia API. El layout limpia los campos de la vista previa y el efecto de lectura incluye ambas dependencias. Los mensajes EN/DE/ES y JSX visual se conservan; sólo cambia el callback de consulta de sesiones. Ningún password entra en el diario ni se alteran sus contenidos, claves o contrato.

## Pruebas ejecutadas

Windows / PowerShell, Nodev24.21.0 local fijado por el coordinador.

1. Antes de editar producto: `node --test development/frontend/tests/admin-actor-lifecycle.test.mjs` → **50casos:47fallos esperados de comportamiento y3positivos PASS**, exit1. Los fallos reproducen envío tras salir, callback/journal tardíos, login fuera de scope, desbloqueo y notificación de otro scope. Log privado `C:/RackClick_SVR/.local/f1103-20261116/admin-red.log`.
2. Primera corrección: misma orden → **50/50PASS**, exit0; `admin-green-01.log` privado.
3. Ampliación de ramas de consulta/cancelación, almacenamiento fallido y logout que ya comenzó: `node --test development/frontend/tests/admin-actor-lifecycle.test.mjs development/frontend/tests/admin-user-password.test.mjs development/frontend/tests/admin-user-state.test.mjs development/frontend/tests/admin-user-sessions.test.mjs` → **128/128PASS**, exit0:62casos nuevos de lifecycle y66existentes de adaptadores. Log privado `admin-final.log`.
4. Aviso posterior del coordinador sobre la protección de `api.logout`: negativo `--test-name-pattern 'failed old logout'` → **0/3PASS,3fallos esperados**, exit1 (`admin-logout-red.log`). Tras condicionar la limpieza manual al actor/CSRF original, se repite la orden conjunta anterior porque hubo nuevo cambio de producto → **131/131PASS**, exit0:65lifecycle y66adaptadores (`admin-final-02.log`). No se repite la regresión global.
5. Parseo completo en memoria de los tres JSX con `esbuild.transform(...,{loader:'jsx'})` existente → **3/3PASS**, exit0. No produce build ni cambia artefactos.
6. `git diff --check --` limitado a los tres JSX → exit0; diff propio en esta carpeta. Hashes before/after en `HASHES.json`.

Los casos ejecutan el código real de callbacks/efectos extraído, conservando sus cierres entre renders controlados. Cubren escritura durable→ABA/API/unmount antes del POST; lectura inicial tardía; login tardío correcto/ajeno/error; respuesta de operación, remove y reload tardíos; lock nuevo conservado; check sin resultado/cancelación; consultas de sesiones y positivos de confirmación vigente.

## Límites y siguiente paso

No se ejecutaron React/DOM real, Edge, IndexedDB real, red/HTTP real, PostgreSQL, backend, MFA de navegador, build completo, suite global, VM/D/SCM, instalación, paquetes, QA de Wascar ni revisión independiente. Los adaptadores existentes sí se ejecutaron contra su fetch simulado; no demuestra persistencia o concurrencia real. El arnés de hooks controla los cambios de scope y no certifica el scheduler de React ni StrictMode. Los logs privados contienen sólo fixtures sintéticos y no se copian a publicación.

Coordinador: compatibilizar seam F11.02, revisar independientemente e integrar en su verificación pertinente. Los contratos/journals y las fuentes fuera de la propiedad asignada no se modificaron en esta subtarea. La continuidad, QA, changelog, métrica y el cierre conjunto corresponden al coordinador.
