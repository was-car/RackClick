# Revisión independiente F-12.02 · archivos y símbolos

16.11.2026. Revisor separado del implementador; encargo de `/root`, perfil detectado `.codex/agents/security.toml`. Sin cambios de producto, pruebas del implementador, ledger, VM, D, servicios, commits o publicación. Estado inicial observado: HEAD `25c6226e0c82696e496e483e506035cd7cade4fa`, árbol concurrente; no se revierte ningún cambio ajeno.

## Instrucciones y documentos consultados

- `AGENTS.md` completo en raíz; misma SHA256 `08b3ada678e9809152f41ba2264ee501f991cb8540ae67f6873c616c9c46cceb` en el worktree. `docs/BRIEFING-MAESTRO.md` y `.codex/agents/security.toml` de raíz.
- Lectura selectiva del estado reciente de `docs/CONTINUIDAD-CODEX.md`, `docs/PROGRESO-GLOBAL.md`, `docs/EQUIPO-Y-SKILLS.md`; criterio/status F-12.02 de `docs/PLAN-CIERRE-RACKCLICK.json`.
- `docs/PLAN-F1202-MATRIZ-HTTP-MFA.md`; antecedente `docs/REVISION-MFA-L1-RONDA2-CODEX-25-10-2026.md`.
- Contexto selectivo, sin reevaluación global: `docs/INICIO-IMPLEMENTACION-S1.md`, `docs/CONTRATO-SERVIDOR-v0.1.md`, `docs/MAPA-RC9-R3.md`, `docs/ACEPTACION.md`, `development/server/README.md`.
- Skills consultados: `using-superpowers` (excluye subagentes encargados de tarea concreta), `binlog-generation` y `verification-before-completion`.

## Fuente revisada

- `MfaHttpMatrixFixture.cs`: `Create`, `GrantRuntime`, `Start`, `Login`, `Enroll`, `StartEnrollment`, `Confirm`, `Post`, `Get`, `WaitFor`, `Native`, `DisposeAsync`, proveedor sintético `Keys`. Separación owner/runtime, comprobación42501, identificadores internos, restauración del entorno y limpieza de bases propias.
- `MfaHttpMatrixTests.cs`: los nueve métodos finales, incluidas las27expansiones de Theory/Fact. Revisión inicial y posterior del nuevo `ValidChallengeAndOtpCannotUseNonExactPostRoutesButStillCompleteTheExactRoute` y del cambio de nombre `RenamedChallengeNeverGivesApiAuthority`.
- `Program.cs`, sección de origen/middleware/endpoints: `PublicOrigin`, comparación de rutas permitidas, sesión/CSRF, política `login`, cabeceras y cookies; `auth/login`, `mfa/verify`, `mfa/enroll/start`, `mfa/enroll/confirm`, `mfa/recover`.
- `MfaStore.cs`: `CompleteVerify`, `RevokePendingChallenges`, `Burn`, orden de bloqueos, revisión de política y reloj PostgreSQL después de bloqueos. `MfaStore.Enrollment.cs`: `LockChallenge`, `ChallengeOpen` y comprobación final del reloj/bloqueo del factor; lectura focal, no auditoría completa de criptografía.
- `AdminUserPassword.cs`: tramo transaccional de reset y `RevokePendingChallenges`; `MfaAccountEndpoints.cs`: `MapMfaAccounts`, `MutationActor`; `MfaAccountManagement.cs`: `ChangeMfaAccount`, revisión, excepción global y revocación. `RecoveryAdministrator.cs`: `Run`, `Recover`, identidad/marker/esquema y preparación del restore.
- `MfaHttpTests.cs`: pruebas HTTP, atributos/cancelación de cookie, CSRF/origen, finalidad, rate, intentos/replay/concurrencia y limpieza del fixture. `MfaRecoveryHttpTests.cs`: tres casos HTTP y separación de `MfaRecoveryOpenApiTests`/browser.
- Inventario de nombres/casos y alcance, sin revisión completa de sus implementaciones: `MfaDashboardHttpTests`, `MfaRestrictedRecoveryHttpTests`, `MfaGraceAccessBoundaryTests`, `MfaEmergencyHttpTests`, `RecoveryChallengeTests`.
- `RackClick.Quality.Tests.csproj`, `Directory.Build.props`, `global.json`, `development/toolchain.lock.json`, helper `pg_support.py` (preparación de laboratorio); scripts privados `build_quality.py` y `run_pg.py` del coordinador (orquestación/selección/identidades, sin logsraw ni dumps).

## Ejecución propia

Comando: `C:/Python312/python.exe -B C:/RackClick_SVR/.local/f1202-review-20261116-83b91ea8/run_review.py`.

El runner copia fuente a scratch propio, compila únicamente `MfaHttpMatrixFixture.cs` copiada y `IndependentMfaHttpTests.cs` propia; referencias Server/Domain exactas de candidata44. Restore locked contra caché local y build `BuildProjectReferences=false`, con binlog distinto por invocación. No instala versiones ni compila producto. La fixture se reutiliza como arnés; las aserciones y casos independientes son nuevos. El runner/hashes completos y TRX quedan privados; se publican sólo resultados, identidades y fuente propia sin material de autenticación.

4/4PASS, cero omitidas. Dos propósitos: challenge/CSRF/OTP válidos en trailing-slash/child→401, sin intentos, consumo o sesión; ruta exacta→200. Otros dos casos cruzan CSRF de dos desafíos vivos→403 sin mutaciones y luego completan con el CSRF correcto→200. PostgreSQL17.11 nuevo, runtime distinto del owner, no DDL; clúster propio detenido en finally. TestServer en memoria con DI sintético; sin TCP/TLS/navegador/proveedor Windows.

Ver `RESULTADOS-INDEPENDIENTES.json`, `BUILD-INDEPENDIENTE.json`, `IDENTIDADES-INDEPENDIENTES.json` e `IndependentMfaHttpTests.cs`. Quality propia `c24d93ee3c17c48b4a713fc3f31a530a2ed0529398325043ee0c88c4eee6064b`; no se presenta como Quality774 ni a545. Las48SQL, sus nombres y SHA256 se compararon contra candidata44. Server768, Domain576 y Quality original774 preservadas.

Los28originales,25intermedios y55finales del coordinador son ejecuciones ajenas cuyos JSON sanitizados se inspeccionan; no se atribuyen al revisor ni se suman como suites independientes. No se leen sus logsraw ni dumps. El dictamen final se emite separadamente después de contrastar la matriz y resultados finales.
