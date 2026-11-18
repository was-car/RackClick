# Revisión independiente · paso 40 / F-11.02

16.11.2026. **Favorable para el criterio técnico F-11.02.** Las dos observaciones de esta revisión fueron corregidas por el implementador y verificadas; no quedan hallazgos abiertos en el cambio acotado. No cierra F11 completo, F11.03 ni la aceptación nativa20 y no modifica ledger o porcentaje.

Revisor distinto del implementador. Trabajo de lectura y evidencia aislada en `.local/github-installable-20261112/worktree`; producto, servicios, DB, VM, instalaciones, commits y push sin intervención del revisor. El dictamen39 sellado conserva SHA256 `1938bbec5d8d1b9d943fc375720184e67e21181e56bfe7aa50d6fe816bd4c47d`.

## Archivos y símbolos consultados

- `AGENTS.md`, `docs/BRIEFING-MAESTRO.md` y marco S1 ya leídos; encargo específico `docs/PLAN-F1102-REAUTENTICACION-FAMILIAS.md` y `MATRIZ-FAMILIAS.md` de este lote.
- `development/frontend/src/AdminUsers.jsx` completo: `scopeRef`, `scope`, `current`, `requestLock`, `load`, `reportError`, efectos de reset/carga, `save`, `recover`, `reauthenticate` (75–92), formulario de autenticación (94), bloqueo del fieldset y formulario de alta (97).
- Trece entradas de reauth: `ServerApp.jsx/NameDialog.reauthenticate`, `OperationDialog.jsx/authenticate`, `AdminUsers.jsx/reauthenticate`, `AdminUserPassword.jsx/login`, `AdminUserState.jsx/login`, `AdminUserSessions.jsx/login`, `InventoryCatalogFavorites.jsx/authenticate`, `InventoryPrivateTemplates.jsx/authenticate`, `InventoryPrivateTemplateEditor.jsx/authenticate`, `InventorySharedTemplates.jsx/authenticate`, `UserPreferences.jsx/authenticate`, `UserPortColors.jsx/authenticate`, `UserCategoryColors.jsx/authenticate`. Consulta de los callbacks, guardas y contexto pertinente, sin declarar auditoría integral de todos esos componentes.
- `api.ts`: contrato común de login/MFA revisado en39. Comprobación fresca de hashes: los doce archivos de callbacks existentes y `api.ts` son idénticos a sus copias `f1102-20261116/before`; sólo `AdminUsers.jsx` cambia como producto en este lote.
- `admin-users.ts`: `UserDraft`, validación exacta de claves de diario, `userJournal`, `readUsers`, `createUser`, `userStatus`, `cancelUser`. `AdminInventoryData.jsx`/`admin-inventory-data.ts`: bloqueo comunicado al padre, `securityKey`, `scope`, carga inicial y `inventoryDataAllowed`, consultados para delimitar fallos del arnés.
- Servidor: `AdminUsers.cs/RequireSecurity` (23–27), `ReadUsers` (29–41), `UserCreationStatus`; `Program.cs` ruta GET de usuarios. `MfaBrowserGuiTests.cs`: ambos Facts y `RunScenario`, laboratorio/selección de frontend. Nuevos `reauthentication-families.test.mjs`, `browser-mfa-reauthentication.mjs`; lectores de evidencia listados abajo.

## Hallazgos y cierre

| Gravedad | Hallazgo | Estado y evidencia |
|---|---|---|
| Media | La nueva entrada comprobaba identidad distinta y hacía logout antes de comprobar si su scope seguía vivo; una finalización fuera de contexto podía cerrar/limpiar esa otra identidad. | **Corregido:** `AdminUsers.jsx:82` comprueba scope/live inmediatamente después del await y antes del logout. Sonda propia inicial4 PASS/1 FAIL; actual6/6. La reproducción usa callback real y login diferido como seam; no demuestra bypass de MFA o explotación en producción. |
| Baja | El reset por cambio de actor/API limpiaba la contraseña de alta pero omitía el nuevo estado separado `reauthPassword`. La pantalla no tiene key por actor en `ServerApp`. | **Corregido:** `AdminUsers.jsx:54` limpia también `reauthPassword`. Verificado ejecutando el cuerpo real del efecto extraído. La omisión se detectó por lectura; el implementador reprodujo ambos negativos39 PASS/2 FAIL y agregó sus regresiones. No se afirma que la contraseña se persistiera o filtrara fuera del proceso. |

El defecto funcional de partida era la ausencia de entrada local de reauth en alta, reproducida en las fuentes anteriores. La solución conserva la contraseña del operador separada de la del usuario nuevo, limpia ambas antes de esperar (`79`), espera `api.login`/MFA, exige el actor original, relee el diario y la lista protegida y no llama a `createUser`, `userStatus` o `cancelUser` automáticamente. Sólo después pueden ejecutarse las acciones explícitas de consulta/reintento/cancelación.

La relectura no convierte el permiso capturado por la GUI en autoridad: `ReadUsers` exige sesión vigente y `security.manage` en el servidor, y limita la consulta al Systemhaus. El diario sólo admite actor/requestId/username/revision, sin contraseña. El bloqueo de petición se asigna/libera por su scope; se vuelven a comprobar contexto y actor después de las esperas de login/diario/carga. Los textos usan React y clases existentes EN/DE/ES.

## Pruebas propias ejecutadas

Windows, Node existente24.21.0; sin instalaciones. Logs/sondas privados bajo `.local/f1102-review-20261116/`; resumen sanitizado en `RESULTADOS-INDEPENDIENTES.json`.

| Comando/foco propio | Resultado |
|---|---|
| `node --test development/frontend/tests/reauthentication-families.test.mjs`, versión inicial | **39/39 PASS**, exit0, sin omitidas. |
| Copia privada del mismo test39 apuntando sólo las URLs de lectura a las fuentes fijas anteriores | **36 PASS/3 FAIL**, exit1 esperado, sólo alta sin entrada. No se modificó producto para obtener el rojo. |
| Cinco sondas independientes del callback nuevo, antes de corregir | **4 PASS/1 FAIL**, logout fuera de scope. Log inicial conservado. |
| Seis sondas independientes después de la corrección, incluido reset del secreto | **6/6 PASS**, exit0. Doble envío bloqueado; secretos limpiados antes de terminar login; scope inválido al iniciar, después de login y durante diario; identidad distinta fuera de scope; reset por actor/API. |
| Suite de familias actualizada con dos regresiones adicionales | **41/41 PASS**, exit0, sin omitidas. |
| `git diff --check` de archivos modificados inspeccionados | Correcto. |

Son cuerpos reales extraídos. En las41 pruebas se usa RackClickApi real202→verify→me; setters/lecturas/diario/scope son seams. Las sondas propias añaden también login diferido y efecto de reset extraído. Ninguno equivale a montar React o ejecutar PostgreSQL por cada familia. La forma anterior de AdminUsers tenía SHA256 `260f522e88e4b6f02a8585a738ad8fd27234427caef2e065e405cf97496855e5`; la final `4ad30aeae6d609b8e9a938d1633a40d6d699d5e486db22b204124c99c36d2fb2`.

## Ejecuciones ajenas contrastadas por lectura

- `EJECUCIONES.json` y `node-latest.json`: **94 archivos/1129 PASS/0 FAIL/0 omitidas**, regresión final. Incluye41 y24 casos de onboarding/recibo; no se suman otra vez. Build de Quality249cc298… con binlog privado y0 advertencias/errores; servidor768df75e… conservado. El revisor no ejecutó esta regresión ni compiló.
- `BROWSER-REFERENCE.json` e `INTENTOS-NAVEGADOR.json`: negativo válido sobre frontend39/cf25 en `browser-reference-6b38a9…`: `Timeout at local user creation reauth form`, tras intento original y consulta401. Los intentos anteriores fallaban al preparar el formulario y no demuestran ese defecto. El arnés cambió después en pasos posteriores a ese punto; no se presenta rojo y verde como el mismo archivo de arnés.
- `BROWSER-CORRECTED.json` y `NAVEGADOR-REAUTH.json`: **1 Fact nuevo PASS/3 comprobaciones**, ejecución `browser-corrected-8c070c…`: enrolamiento inicial; alta pendiente→401→MFA→mismo actor/contraseña vacía/sin alta automática→consulta y cancelación explícitas; preferencias con la misma secuencia y sin ajuste automático. PG17.11 nuevo y clúster propio detenido según recibo. La pérdida se provoca antes del commit; la invalidez de sesión se obtiene mediante logout real, no esperando su vencimiento por reloj.
- Verifiqué independientemente el SHA del manifiesto previo `cdb3248f9a423e35ed7d8a86ba282acc63925cee6a9641481f9150ec9985efde` y la igualdad actual de sus25 entradas, incluidas fuente final, runner, DLL, arnés y18 archivosfrontend. App final `9d62405299e167f941f693f8754a5329abfe120ab91ccd9b7614f37f4293d079`. Es contraste de hashes; no ejecución propia del navegador.
- `NAVEGADOR-REGRESION-LOGIN.json`: Fact original con seis comprobaciones PASS en la ejecución parcial0511, con igual frontend final/DLL y script original intacto. El Fact nuevo falló en esa ejecución. Se reutiliza únicamente el resultado original; **no hay una ejecución conjunta final de dos Facts verdes**.

Los fallos intermedios del arnés se conservan: carga inicial que repone username tras rellenarlo prematuramente; `.disabled` propio que no refleja fieldset deshabilitado, antes/después del cambio de CSRF; confirm nativo de cancelación sin handlerCDP. El manejador final acepta sólo la confirmación esperada después de un clic explícito y exige exactamente una. No se atribuyen esos intentos como PASS, bypass o cambios funcionales nuevos.

## Límites

No ejecuté DB, Edge, MSBuild, instalación, servicio, VM ni pruebas nativas. El navegador ajeno usa Kestrel HTTP loopback y proveedor sintético DI; no acredita TLS, DPAPI, SID/token del servicio, custodia externa o aceptación de Wascar. Sólo alta y preferencias tienen recorrido nuevo Edge; las demás familias tienen cobertura de callbacks y regresiones con sus límites declarados.

F11.03 conserva la matriz general de borradores, diario/recarga, operaciones inciertas, actores por operación y carreras A→B→A. Siguen allí la elegibilidad de edición durante la carga inicial y el foco `userStatus` sin guardia posterior en el adaptador, cuya UI `recover` sí comprueba `current()`. No se afirma un bypass demostrado por esas observaciones ni se cierran por analogía. QA182 queda planned; no hay habilitación de instalaciones ni adopción nativa20 por este dictamen.
