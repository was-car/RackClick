# Revisión independiente · paso 39 / F-11.01

16.11.2026. **Favorable para el criterio técnico F-11.01**, con los límites indicados. No se han encontrado defectos nuevos abiertos en el cambio revisado. Este dictamen no acepta la candidata nativa20, no cierra F-11 completo y no acredita porcentaje ni modifica el ledger.

Revisor distinto del implementador. Trabajo limitado al worktree `.local/github-installable-20261112/worktree`, HEAD `25c6226e0c82696e496e483e506035cd7cade4fa`, con trabajo33–38 concurrente preservado. Sólo se crean este informe, evidencia propia sanitizada y sondas/logs privados; sin edición de producto, instalaciones, compilaciones, VM, DB, servicio, commit o push.

## Archivos y símbolos consultados

- Instrucciones/alcance: `AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, `docs/PLAN-F1101-COORDINADOR-AUTENTICACION.md`, `docs/EQUIPO-Y-SKILLS.md`, `docs/S1-FUNDAMENTO.md`; estado vigente y secciones pertinentes de `CONTINUIDAD-CODEX.md`, `INICIO-IMPLEMENTACION-S1.md`, `CONTRATO-SERVIDOR-v0.1.md`, `MAPA-RC9-R3.md`, `ACEPTACION.md`, `development/server/README.md` y entradas F-11 del plan.
- `development/frontend/src/api.ts`: `Session`, `request`, `cancelAuthentication`, `requireGeneration`, `validateSession` (44–50), `completeAuthentication` (52–64), `login`, `requireChallenge`, `startMfaEnrollment`, `finishMfa`, `recoverMfa`, `me`; diff completo de este archivo y `tests/api.test.mjs` (fixture73–77). `tests/authentication-coordinator.test.mjs` completo.
- `ServerApp.jsx`: enlace `onMfaRequired`, `completeMfa`, `cancelMfa`, `reload`, `login` (106–147). `MfaChallengeForm.jsx`: guardas de desafío/época, `submit`, `fail`, limpieza y recuperación (23–113). `mfa-words.ts`: `mfaErrorState`.
- Servidor: `Secrets.cs`, `Token`/`Csrf` (15–18); `PostgresStore.Authentication.cs`, `AuthenticateCore`; `MfaStore.cs`, `CompleteVerify`; `MfaStore.Enrollment.cs`, `ConfirmEnrollment`; `Program.cs`, middleware autenticado (262–272), login/MFA/recovery/`/me` (315–386); `PostgresStore.cs`, `Session`/`ReadPermissions`/`QueryPermissions` (80–145); `RackClick.Domain/Infrastructure.cs`, `Actor` y DTO de permisos (113–122).
- Trazabilidad de ejecución ajena: `MfaBrowserGuiTests.cs` y `MfaRecoveryHttpTests.cs`, selección de frontend y arranque Kestrel; runner privado `run.py` líneas29–35, recibos Node/Browser2 y resultados JSON de login/recuperación, `build-corrected.json`.

## Hallazgos y valoración

1. **Media, previo y corregido:** el relevo aceptaba un `/me` perteneciente a otra sesión. La comparación en `api.ts:60` exige el CSRF de la respuesta final del login/factor antes de instalar `actorId`/`csrf`. Reproduje el fallo anterior en los cuatro recorridos y su rechazo en la fuente actual. No se comparan nombres que el servidor normaliza.
2. **Media, previo y corregido:** el validador anterior aceptaba identidad incompleta y tipos incorrectos en permisos. `api.ts:44–50` comprueba la forma declarada, incluidos elementos de ambos arrays de capacidades y clientes. Reproduje los siete negativos originales en la fuente anterior; la actual los rechaza sin autoridad local. No se exige un catálogo cerrado de capacidades ni un nuevo formato de UUID.
3. **Sin hallazgo nuevo funcional:** generación comprobada antes/después de las esperas; el catch de un login anterior no limpia uno posterior (`api.ts:41–42,57,78,85`). Recuperación sólo sustituye desafío y no llama a `/me` ni instala sesión (`119–128`). Los errores finales llegan al formulario con reinicio explícito, sin POST automático (`MfaChallengeForm.jsx:50–53,81–88`; `mfaErrorState`). Las sondas cubren también denegación401 y fallo de red tardío.

La premisa de igualdad CSRF está respaldada por código: `Secrets.Csrf(token)` es determinista. Login, verificación y enrolamiento generan un token nuevo y derivan de él el CSRF; `Program.cs:384` deriva el mismo valor de la cookie autenticada sin rotarla. El middleware carga una sesión del servidor; `ReadPermissions` consulta usuario/Systemhaus vigentes. Estos cambios de frontend no sustituyen autorización ni revocación del servidor. No añaden almacenamiento de factores, contraseñas o tokens, ni nuevas dependencias.

## Pruebas ejecutadas por este revisor

Node existente `C:/RackClick_SVR/.local/node-v24.21.0-win-x64/node.exe`, Windows, sin instalación:

| Ejecución propia | Resultado |
|---|---|
| `--test development/frontend/tests/authentication-coordinator.test.mjs` | **17/17 PASS**, exit0, sin omitidas/canceladas. |
| Mismos17 casos, copia privada con sólo el import apuntando a `before/development/frontend/src/api.ts` | **6 PASS / 11 FAIL**, exit1 esperado: cuatro sustituciones de sesión y siete contratos malformados. Producto intacto. |
| `--test .local/f1101-review-20261116/probes.test.mjs` | **18/18 PASS**, exit0, sin omitidas/canceladas: ocho límites JSON en `me`, sesión final malformada y401 en los cuatro recorridos, fallo de red tardío de contraseña/MFA después de login nuevo. |

La copia anterior tiene SHA256 `fbb444ee506a20e3baf991bc4e290dcc5ad194fdfdd7bb1ec2bdc6aa841a1242` y blob Git `067fef5e3ac4f0f2faef12beb41f759705dc49d7`, igual al archivo del HEAD. Logs y sondas propios bajo `.local/f1101-review-20261116/`; resultados sanitizados en `RESULTADOS-INDEPENDIENTES.json`. Node emitió únicamente el aviso existente de inferencia ESM; no se cambió `package.json`.

## Evidencia del coordinador contrastada por lectura

- Regresión: `node-latest.json`, **91 archivos /1064 PASS /0 FAIL /0 omitidas**. No la ejecutó este revisor.
- Browser2: **2/2 Facts PASS**, PG17.11 nuevo y clúster propio detenido según recibo. Login/enrolamiento/verificación: seis comprobaciones; recuperación/revocación/nuevo enrolamiento: cuatro. Se leyeron los JSON concretos y la configuración de fixtures; no se repitió navegador ni PostgreSQL.
- Lectura del runner liga ambos fixtures a `frontend-corrected-02`. SHA256 observado después de ejecutar: runner `27db4edf14733402e254abd33db88c05e50580de73c3a2eede551a4c4dfbe759`; `app.js` `cf25a02a8739707fafbdaddac570c722ba6e4fb34a40038204cccfa982736d29`, igual a `build-corrected.json`. Sólo `app.js` difiere de la referencia según ese manifiesto.

**Límite de trazabilidad:** el recibo Browser2 original no mide/guarda hash del frontend en el arranque. El enlace anterior es una comprobación posterior de runner/ruta/bytes, no una medición histórica inventada. La reproducción de referencia `03537b7f…` y los otros17 archivos se leen del trabajo del coordinador; no se recompilaron aquí.

## Límites de aceptación

Browser2 usa Edge, Kestrel HTTP de loopback y proveedor sintético DI: no demuestra HTTPS nativo, cuenta de servicio, DPAPI, New/Restore20 ni adopción. Su PASS no resuelve la intermitencia histórica F0805. No se ejecutaron suites PostgreSQL de permisos/revocación general, pruebas nativas, instalación, build ni regresión completa en esta revisión. La lectura puntual de autorización/revocación respalda el contrato del relevo; no es una auditoría integral del servidor.

F-11.02 (familias de reautenticación) y F-11.03 (borradores/actor por operación) permanecen fuera. El enlace CSRF valida el `/me` de finalización; no es un bloqueo entre pestañas contra cambios posteriores de cookie. El alcance revisado permite entregar una Session con forma válida después de completar contraseña/factor/recuperación y `/me`, y rechaza las respuestas tardías examinadas.
