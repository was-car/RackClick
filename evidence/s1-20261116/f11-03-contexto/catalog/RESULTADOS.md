# F11.03 · catálogo y continuidad del diario

16.11.2026. Encargo acotado del coordinador: cuatro hooks de catálogo y un arnés nuevo. Sin cambios en API, backend, dependencias, GUI, instalaciones o metadatos globales. Revisión independiente y cierre global a cargo del coordinador.

## Investigación anterior al cambio

Se leyó `AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, `docs/PLAN-F1103-BORRADORES-Y-SESIONES.md`, `docs/EQUIPO-Y-SKILLS.md`, continuidad y contratos iniciales pertinentes; estado Git concurrente inspeccionado. Reutilizados los arneses de slots/cleanup de `catalog-favorites.test.mjs`, `private-templates.test.mjs`, `shared-templates.test.mjs` y `private-template-configurations.test.mjs`. Patrón local de retorno tras escribir diario y de `finish`: `useSharedTemplates` y `useConfigurationRequests`.

Fuentes primarias consultadas el16.11.2026: [React useEffect](https://react.dev/reference/react/useEffect), limpieza al cambiar dependencias/unmount y descarte de respuestas tardías; [MDN IDBTransaction](https://developer.mozilla.org/en-US/docs/Web/API/IDBTransaction), frontera asíncrona de transacción/commit. Se conserva React/dependencias fijados; Node local24.21.0. No se copia código externo ni se añade biblioteca: adaptación mínima de guardias existentes, sin nueva licencia/runtime. No se interpreta cleanup o aborto como prueba de rollback.

## Negativo ejecutado antes de producto

Comando: `C:/RackClick_SVR/.local/node-v24.21.0-win-x64/node.exe --test development/frontend/tests/catalog-journal-lifecycle.test.mjs`.

Resultado inicial:52 tests,14PASS/38FAIL,0omitidos. Log privado completo: `.local/f1103-catalog/red.log` del worktree. Advertencia previa de Node `MODULE_TYPELESS_PACKAGE_JSON` conservada; no se cambia `package.json`.

- P1: favoritas/privadas enviaban después de un write diferido al salir de la vista (unmount, cliente, A→B→A). El diario conservado precede al envío; salir de contexto no autoriza continuarlo.
- P1: los cuatro callbacks de autenticación cerraban/limpiaban una identidad completada después de quedar fuera del scope de su vista.
- P2: favoritas/privadas/compartidas aplicaban el resultado del read de diario de reauth después de salir de contexto, con setters/GET obsoletos.
- P2: las cuatro generaciones de scope dependían de actor/cliente pero omitían la identidad del objeto API; en compartidas permitió además continuar el POST en el reemplazo de API. Configuración ya abortaba ese POST; su lectura de reauth seguía afectada.

## Seams y límites

Se ejecuta fuente real completa del hook extraída sin reescribir sus callbacks, builders/validadores/adaptadores reales y `RackClickApi.request` real. Se controlan slots/setters/effect cleanup de React, promesa del diario y resolución de login; fetch usa DTO completos y pérdida de respuesta controlada. No es React montado, IndexedDB real, MFA, navegador, PostgreSQL, TLS, DPAPI ni instalación Windows. No se declara bypass de servidor. La intención original se comprueba por valor completo, clave de idempotencia, revisión, body y ausencia de eliminación/envío/callback tardío. En configuración el diario compacto no recibe blueprint/body.

## Archivos y símbolos consultados/cambiados

| Archivo en development/frontend | Símbolos y cambio |
| --- | --- |
| `src/InventoryCatalogFavorites.jsx` | `useCatalogFavorites`, `toggle`, `finish`, `authenticate`, `scope/current/sameScope`: API integra generación; barrera tras journal write y antes de aplicar/limpiar receipt/conflicto; reauth comprueba scope antes de logout y después de cada espera pertinente. |
| `src/InventoryPrivateTemplates.jsx` | `usePrivateTemplates`, `mutate`, `finish`, `authenticate`, `scope/current/sameScope`: mismas barreras; la intención completa original permanece para reconciliación explícita. |
| `src/InventorySharedTemplates.jsx` | `useSharedTemplates`, `authenticate`, `scope`: patrón prePOST/finish existente conservado, se añade API a generación y guardias de autenticación. |
| `src/InventoryPrivateTemplateEditor.jsx` | `useConfigurationRequests`, `authenticate`, `scope`: generación por API y guardias de autenticación; `save`/diario compacto/blueprint efímero existentes se reutilizan. |
| `tests/catalog-journal-lifecycle.test.mjs` | Nuevo arnés real de los cuatro hooks:124casos. Esperas controladas en write, receipt, conflicto, refresh, login, logout y journal de reauth. |
| `tests/private-template-rename.test.mjs` | Ajuste adicional asignado expresamente por el coordinador: `rename hook...`: ya exige3lecturas tras receipt viejo y resuelve la lectura vigente en índice3. Conserva aserciones de intención, revisión y bloqueo de la solicitud actual. |

Contratos leídos/reutilizados sin modificar: `catalog-favorites.ts` (`prepareFavorite`, `setCatalogFavorite`, `readCatalogFavorites`); `private-templates.ts` (`preparePrivateTemplate`, `mutatePrivateTemplate`, `readPrivateTemplates`); `shared-templates.ts` (`prepareSharedTemplate`, `mutateSharedTemplate`, `readSharedTemplates`); `private-template-configurations.ts` (`prepareConfiguration`, `createConfiguration`); `api.ts` (`RackClickApi.request`, `ApiError`, `logout`); pruebas anteriores de familias y `reauthentication-families.test.mjs`. API es propiedad concurrente del coordinador: sus cambios no se atribuyen a este lote.

## Negativos adicionales y correcciones

- P1: `finish` de favoritas/privadas, tras receipt confirmado fuera de vista, hacía GET obsoleto y eliminaba el diario. Ahora retorna y conserva la intención original; una confirmación tardía no aplica resultado a otra vista. Reproduce4modos por familia.
- P1: incluso dentro del mismo scope/API, otra autenticación durante el await de logout era limpiada después. Los cuatro handlers capturan el par actor/CSRF previo; sólo limpian si continúa ese par o ambos valores ya quedaron vacíos por su logout. Se probó actor distinto y mismo actor con CSRF nuevo. El par es efímero, nunca se registra en diario/evidencia.
- P2: conflicto412 tardío hacía limpieza/GET en favoritas/privadas fuera de contexto. Se reutiliza la condición `current()` ya presente en compartidas. Conflicto autoritativo se reconcilia explícitamente desde su vista vigente.
- Los controles de refresh tardío de configuración pasan con sus señales existentes; no se añadió código por analogía.

Primero se ampliaron negativos de88casos. `red-expanded.log`:23PASS/65FAIL incluía un timeout del arnés esperando crypto mediante100ticks demasiado breves. Se sustituyó por espera condicionada con deadline3s; `red-final.log`:24PASS/64FAIL reales antes de producto. El timeout no se atribuye al producto. La aplicación inicial por sustituciones tuvo aserciones de alcance que detuvieron el script; los verdes intermedios no se presentan como resultado final.

`conflict-red.log`:12casos,4PASS/8FAIL antes de la barrera de conflicto. `additional-red.log`:32casos,20PASS/12FAIL (incluye los16controles de refresh). `conflict-session-red.log`:20casos,4PASS/16FAIL antes de las guardias del par actor/CSRF. Son ejecuciones superpuestas, no suman cobertura independiente.

## Verificación final ejecutada

Primer conjunto pertinente:178tests,177PASS/1FAIL. Único fallo: `private-template-rename.test.mjs`, «rename hook never commits an A→B→A stale response or unlocks the current task; labels exist in three languages»: esperaba resolver un GET obsoleto que el nuevo guard ya impide. Se informó al coordinador, que asignó el ajuste acotado del arnés; no se retiraron sus aserciones funcionales.

Comando final (Node24.21.0, Windows/PowerShell, worktree autorizado):

```text
C:/RackClick_SVR/.local/node-v24.21.0-win-x64/node.exe --test --test-reporter=tap development/frontend/tests/catalog-journal-lifecycle.test.mjs development/frontend/tests/catalog-favorites.test.mjs development/frontend/tests/private-templates.test.mjs development/frontend/tests/shared-templates.test.mjs development/frontend/tests/private-template-configurations.test.mjs development/frontend/tests/private-template-rename.test.mjs development/frontend/tests/reauthentication-families.test.mjs
```

**214/214PASS,0FAIL,0omitidos**:124nuevos +90previos, siete archivos. Log privado completo `.local/f1103-catalog/regression-final.log`. Conserva advertencia existente `MODULE_TYPELESS_PACKAGE_JSON`, sin modificar paquetes. `git diff --check` focal: exit0. Diff acotado y hashes en `CAMBIOS.diff`/`HASHES.json`; éstos identifican los bytes al cierre, no un recibo de arranque de navegador. Los archivos de aplicación propios no cambiaron entre esa ejecución y el cierre.

No ejecutado aquí: regresión completa, build frontend/.NET, PostgreSQL, navegador/React montado, IndexedDB nativo, VM/SCM/D, instalación/paquetes, QA manual de Wascar, publicación/commit/push. Revisión por otra persona y acreditación de F11.03 pendientes del coordinador. Sin cambios al ledger ni porcentaje global: esta tanda no otorga crédito por sí sola.
