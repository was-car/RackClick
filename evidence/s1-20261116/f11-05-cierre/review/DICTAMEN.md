# Revisión conjunta independiente · F-11.05 / paso43

16.11.2026. **Favorable para el cierre técnico F-11.05 y para los hitos de implementación, pruebas técnicas y revisión independiente del alcance F11.** El hallazgo F1105-R01 fue corregido por el coordinador y verificado. No quedan hallazgos nuevos reproducidos abiertos dentro de este criterio.

**`integrated_current_candidate` y `target_acceptance` deben permanecer PENDING.** La candidata20 conserva app035; el frontend final f46d es privado. Este dictamen no habilita QA181–186, no acepta una instalación, no acredita paridad RC9 global y no exige paquetizar dentro del paso43. El siguiente44/F12.01 fija la candidata completa. El revisor no modifica el ledger ni crea puntos o porcentaje.

## Criterio y fuentes consultadas

Se leyeron `docs/PLAN-F1105-CIERRE-REAUTENTICACION.md`, el cierre literal y los hitos/checkpoints F-11 en `docs/PLAN-CIERRE-RACKCLICK.json`, y `MATRIZ-CIERRE`, `RESULTADOS`, `INTEGRIDAD`, `REUTILIZACION`, `EJECUCIONES`, `ROJO-VERDE`, `SINCRONIZACION-RAIZ` y frontend de este lote.

Se reutilizan por hash las revisiones39–41 propias y la revisión UX42 distinta. Sus dictámenes conservan respectivamente `1938bbec…`, `8221268a…`, `744d0d3f…` y `a2c71415…`; los97 archivos previos de evidencia están intactos. El cambio de ServerApp entre41 y42 corresponde al cierre/foco documentado por UX; su fuente actual `05a1ff7b…` coincide con la revisada en42. API `4947de39…` y AdminUsers `bb5eda04…` mantienen la fuente41 comprobada.

Contraste de símbolos actuales en `development/frontend/src/`:

- `api.ts`: `request`, `validateSession`, `completeAuthentication`, `login`, desafío/enrolamiento/verificación/recuperación, `me` y `logout`.
- `ServerApp.jsx`: `MfaDialog`, `NameDialog`, `cancelMfa`, `completeMfa`, `forget`, `acceptIdentity`, `reload` y lectura del diario; `AdminUsers.jsx`: scope/lock, `reauthenticate`, relectura protegida e inputs hasta `ready`.
- Las13 entradas que esperan `api.login`: NameDialog y OperationDialog; alta, contraseña, estado y sesiones de usuarios; favoritos, plantillas privadas, configurador privado y compartidas; preferencias, colores de puertos y colores de categorías. Se contrastaron sus callbacks, comprobación de actor y continuación explícita con la matriz39–42. `OperationDialog.jsx/authenticate` recibió el negativo adicional descrito abajo; `queryPending`/`submit` y sus controles existentes se conservaron.
- `operation-reauthentication-race.test.mjs`, callback literal y RackClickApi real; catálogo EN/DE/ES de13 entradas y casos QA181–186; recibos concretos de los cinco Facts y sus TRX. No se presenta la consulta por símbolos/hash como una nueva auditoría integral de cada módulo.

## Hallazgo conjunto

| ID / gravedad | Reproducción y corrección | Estado |
|---|---|---|
| F1105-R01 / Media | `OperationDialog.jsx:67` borraba actor/CSRF incondicionalmente después de capturar un fallo de logout. Login ajeno→logout diferido→login nuevo completo→respuesta antigua: la API rechazaba el logout obsoleto, pero el callback borraba la nueva autoridad local. Mi probe dio1 PASS/1 FAIL sobre fuente `63488612…`. El coordinador captura actor/CSRF rechazados y evita la limpieza si la autoridad actual no vacía difiere; conserva rechazo cerrado sin reemplazo. Fuente corregida `da47cf13…`. | **Corregido y verificado: 8/8 PASS propios**, incluidos mis dos casos y seis regresiones del implementador. |

Se ejecutó el callback real con RackClickApi real y red simulada; no React montado, MFA/DB o explotación de servidor en ese probe. El caso expone pérdida de una sesión local completada, no bypass del backend. La primera pasada de cinco Facts sobre953 se conserva como anterior a la corrección y no acredita esa carrera. No edité la corrección que apruebo ni las evidencias39–42.

## Comprobaciones ejecutadas por el revisor

- Node24.21.0 existente: `--test …/review/operation-dialog-probe.mjs` → **1 PASS/1 FAIL**, exit1 esperado; después `--test …/review/operation-dialog-probe.mjs development/frontend/tests/operation-reauthentication-race.test.mjs` → **8/8 PASS,0 omitidas**, exit0. Los logs rojo/verde y hashes están en esta carpeta.
- `verify_closure.py`, sólo lectura/hash y salida propia → correcto. Contrasta678 entradas previas del worktree y664 de raíz: sólo cambia OperationDialog; el test nuevo se comprueba aparte y es idéntico entre árboles. La composición histórica distinta de raíz se conserva. No prueba su GUI completa.
- **79 fuentes actuales** coinciden con INTEGRIDAD; **97 evidencias39–42** permanecen exactas. Los cinco ZIP20 conservan sus hashes. Leí directamente el miembro `application/frontend/app.js` de bundle y core20: ambos siguen con SHA256 `03537b7f59e0d71ef83f45401a95377578f716ce26030ab9ff6086570c017ef4`, distinto del final.
- Manifiesto medido antes del navegador `628a0d39387eed389ae873e7d6e8789f36e833f30016431cacef195cd35a3320`: hash correcto y **331 entradas actuales coincidentes**. Los cinco TRX coinciden por hash, nombre de Fact y resultado Passed; los cinco reportes registran24 bloques. Son comprobaciones propias de recibos ajenos, no ejecución propia de Edge o PostgreSQL.
- Catálogo y guía de ambos árboles coinciden con sus snapshots propios; QA181–186 tienen `feature=planned`, las13 entradas de idiomas siguen planned y sin candidata instalada. No se abrió almacenamiento personal de Wascar. `git diff --check` focal fue correcto.

Los dos errores iniciales de resolución de rutas de mis lectores —ZIP relativo al worktree y guía relativa al repositorio del manifiesto— se corrigieron sólo en el lector. Se registran en `COMPROBACIONES.json`, sin atribuirlos al producto. No ejecuté suite completa, build, DB, navegador, servicio, VM, instalación, commit, push o publicación.

## Evidencia final del coordinador y suficiencia

Leí y contrasté **1395/1395 Node,101 archivos,0 omitidas**, después de la corrección. Los1389 de42 son antecedente, no una regresión final adicional sumable. También se leyó el foco raíz47/47; no lo ejecutó este revisor.

Los cinco Facts finales se ejecutan en **cinco invocaciones VSTest del mismo lote**, con frontend privado `f46d3b692a6c04a73753425ae29bf809090456992792bc39a2f0478d9181dff7`, servidor768df75e… y Quality77440399…:

- Login/enrolamiento/verificación:6 bloques.
- Reauth de alta/preferencias:3 bloques.
- Readiness, pérdida postcommit, recarga, A2/B/regreso A y reintento exacto:5 bloques.
- EN/DE/ES, teclado, modal, foco y guía:6 bloques.
- Generación/canje de recuperación y nuevo autenticador antes de autoridad API:4 bloques.

**5/5 PASS,24 bloques,0 omitidas**, PostgreSQL17.11 nuevo y clúster propio detenido según recibo. Proveedor sintético DI y Kestrel HTTP loopback; el servidor y Quality no se recompilan en43. La construcción frontend adicional está justificada por R01;17 recursos permanecen iguales a42 según el manifiesto de construcción. Se conservan los intentos/fallos del arnés previos y el primer intento de copia de recursos fallido, sin promoverlos a pruebas positivas.

El conjunto respalda el criterio técnico: Session sólo tras factor y `/me` ligados; callbacks que esperan el coordinador y rechazan otra identidad; intención compacta del dueño, incertidumbre y consulta/reintento explícitos sin duplicación; idiomas/recorridos de autenticación revisados antes de habilitar QA. La matriz distingue correctamente cobertura común, callbacks y escenarios montados. Trece callbacks no equivalen a trece navegadores.

## Hitos y límites

Recomiendo **DONE** para F11.05, `implementation_complete`, `technical_tests_same_scope` e `independent_review_same_scope`, conservando `definition_confirmed` ya confirmado. Esto es cierre técnico del alcance F11, con evidencia de fuentes/laboratorio. **Integración en candidata actual y aceptación objetivo permanecen PENDING**, respaldado por el contenido real de los ZIP20; sólo el1/2existente de .05 puede conciliarse, sin puntos por hitos o pruebas.

No se certifican todas las familias montadas en cada idioma, paridad RC9 global, revisión lingüística integral, WCAG/lectores de pantalla, otros motores, TLS, DPAPI, SID/token de servicio, recuperación de claves Windows, instalación limpia, VM/D o QA personal. El canje de recuperación no cierra otros resultados F07/F08/F10 por analogía. La observación histórica UX sobre Search en inglés mantiene su alcance ajeno al delta. El código raíz sincronizado no se presenta como GUI Data20 compilada ni como paquete instalado.
