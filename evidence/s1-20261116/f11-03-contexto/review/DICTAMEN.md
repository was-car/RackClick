# Revisión independiente · paso41 / F-11.03

16.11.2026. **Favorable para el cierre técnico acotado F-11.03.** El hallazgo nuevo de esta revisión fue corregido por el coordinador y verificado. No quedan hallazgos abiertos reproducidos dentro del cambio revisado. No cierra F11.04/.05, todo F11 ni aceptación nativa20; no modifica ledger o porcentaje.

Revisor distinto de los implementadores. Sólo lectura de producto y escritura de evidencia propia/sondas privadas. Sin modificaciones de fuentes, builds, regresión global, DB, Edge, VM, QA, servicio, commits o publicación por el revisor. Los dictámenes39/40 permanecen separados. La revisión adicional de sincronización de dos fuentes raíz está en `ADENDA-RAIZ.md` y no certifica su GUI completa.

## Base, archivos y símbolos consultados

Se leyó `docs/PLAN-F1103-BORRADORES-Y-SESIONES.md`, resultados/diffs/hashes de `admin/` y `catalog/`, matriz de reutilización y evidencia final del coordinador. La comparación usa snapshots privados `f1103-20261116/before`, no el diff acumulado contra HEAD. Comprobé los once snapshots iniciales de producto contra `before.json`.

Fuentes en `development/frontend/src/`:

- `api.ts`: `request` (25–42), generación/actor/CSRF, `me`, `logout` (149–155), contrato común de autenticación. `admin-users.ts`: `userStatus`, guardia posterior al transporte. `inventory-api.ts`: `readPendingCommand` (51–69), autoridad e incertidumbre.
- `ServerApp.jsx`: `NameDialog`/scope, `submit`, `reauthenticate`, `rebase` (54–94); `forget`, `acceptIdentity`, `refreshJournal`, `reload`, `refresh`, `login`, `logout`, `committed` (131–178).
- `AdminUsers.jsx`: scope/lock, carga/diario, `reauthenticate` (75–92), limpieza posterior a logout (83), inputs y botón de alta (97).
- `AdminUserPassword.jsx`, `AdminUserState.jsx`, `AdminUserSessions.jsx`: `scopeRef`, `sameScope`, `current`, lock por scope, efectos, `load`, `confirmed`, `run`, `refresh`, `login`, callback real de consulta de sesiones.
- `InventoryCatalogFavorites.jsx/useCatalogFavorites`, `InventoryPrivateTemplates.jsx/usePrivateTemplates`, `InventorySharedTemplates.jsx/useSharedTemplates`, `InventoryPrivateTemplateEditor.jsx/useConfigurationRequests`: scope por API/actor/cliente, `task`, write→POST, `finish`, conflicto, `authenticate`, memoria y señal del configurador. Adaptadores/diarios de favoritos y plantillas, `pendingRecord` y contratos compactos pertinentes consultados sin editar.

Pruebas consultadas: `authentication-request-scope`, `foundation-auth-scope`, `admin-actor-lifecycle`, `catalog-journal-lifecycle`, `reauthentication-families`, `inventory-operation-status`; arnés `browser-auth-recovery-context.mjs` y `MfaBrowserGuiTests.cs/RunScenario`/nuevo Fact. También `RESULTADOS`, `MATRIZ-REUTILIZACION`, `EJECUCIONES`, `INTEGRIDAD`, `INTENTOS-NAVEGADOR` y los tres reportes concretos del navegador final.

`inventory-api.ts` previo no figuraba en la captura inicial: su base se reconstruyó deshaciendo exclusivamente el catch nuevo. Verifiqué igualdad con HEAD tras normalizar CRLF/LF, SHA256 `18a95180d450680bace1ec2aa92828001ae38ce2c4599e6d3b419ed5c2ca2c46`. No se presenta como un snapshot tomado antes. Los doce hashes actuales de producto constan en `RESULTADOS-INDEPENDIENTES.json`.

## Hallazgo nuevo y corrección

**Gravedad media, corregido.** La primera versión41 de `request`/`logout` distinguía generación y actor, pero omitía CSRF. Un `/me` concurrente podía observar otra cookie del mismo actor y actualizar `api.csrf` sin incrementar generación. Un logout anterior podía entonces limpiar la sesión nueva; una respuesta antigua de escritura podía entregarse como DTO vigente.

Lo reproduje con RackClickApi y `me()` reales, DTO completo, red simulada y respuesta diferida, sin asignar manualmente el nuevo estado: **1 PASS/2 FAIL** sobre api SHA256 `01e721b6…`. El control con CSRF idéntico pasaba. No se afirma un bypass del servidor ni una explotación observada en navegador.

El coordinador agregó CSRF a la captura y comprobación de `request` (26–30), y al guard final de `logout` (150–153). Verifiqué la corrección ejecutando las tres sondas junto a transporte y familias: **70/70 PASS**. La escritura obsoleta conserva `uncertain=true`; el logout no borra la identidad renovada. Los valores capturados son efímeros y no se incorporan al diario.

## Valoración del resto del cambio

Las barreras después de escritura durable impiden que una vista abandonada prosiga al POST. Los scopes por objeto API/actor/cliente y los locks propios separan A→B→A; las continuaciones comprobadas no aplican resultados, eliminan intenciones o desbloquean la nueva vista. NameDialog conserva la operación original después de incertidumbre, comprueba contexto antes del envío y evita aplicar commits tardíos. Las limpiezas manuales posteriores a logout también respetan el par actor/CSRF capturado, incluido AdminUsers.

`userStatus` verifica actor después de una implementación personalizada de transporte. La nueva frontera HTTP impide entregar DTO/error anterior tras cambio de generación, actor o CSRF. `readPendingCommand` promueve únicamente `actor_changed` a incertidumbre durante una consulta de escritura pendiente; mantiene sus validadores y no convierte `notRecorded` en cancelación. La reparación preserva el negativo existente en lugar de relajar la aserción.

Alta espera la restauración inicial mediante `!ready` en ambos inputs; ese diff no modifica la composición del panel. Los diarios conservan intención compacta, IDs/body/revisión originales permitidos; no se agregan contraseñas, TOTP ni blueprint al configurador persistido. No se introduce autoridad cliente ni cambio de política MFA/backend.

## Ejecuciones propias

Windows, Node24.21.0 existente. Logs bajo `.local/f1103-review-20261116/`; no se suman ejecuciones superpuestas como cobertura distinta.

| Ejecución | Resultado |
|---|---|
| Transporte20 + fundamento20 + lifecycle administrativo65 + catálogo124, primera fuente41 | **229/229 PASS**, sin omitidas, exit0. |
| Tres sondas independientes de renovación de mismo actor, antes de corregir | **1 PASS/2 FAIL**, exit1 esperado; control estable positivo. |
| Transporte actualizado24 + familias43 + tres sondas propias | **70/70 PASS**, sin omitidas, exit0. |
| `inventory-operation-status.test.mjs`, adaptador corregido | **9/9 PASS**, sin omitidas, exit0. |

El argumento proyectado `admin-user-recovery-scope.test.mjs` aún no existía al primer comando y no se cuenta como archivo ejecutado. Los tres negativos `userStatus` sí se ejecutaron dentro de transporte. La evidencia del plan se concilia con el navegador nuevo; no se inventa una suite adicional.

Los arneses ejecutan callbacks/efectos y adaptadores reales, con slots de React, esperas de diario/red/login y renders controlados como seams. No equivalen a React montado, IndexedDB real o PostgreSQL por cada familia. Conservé el rojo propio y no edité producto para conseguirlo. La advertencia ESM previa de Node no motivó cambios de dependencias.

## Recibos ajenos contrastados

- **Regresión final del coordinador: 98 archivos/1364 PASS/0 FAIL/0 omitidas.** Se leyó el recibo final; no fue ejecutada por el revisor. La primera regresión1363/1 y corrección de incertidumbre de inventario permanecen registradas.
- **Una ejecución final Edge/CDP + Kestrel + PostgreSQL17.11: 3/3 Facts PASS,14 comprobaciones**, sin omitidas; clúster propio detenido según recibo. Los cinco checks nuevos cubren readiness de alta, pérdida deliberada después de respuesta200/commit, recarga e IndexedDB, sesión A2 independiente, cuenta B en el mismo almacenamiento, regreso A con MFA, `notRecorded` conservado, reintento explícito exacto y persistencia vista por A2. Los otros dos Facts aportan6 y3 checks de login/MFA y reauth existentes.
- Verifiqué el SHA del manifiesto previo `c0123cc8e7f91dcf30acb911ec4f39443b88a76b1c4049dd3b26f94bbcddf604` y la igualdad actual de sus **26 entradas**. Incluye runner, DLL, arneses y frontend final `071daedebccbde39f93a65756819a894e6e4ceeeccab1e6acc391d3b512e58b7`. Quality0172d4bc… y servidor768df75e… quedan identificados por sus bytes; no se recompilaron aquí. La construcción del frontend y su enlace con fuentes se atribuyen al coordinador.
- La evidencia conserva el rojo Edge de inputs habilitados antes de carga y tres fallos posteriores de arnés: esperar controles habilitados cuando un pending los bloquea, esperar403 cuando el contrato devuelve409actor_changed, y repetir esa espera indebida al regresar A. No se convierten en PASS o defectos adicionales del producto.

Los reportes del navegador contienen rutas/métodos/estados y únicamente body público de preferencias sintéticas e IDs/revisión para comprobar igualdad del reintento. Por lectura del arnés no se exportan contraseñas, CSRF/cookies, TOTP, QR, cuerpos de autenticación, DOM ni capturas. El POST manual con actor ajeno es un negativo separado; no forma parte de un reenvío automático de la GUI.

## Límites

El revisor no ejecutó suite global, build, Edge, PostgreSQL, servicio, VM, QA personal ni instalación. El navegador ajeno usa proveedor sintético DI y HTTP loopback; no acredita TLS, DPAPI, SID/token del servicio, custodia ni aceptación instalada. Sólo el recorrido representativo de preferencias y readiness de alta tiene nueva evidencia Edge; las13 entradas de reauth y demás diarios tienen la matriz de fuentes/callbacks/regresiones y sus límites, no13 navegadores nuevos.

La conservación de una intención registrada no implica persistir contraseñas o payload prohibido. Los borradores no enviados pertenecen a su vista; cierre/cancelación expresos pueden descartarlos. No hay nueva edición offline. F11.04/.05, cierre visual integral y QA/adopción nativa20 conservan sus propios criterios. La adenda raíz sólo acredita traslado textual conservador y deja explícita la ausencia de GUI raíz completa.
