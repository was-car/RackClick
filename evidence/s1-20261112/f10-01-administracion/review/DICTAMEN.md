# Dictamen independiente · paso34/F-10.01

12.11.2026. Revisor distinto del autor. Worktree `C:\RackClick_SVR\.local\github-installable-20261112\worktree`, producto/base `25c6226e0c82696e496e483e506035cd7cade4fa`; metadatos anteriores F0905 conservados. Propiedad de este revisor: este dictamen y auxiliares privados `C:\RackClick_SVR\.local\f1001-review`. Sin editar producto, ledger, pruebas ajenas, QA personal o instalaciones; sin MSBuild propio, VM/D, cuentas Windows, SCM, commits o publicación.

## Dictamen y crédito

**Favorable al cierre técnico exclusivo de F-10.01 y a la conciliación formal v4 explicada.** No se encontraron hallazgos nuevos P1/P2 bloqueantes en el alcance revisado. La API/panel ya implementados cubren activar/desactivar/restablecer con autorización vigente, reautenticación, revisión/idempotencia, auditoría, revocación y protección del último administrador. Las dos pruebas añadidas amplían cobertura del comportamiento existente y pasaron sin cambios funcionales.

La conciliación v4 **no concede puntos**. Tras aplicar su fingerprint correcto, únicamente F-10.01 puede pasar pending→done por su **1/2 existente**: `2279/84 → 2321/84 = 27,630952…`,27,13→27,63/100 del cierre restante. F-10.02–.05 y los hitos completos del módulo permanecen pendientes. No es porcentaje global nuevo, aceptación instalada o adopción de Wascar. Este revisor no ejecuta esa actualización contable.

## Política y versión del ledger

Se contrastó la decisión confirmada29.10 con `CONCILIACION-F10-GRACIA45-V4.md`, `REBASE.json`, la copia íntegra `baseline-v3/PLAN-CIERRE-RACKCLICK.json` y la propuesta privada del coordinador.

Comprobaciones propias por lectura/cálculo, exit0:

- Snapshotv3 exacto SHA256 `81927b335719aa7d891b18cfb3c1c5c4a88210bc820a51e045a41e1122137162`, idéntico al ledger vigente antes de conciliar. No se aplicó v4 durante la revisión.
- Fingerprintv3 recalculado: `9ef507b41abc2c8cab58e38bf345c4a4f30dd48a8a156b0d1d4ebd7ea45be974`.
- Fingerprintv4 recalculado: `e7a85f3f5f95421bed4b4aecd190a2190910634be52f2208d3d8f59b101ae9ee`, coincide con REBASE.
- Cambios congelados exactamente en **F10/title, F10/closure, F10.03/text y F10.04/text**. Todos los demás campos congelados,53resultados/280checkpoints/100puntos, IDs, pesos, dependencias, estados, hitos y revisión final exigida permanecen iguales. Validación con `progress_report.scope_fingerprint/validate` y comparación individual propia; crédito antes/después del rebase `2279/84`.

El JSON privado de propuesta aún almacenaba el fingerprintv3, aunque su cálculo y REBASE ya daban v4. La primera aserción propia detectó esa diferencia de borrador; se verificó la causa y se ajustó **sólo en memoria** para validar la propuesta completa. Al aplicarla, el coordinador debe persistir el fingerprintv4 calculado, conservando el snapshotv3. No se trata de un defecto de producto ni de otra decisión de política.

Los cuatro textos propuestos corrigen la incompatibilidad real con una decisión vigente:45días desde creación/activación persistida para lectores/técnicos/administradores de cliente; desactivar no reinicia plazo; exención propia por **ambas capacidades globales**. No eliminan reautenticación, MFA administrativo, negativos, recuperación pending ni protección de la última cuenta. No se redefine una excepción temporal QA como permiso general ni se vuelve a solicitar custodia/política ya confirmadas.

## Código y contrato contrastados

- `MfaAccountEndpoints.MapMfaAccounts`: rutas propias y de usuario seleccionado para estado, enable/disable/reset y recuperación de recibo. Mutaciones con actor coincidente, CSRF/Origin del pipeline, If-Match y UUID de idempotencia. La ruta administrativa rechaza el uso sobre la propia cuenta; no sustituye la ruta con contraseña.
- `PostgresStore.ChangeMfaAccount`, `RequireMfaManagementActor`, `MfaSessionVerified`, `MfaAccountState`: administración ajena exige `security.manage` global y sesión MFA completada; la lectura administrativa del estado exige su capacidad, sin conceder acción sensible por conocer ese estado. La operación propia exige contraseña vigente y, con factor activo, sesión MFA. Autoridad y usuario se revalidan después de locks.
- LockOperation/Systemhaus/usuario, digest ligado a acción/destino/revisión y replay exacto preceden a otra escritura. Auditoría y recibo comparten transacción con política/factor/sesiones/desafíos/códigos. No hay semilla, QR, contraseña ni ciphertext en el estado/recibo/auditoría públicos. Reset propio revoca la sesión que acaba de ejecutar y pide iniciar sesión/enrolar de nuevo; su recibo no concede API.
- `MfaAccountState`, `MfaGraceEnforcement`, `PostgresStore.Authentication`: deadline persistido por creación/activación, flags del servidor y gracia intacta al desactivar. La exención no se deriva del nombre de grupo ni de concesiones de cliente. `enrollment_pending` bloquea desactivar incluso con sesión autorizada/global exento. Activar MFA propio voluntario no exige una capacidad administrativa global.
- `MfaAccountPanel`, `MfaReminder`, adaptador `mfa-account.ts`: acciones controladas por flags del servidor, confirmación y contraseña propia; diario durable sólo con intención pública, revisión/actor/usuario/UUID; consulta de resultado sin asumir cancelación por `notRecorded`; secretos de setup en el formulario privado de enrolamiento. Nombres se presentan como datos React. El callback propio fuerza reautenticación después de su commit nuevo; un recibo histórico recuperado no cierra una sesión nueva ya válida.
- `AdminUsers`/`ServerApp` actuales: usuario seleccionado y encaje del panel dentro del fieldset de Administración/recarga de inventario; se cotejó ese encaje con el Browser actual. La gestión de factor no elimina cuentas ni concesiones. Los casos de último administrador comprueban autoridad conservada, recuperación y que disable no cancela pending; ello no prohíbe al global desactivar su propio factor activo conforme a Wascar.

Se leyeron los dos Facts de `MfaAdministrationClosureTests`: rechazo de contraseña sin cambios, reset propio con revocación/plazo/pending y login sólo enroll; y disable administrativo de otra cuenta durante gracia con fechas iguales, revocación, recibo idéntico, una operación/auditoría y login password-only permitido por la gracia restante. La ausencia de un negativo nuevo de sesión no verificada no se confunde con falta de cobertura: está en los14casos existentes/3HTTP revisados.

## Pruebas actuales: atribución separada

**Del implementador, salidas actuales leídas y contrastadas:**

| Ejecución | Resultado y alcance |
| --- | --- |
| Compilación Quality Release | Exit0, `BuildProjectReferences=false`; no recompila servidor/frontend. Binlog privado. |
| Foco PostgreSQL | **24/24PASS,0omitidos**:14 `MfaAccountManagementTests` +3HTTP +5 `MfaLastAdministratorRecoveryTests` +2nuevos. Las dos nuevas ya están dentro de24. |
| Node | **66/66PASS,0omitidos**. Se verificaron las estadísticas reales del log: el campo inicial `passedLine:[]` era una extracción incompleta del formato de Node, no falta de resultados ni otra ejecución. |
| Edge/Kestrel/PG | **1/1PASS con8checks**,0excepcionesJS. Gracia35, EN/DE/ES y exención; activación propia/enrolamiento, recibo histórico, administración del destino, reset y TOTP siguiente. Proveedor sintético sólo DI; transporte y PostgreSQL reales. |

Se comprobaron los hashes de los dos TRX actuales contra `PRUEBAS.json` y el cierre de ambos clústeres del autor. Se leyeron `RESULTADOS.md`, `MATRIZ-CRITERIO.md`, `REUTILIZACION.json`, `FUENTES.json`, PRUEBAS y paso34 antes de este dictamen. Las378pruebas anteriores no se ejecutaron aquí ni se acreditan como actuales.

**Repetición realmente ejecutada por este revisor:** **2/2PASS,0omitidos** de `MfaAdministrationClosureTests`, mediante VSTest directo sobre la DLL ya compilada. PostgreSQL17.11 en clúster NUEVO propio, cada fixture con base/owner/runtime separados; clúster detenido al terminar. No se ejecutó otro build, las24completas, Node o Browser por el revisor.

Comando: `C:\Python312\python.exe -X utf8 -B C:\RackClick_SVR\.local\f1001-review\run_two.py`. El auxiliar invoca `dotnet vstest` con filtro exclusivo de esa clase y ResultDirectory privado, sin MSBuild. Evidencia propia: `two-sanitized.json`, `two.trx`, `execution.private.log`; credenciales sólo en entorno/archivos privados, con DACL restrictiva. No se publica su conexión. Binarios idénticos antes/después y ningún servicio/cuenta Windows o instalación existente afectado. Los factores de estos dos casos usan metadatos del fixture; no acreditan DPAPI o SID de servicio.

## Fallos conservados y ajuste del guion

Los dos primeros Browser son **0/1FAIL**, con cuatro checks previos y sin POST administrativo. El segundo diagnóstico midió botón con `.disabled=false` pero `matches(':disabled')=true`, fieldset deshabilitado y carga de inventario en curso. Se leyó el diff: tres esperas pasan a la condición efectiva más estricta `matches(':disabled')`; diagnóstico añadido sólo de booleanos/estados. No se eliminó una aserción funcional, no se cambió el producto, reloj/límite ni se añadió un reintento POST. La pausa62s del escenario se conserva.

La tercera corrida terminó1/1PASS/8checks con los mismos binarios. Los dos fallos no se borran ni se convierten retrospectivamente en positivos. El motivo medido es de sincronización del arnés con el fieldset padre, no una implementación nueva de administración MFA.

## Invariancia, identidad y límites

Comprobación propia de `FUENTES/REUTILIZACION`: **7componentes exactos contra F0804** (gestión, endpoints, gracia, autenticación, panel, HTTP y último administrador) y **adaptador exacto contra65156d4**. Las10entradas del manifiesto actual coinciden por SHA. `git diff --name-only HEAD` sobre servidor/frontend de producto y SQL: vacío. Sólo se añaden los dos Facts y se modifica el guion Browser dentro de los cambios de código de esta tanda. Los metadatos F0905 concurrentes no se revirtieron.

- Servidor actual: `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`.
- DLL de pruebas: `1a08e27c0106a3bd7c916cc228969ebf92a09b7bce045db9230c78d205ec696d`.
- Nueva clase: `160ee43b89f0fc1606cc1c12be7480448ee1dcba00841468452bf5444bb643c7`.
- Guion Browser final: `fb34c0061ca2fb774db2653a859b60829ceb21822950054780b778d266a6d8ae`.

No se acredita una instalación nueva20, ejecución bajo SID real, secretos/almacén DPAPI de producción, custodia, actualización de D, matriz completa de concurrencia/revocación de F10.02, transición/enforcement completos F10.03/.04 ni aceptación del módulo F10.05. Los resultados de laboratorio y el uso previo de MFA por Wascar no sustituyen esa QA.

Sin nuevos bloqueantes dentro de F-10.01. Tras la conciliación explicada y el crédito exclusivo indicado, el siguiente trabajo es35/F-10.02 con su propia revisión, manteniendo los demás pendientes y resultados de Wascar intactos.
