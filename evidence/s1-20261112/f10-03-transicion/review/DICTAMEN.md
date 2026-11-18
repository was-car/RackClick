# Revisión independiente · paso36/F-10.03

12.11.2026. **Dictamen favorable de especificación y calidad para F-10.03, acotado a la transición de cuentas.** No he implementado estos cambios. No se han identificado defectos nuevos confirmados ni hallazgos bloqueantes en el alcance revisado. Este dictamen no cierra F-10 completo ni acredita adopción de Wascar.

## Alcance y criterio

Worktree `C:\RackClick_SVR\.local\github-installable-20261112\worktree`, HEAD `25c6226e0c82696e496e483e506035cd7cade4fa`, conservando los cambios concurrentes de33–35. Lectura de AGENTS, briefing y plan; revisión del nuevo `MfaGraceTransitionTests.cs`, implementación reutilizada y evidencia final del coordinador. Sólo he escrito este informe y auxiliares privados bajo `.local/f1003-review`.

Criterio v4: «Concretar y comprobar la transición de cuentas existentes desde activación persistida y altas nuevas desde creación; conservar la exención global confirmada y distinguirla de la antigua excepción temporal D7, sin reiniciar el plazo al desactivar».

## Contraste de código y aserciones

| Parte | Comprobación independiente por lectura y ejecución |
|---|---|
| Cuentas anteriores sin fecha | `MfaGraceTransitionTests.cs:22` prepara SQL001–014 con historial y digests auténticos, comprueba ausencia de `created_at`, migra mediante `PostgresStore.Migrate` hasta48 y conserva NULL, identidad y cliente sentinel. Migrar no activa política. La activación posterior y su repetición conservan el límite. |
| Creación conocida anterior/posterior al rollout | `MfaGraceTransitionTests.cs:54` usa POST HTTP real de creación. Compara fechas persistidas y deadlines exactos: activación+45 para la primera cuenta y creación+45 para la posterior; el replay conserva snapshot, fechas, revisión y dos eventos `user.create`, sin duplicación. |
| Desactivación sin renovación | Los dos casos de `MfaGraceTransitionTests.cs:87` distinguen NULL/35días y creación posterior/40días. Tras desactivar, nueva fuente/Store y login del almacén, conservan fechas, deadline y días; no quedan obligatoriedad ni enrolamiento pendientes durante la gracia. |
| Exención global vigente | `MfaGraceTransitionTests.cs:115` mantiene política activa con rollout500días atrás, permite desactivación propia y nuevo login del global. Retirar `systemhaus.manage` mediante `SetOrCancelGrant` termina esa exención: la sesión password-only pierde acceso y el siguiente login entrega desafío de enrolamiento sin sesión API. |

Las aserciones comparan timestamps y estado persistido, no sólo respuestas satisfactorias. SQL015 añade la columna nullable antes de fijar su default, conservando el desconocimiento histórico. `EnsureMfaGracePolicy` inserta una vez mediante `ON CONFLICT DO NOTHING`; `MfaAccountState` y `MfaGraceDueSql` calculan el límite desde `GREATEST(COALESCE(created_at,activated_at),activated_at)`. La exención exige ambas capacidades globales actuales, excluyendo grants de cliente. La pérdida de acceso se contrasta por `Session` y por un nuevo `AuthenticateForLogin`.

Archivos/símbolos consultados: `MfaGraceTransitionTests` y sus helpers `CreationHost`, `LegacyDatabase`, `Times`; SQL015 y cadena001–048; `SchemaMigrations.Apply/LatestVersion`; `PostgresStore.Migrate/Session`; `MfaGraceEnforcement.EnsureMfaGracePolicy/MfaGraceDueSql/MfaSessionAllowedSql`; `MfaAccountManagement.MfaAccountState/ChangeOwnMfa`; `PostgresStore.Authentication.AuthenticateForLogin`; `AdminUsers.CreateUser`; `AdminGrantWrites.SetOrCancelGrant`; composición MFA de `Program.cs:223`. También plan36, matriz, resultados, FUENTES, PRUEBAS, REUTILIZACION, decisión29.10, conciliaciónv4 y ledger.

## Pruebas realmente ejecutadas

Ejecuté, sin build, la copia privada exacta del runner:

```text
C:\Python312\python.exe -X utf8 -B C:\RackClick_SVR\.local\f1003-review\run.py new
```

Resultado propio: **5/5 PASS, 0 omitidos**, exit0, PostgreSQL17.11 en clúster nuevo independiente, detenido al terminar. Casos: migración14→48, creación/replay HTTP, desactivación legacy, desactivación nueva y exención/retirada. Salida privada `C:\RackClick_SVR\.local\f1003-review\new-f66bb8b9631148ffb93646636719c80e`; TRX SHA256 `dd459ca15b485e417dde26bef4224db69ac362d7c11b6d73b7011a76aabf47c9`.

Ejecuté además `audit_integrity.py` privado: **PASS**. Comprobó15/15 hashes de fuentes,8/8 referencias reutilizadas,48/48 SQL iguales entre repositorio y `Quality/bin/database`, coincidencia del runner, binarios actuales y los tres TRX; ledger idéntico al snapshot previo y validación de su estructura congelada. Resultado privado `C:\RackClick_SVR\.local\f1003-review\integrity-result.json`. El diff de producto/SQL respecto a HEAD está vacío.

Contrasté como evidencia del coordinador, **sin repetirla**, la regresión final31/31,0omitidos:14Account+2Closure+7Grace+3HTTP+5Transition. Sus cinco nuevos están incluidos; no son36 casos distintos. TRX de31 SHA256 `e1c8e83197d8c4a73e19bcc912109f12f91def42d49c324375164a534795079b`. El nuevo5/5 del autor usa TRX `fb5edb195adf638830231b474d850a0e679add79e8e56d86bdbb972bb5097edf`.

## Hallazgos, secretos y límites

Sin hallazgos P1/P2/P3 nuevos confirmados en este alcance. El primer4PASS/1FAIL está conservado y corresponde a un error del fixture: reconstruir la conexión desde la cadena pública de Npgsql, ya sin contraseña. La corrección en `MfaGraceTransitionTests.cs:44/212` usa su configuración original privada; no activa `PersistSecurityInfo`, modifica producto ni constituye rojo de producto. No he editado cambios que apruebo ni publicado credenciales; las conexiones y salidas completas permanecen privadas.

Las fechas antiguas se preparan mediante SQL de fixture: no transcurrieron45/500días reales. En el caso HTTP se mueve sólo la activación del laboratorio para distinguir las dos poblaciones; no se acredita resistencia frente a manipulación administrativa directa de la base. `CreationHost` usa TestServer con proveedor desactivado y activación explícita del helper; los tres HTTP reutilizados de la regresión usan DI sintética. Factores y sesiones verificadas de fixture no equivalen a TOTP real ni custodia Windows.

La recomposición crea conexiones/fuente/Store nuevos contra la misma base; no reinicia proceso instalado, Windows ni SCM. La migración parte de una base sintética nueva con historial14 auténtico; no es Restore, instalación nativa ni comparación de inventario completo. No ejecuté build, Node, Edge, las7concurrencias de35, VM/D, instalador20, DPAPI, pérdida/rotación de claves, QA manual ni la regresión31. La obligatoriedad completa y rutas alternativas siguen en F10.04; cierre conjunto y aceptación, en F10.05.

## Identidad y contabilidad

- Fuente nueva SHA256: `5a11b84a54f7a949e71c7a11a40d4191ac2ad9855c36229e7c767267cb4b4c7a`.
- Quality DLL final: `b7a92362da0a613169f7e1b574e906259f6b7a7770d32e3e391a15771461bc18`.
- Server DLL conservada: `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`.
- Ledger previo SHA256: `e2a2f77d259d14b9af5c282f94c9a5f67647ff40369bc6862e5865439b042670`; huella v4 `e7a85f3f5f95421bed4b4aecd190a2190910634be52f2208d3d8f59b101ae9ee`.

Es coherente acreditar **únicamente F-10.03 pending→done con su1/2 existente**: `2363/84 → 2405/84`, **28,13→28,63/100 del cierre restante**; no es un porcentaje global del producto. Se conservan53resultados,280checkpoints,100puntos,IDs y pesos. Esto dejaría59done/219pending/2in_progress. F10.04/.05 y los hitos del resultado completo siguen pendientes. No he modificado el ledger ni aplicado esa conciliación.
