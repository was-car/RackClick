# Revisión independiente · paso37/F-10.04

12.11.2026. **Dictamen favorable de especificación y calidad para F-10.04.** No he implementado el cambio revisado. Sin defectos nuevos confirmados ni hallazgos bloqueantes en este alcance; F-10.05 y la evaluación del resultado completo continúan pendientes.

## Alcance y criterio

Worktree `C:\RackClick_SVR\.local\github-installable-20261112\worktree`, HEAD `25c6226e0c82696e496e483e506035cd7cade4fa`, con33–36 conservados. Revisé el plan37, el nuevo `MfaGraceAccessBoundaryTests.cs`, las guardias existentes y los documentos/recibos finales. Sólo he escrito este informe y auxiliares privados bajo `.local/f1004-review`; no he editado producto, pruebas del autor ni ledger.

Criterio v4: obligatoriedad al vencer45días para lectores, técnicos y administradores de cliente, revocación de sesiones password-only y ausencia de alternativas que eludan el factor exigible; exención del global por ambas capacidades y sólo para desactivación propia.

## Resultado del contraste

| Frontera | Evidencia revisada y ejecutada |
|---|---|
| Tres perfiles con autoridad real | `MfaGraceAccessBoundaryTests.cs:28/197` concede capacidades en el cliente mediante grupos/grants reales. Login HTTP durante gracia emite la cookie probada; `/me` y proyecto responden200. El administrador de cliente tiene nombre de grupo global, pero sus grants son de cliente y el estado confirma que no está exento. |
| Vencimiento y sesión anterior | Los tres casos pasan de44a46días mediante fecha de fixture: lecturas, estado MFA, mutaciones propias/administrativas y subrutas semejantes devuelven401. El snapshot de diez tablas de seguridad/administración permanece idéntico y la fila de la cookie sigue presente. Esto prueba revocación lógica del acceso, no purga física instantánea. |
| Transición tras contraseña válida | El login202enroll elimina sesiones del usuario, consume desafíos anteriores de ambas finalidades y registra una sola transición `auth.mfa.grace_expired`. El desafío normal o renombrado a cookie de sesión no abre API. Start no emite sesión y verify con finalidad enroll se rechaza. Sólo confirmar TOTP crea sesión MFA, cambia CSRF y vuelve a permitir el proyecto; la cookie antigua sigue401. |
| Factor activo y contratos históricos | `MfaGraceAccessBoundaryTests.cs:87` prepara un factor cifrado válido con requisito explícito false. El plazo vencido deriva verify; `Authenticate` entrega desafío sin sesión y `Login` lo rechaza. Un código vacío no abre sesión; el TOTP positivo por HTTP sí permite el proyecto con sesión verificada. |
| Sin proveedor | Los dos casos de `MfaGraceAccessBoundaryTests.cs:119` cubren factor ausente/activo. Contraseña errónea no ejecuta enforcement ni elimina la fila antigua, cuyo acceso ya está bloqueado. Contraseña válida por contratos históricos y HTTP falla con409enrolamiento requerido o503MFA no disponible, sin sesión ni desafío pendiente utilizable. |

La lectura confirma una guardia central para `/api`, con cinco excepciones exactas en `Program.cs:262`: login, verify, enroll/start, enroll/confirm y recover. No se libera todo el prefijo MFA. `Session` y `RequireCurrentSession` aplican `MfaSessionAllowedSql` con el plazo y las capacidades actuales. `AuthenticateCore` comprueba contraseña/bloqueo antes de `EnforceMfaGrace`; esta última materializa requisito, borra sesiones y consume desafíos dentro de la transacción. `CompleteVerify`, `StartEnrollment`, `ConfirmEnrollment` y `RedeemRecoveryCode` conservan finalidad, CSRF, vigencia, política y cuenta como guardias. La recuperación concede únicamente reenrolamiento restringido.

La regresión actual de administración/transición/recuperación conserva la exención global por ambas capacidades, la prohibición de desactivar factores ajenos vencidos y el impedimento de cancelar un reenrolamiento pendiente. No se sustituye por MFA universal inmediato ni por la antigua excepción temporal D7.

## Ejecución independiente y atribución

Ejecuté sin build una copia exacta del runner, con su selector de los seis nuevos:

```text
C:\Python312\python.exe -X utf8 -B C:\RackClick_SVR\.local\f1004-review\run.py new
```

**Propios6/6 PASS,0omitidos, exit0**, PostgreSQL17.11 en clúster nuevo independiente, detenido al terminar. Salida privada `C:\RackClick_SVR\.local\f1004-review\new-506602d003ed44b7bfdadc474da84ac6`; TRX SHA256 `09f11846c78f50431401765bf3a30a53ca9b69f52b5f56bac0d371c84b8c98d7`.

Ejecuté también `audit_integrity.py` privado: **PASS**. Contrastó14/14 hashes de fuentes,13/13 referencias reutilizadas, copia del runner, binarios actuales, conteos/casos y hashes de los tres TRX, intento fallido preservado y ledger previo. No hay diff de producto ni SQL respecto a HEAD. Resultado privado `.local/f1004-review/integrity-result.json`.

Contrasté los **44/44 PASS,0omitidos del coordinador**, sin repetirlos:14Account+2Closure+5Transition+7Grace+3DashboardHTTP+2RestrictedRecovery+5LastAdministrator+6Boundary. Los seis nuevos ya están incluidos; no son50 casos únicos. TRX44 SHA256 `bec67b9440aceb453c4d3cb06c7fc0c3bf6c161b046d3b35930ead7478b479ec`; TRX6 del autor `d0e2e83bd1ce6ef65efff6f49ae8791bdf2e88ea68f06c8753a22541cb39b977`.

## Hallazgos, archivos y límites

Sin hallazgos P1/P2/P3 nuevos confirmados. El primer3PASS/3FAIL procede del fixture: leía estado con el Actor de una sesión sintética eliminada antes de obtener la cookie HTTP. La corrección en líneas35–37 obtiene y comprueba la identidad de la sesión HTTP; conserva las aserciones funcionales. Intento y pin anterior permanecen registrados; no se presenta como rojo de producto. Los materiales de conexión, claves y salidas completas permanecen privados; la prueba usa claves aleatorias sintéticas por DI y no agrega secretos al producto.

Archivos/símbolos consultados: nuevo `MfaGraceAccessBoundaryTests` y helpers `Host`, `AddScopedUser`, `Expire`, `ActiveFactorWithoutExplicitRequirement`, `Code`; `Program` (middleware/rutas); `PostgresStore.Session/RequireCurrentSession/Login`; `PostgresStore.Authentication.AuthenticateCore`; `MfaGraceEnforcement.MfaGraceDueSql/MfaSessionAllowedSql/EnforceMfaGrace`; `MfaAccountManagement` (disable/pending/exención); `MfaStore.CompleteVerify`; `MfaStore.Enrollment.LockChallenge/StartEnrollment/ConfirmEnrollment`; `MfaStore.Recovery.RedeemRecoveryCode`; helpers de `MfaAccountManagementTests`, casos de `MfaRestrictedRecoveryHttpTests` y `MfaLastAdministratorRecoveryTests`. También plan37, paso37, matriz, RESULTADOS/FUENTES/PRUEBAS/REUTILIZACION, referencias previas y ledger v4.

El calendario se prepara por SQL; no transcurrieron45días ni cambió el reloj de Windows. El factor activo con requisito false es preparación controlada de estado. TOTP y cifrado recorren el código real con material sintético; no prueban custodia operativa. El host es TestServer con esquema HTTPS, sin conexión TLS nativa ni listener; cookies enviadas manualmente. Las mutaciones nuevas se bloquean en autenticación antes del binding; no son una regresión completa de edición de inventario, ni el snapshot compara todas sus tablas.

No ejecuté build, la regresión44, Node/Edge, suites históricas, instalador20, VM/D, SCM, DPAPI, reinicio nativo ni QA manual. No se acredita aceptación/adopción ni cierre conjunto F-10.05.

## Pines y contabilidad

- Fuente nueva SHA256: `b336a3cf528de1a7ba87c47957433f266956b24bbb460ec1d761c531ea91b95f`.
- Quality DLL final: `3ed633483a1da58ab7b092e7555ea40711888c5e26787a4e20e5ffe7edfc84f6`.
- Server DLL conservada: `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`.
- Ledger previo SHA256: `48c78374e46e631259ed0039bddf5bcae7cfa44bee012b7d07d7129999999592`; huella v4 `e7a85f3f5f95421bed4b4aecd190a2190910634be52f2208d3d8f59b101ae9ee`.

Es coherente acreditar **sólo F-10.04 pending→done con su1/2 existente**: `2405/84 → 2447/84`, **28,63→29,13/100 del cierre restante**, no porcentaje global del producto. Pesos,IDs,53resultados,280checkpoints y100puntos invariables; resultado propuesto60done/218pending/2in_progress. F10.05 y los hitos del resultado completo permanecen pendientes. El ledger seguía idéntico al snapshot previo al emitir este dictamen; no he aplicado su conciliación.
