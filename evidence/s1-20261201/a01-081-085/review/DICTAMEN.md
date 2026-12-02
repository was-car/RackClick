# Dictamen independiente · A-01 · pasos81–85

01.12.2026. Revisor: `a01_independent_review`, distinto del coordinador que corrigió producto y del autor de las pruebas nuevas. Encargo limitado a lectura de producto/pruebas/evidencia y escritura de este dictamen. No modifiqué código, tests, ledger, QA ni documentos ajenos.

**Resultado: `PASS_TECHNICAL_A01`. FAVORABLE al cierre técnico completo de A-01 y a acreditar los cinco checkpoints81–85**, sobre la candidata completa51-A01-01 identificada abajo. Los criterios S-38..S-42 tienen atribución actual y regresión pertinente posterior a la corrección. La aplicación del ledger y regeneración documental corresponden al coordinador; su propuesta fue contrastada antes de aplicarla. Este dictamen no autoriza instalación/adopción de D, publicación ni aceptación visual A-02/Wascar.

## Identidad examinada

| Pieza | SHA256 o resultado comprobado por el revisor |
|---|---|
| Referencia51-04, manifiesto | `f8a21c0c47342543f2f86d3d32ef155ca33f8b771dc6a0799644eb4b37cfad97` |
| Referencia, Server DLL | `43ab34fdd85af155fe4e3d6304596a87362e7de88bf2471ecd8d38059bdaef73` |
| Corregida51-A01-01, manifiesto | `cb7ba29a212a77fed45b4a8c6a74cd07f446e3f5e9ec15bacf30474796c6f618` |
| Corregida, Server DLL | `7e5fab714915a74a972dfd94bb938706e8f18e074aea07a6da902abc1a0d1b80` |
| Quality final02 | `579b1017fa3d06af8037c823563f44949afd0473e52b9048d3450956ce9e9a94` |
| Fuente final A01MfaAttributionTests.cs | `8e8e6774247c93caf7d1ada4648cc568bd2e0394496dcb5764e3d56a168aff1b` |

Recalculé hashes, tamaños e inventario de ambas candidatas:79/79archivos correctos en cada una, sin faltantes ni extras. Cambian exclusivamente cinco binarios: Domain DLL/PDB y Server DLL/EXE/PDB. Los otros74archivos, incluidos51SQL y18frontend, coinciden byte a byte. No se presupone identidad del Domain recompilado.

La comparación con el inventario previo de R encontró una sola fuente de producto modificada entre227archivos de `development/server/src`: `AdminUserState.cs`, comentario y una llamada añadidos. No hay altas/bajas de fuentes. Los66archivos de `development/server/database` y199de `development/frontend/src` permanecen exactos; las227fuentes y66archivos de base coinciden con la copia usada para publicar.

## Hallazgos y resolución

| ID / gravedad | Evidencia y resolución |
|---|---|
| A01-R01 · **P2, corregido en la candidata revisada** | La referencia permitía completar un desafío MFA anterior tras desactivar/reactivar al usuario. Leí el TRX original: ambos casos `enroll`/`verify` fallan por `Expected: Unauthorized; Actual: OK`, no por error de fixture. El estado eliminado de sesiones no revocaba la autenticación parcial. La corrección reutiliza `MfaStore.RevokePendingChallenges` dentro de la transacción existente, con Systemhaus/usuario parametrizados. Los dos casos finales comprueban esquema51, consumo inmediato, cero sesiones y401del desafío anterior tras reactivar. |
| A01-R02 · **P3 de arnés, corregido** | El primer Quality final obtuvo58/59por igualdad textual del recibo. La ejecución inicial devuelve JSON del serializador; el replay usa `jsonb::text`, sin contrato de conservar formato/orden de claves. `JsonNode.DeepEquals` conserva campos/tipos/valores y mantiene la comparación íntegra del snapshot y `/me`. El intento58/59se conserva; el final02repite los59conformes sobre la misma DLL de producto. |
| A01-R03 · **P3 documental, subsanado en propuesta** | A-01.05 repetía una referencia de evidencia. La propuesta final privada está deduplicada. No afectaba al producto ni a la contabilidad. |

No identifiqué otro hallazgo bloqueante en el alcance revisado. La desactivación conserva el bloqueo de cuenta compartido con login/verificación/enrolamiento; la nueva llamada no introduce una inversión de ese orden entre los recorridos inspeccionados. Si MFA completa antes, la desactivación elimina la sesión emitida; si desactivación confirma primero, el desafío queda consumido. El replay registrado retorna antes de revocar de nuevo. El guard del último administrador sigue exigiendo `security.manage` global; no se sustituye por las dos capacidades de la exención MFA.

## Matriz criterio → ejecución → resultado → límite

Todas las ejecuciones finales siguientes identifican Server DLL `7e5fab…` y manifiesto `cb7ba29…`. Son pruebas ejecutadas por el coordinador, cuyos recibos/TRX y entradas congeladas revisé; no son ejecuciones PostgreSQL propias del revisor.

| Criterio | Prueba/implementación examinada | Resultado actual y límite |
|---|---|---|
| S-38 | C1: `test_members_commit_immediate_replay_and_noop`, `test_grants_persistence_union_read_write_revocation`, `test_permission_union_inventory_edit_two_customer_groups`; `PostgresStore.Can`. | Conformes dentro del15/15TCP. Misma sesión, unión de vías y retirada final con lectura/escritura denegadas. No acredita borrado remoto de información ya descargada ni todas las intercalaciones posibles. |
| S-39 | C1: `test_effective_composition_matches_me`; `ReadUserEffectivePermissions`, `QueryPermissions`, grupos de personas/clientes distintos y `AdminEffectivePermissions` actual. | API conforme: procedencia, ámbito, UUID/nombre, unión y distinción entre declarado/efectivo; scoped security no autoriza consulta global. La GUI se inspeccionó y conserva su identidad; no hubo recorrido visual nuevo. A-02/aceptación manual siguen pendientes. |
| S-40 | C1: `test_members_last_active_global_admin_and_self_removal`, `test_grants_last_active_global_admin_and_historical_duplicates`, `test_state_last_active_global_admin_and_self_disable`. | Conformes dentro del15/15. Último activo/global protegido; inactivo o limitado a cliente no sirve de suplente. Rechazo sin cambios parciales. Sólo cuentas sintéticas nuevas; no se probaron fallos sobre cuentas reales. |
| S-41 | C1: sesiones/contraseña/estado/replay y tres focos de logs. Quality: desafíos viejos enroll/verify, replay con nueva sesión/desafío y `RealHostLogsKeepMfaAndRecoverySecretsPrivateAcrossSuccessAndDatabaseErrors`; regresión MFA afectada. | C1final15/15y Qualityfinal59/59. Desafíos anteriores revocados; autenticación nueva completa funciona y el replay preserva el estado posterior. Capturas nativas y eventos ILogger de MFA se distinguen: no se afirma ausencia universal de secretos ni se acredita proveedor nativo/DPAPI/TLS. |
| S-42 | C1: rollback de state/password/revocación. Quality: `FailedDeactivationRestoresTheWholeSecuritySnapshotAndTheSameRequestCanRetry`, variantes audit/lateOperation; replay con snapshot íntegro. `SetOrCancelUserState` confirma antes de devolver resultado. | Fallos503revierten cuenta/sesiones/desafíos/revisión/audit/operation; la misma intención puede reintentar y confirmar una vez. Ambas variantes conformes. No es auditoría exhaustiva de todos los escritores del producto. |

El criterio completo de A-01 exige atribución actual/regresión pertinente y límites conservados, no repetir la aceptación visual de A-02 ni acreditar instalación.81identifica candidata/fuentes;82cubre los focos afectados y el rojo/corrección;83añade negativos transaccionales y logs de factor/recuperación;84queda respaldado por esta revisión distinta;85puede registrar este cierre técnico completo sin convertirlo en aceptación del servidor objetivo.

## Comprobaciones propias y ejecuciones inspeccionadas

Ejecuté comandos de lectura PowerShell/Git y comprobaciones puras con `C:/Python312/python.exe -B -` —`-X utf8` cuando hubo salida Unicode—:

- Verificación completa de ambos manifiestos79/79, hashes/tamaños/conjunto, diferencias de candidata y fuentes/copia de publicación.
- AST de los dos runners Python pertinentes, sin ejecutar sus laboratorios.
- Ocho controles sintéticos propios de `secret_present`: literal/URL/JSON en UTF8/UTF16LE, captura limpia y marcador vacío;8/8conformes.
-16pins C1 contra fuentes actuales y copias congeladas;105entradas de `inputs.json` de Quality final02recalculadas sin diferencia. Cuatro DLL compartidas y51SQL de Quality coinciden con la candidata. Fuente A01final idéntica en ROOT/R/snapshot.
- TRX final02:59resultados `Passed`, incluidos10A01nuevos y49de regresión existente;0fallos/errores/omitidos. El JSON público coincide con el recibo privado de esa ejecución, con `inputsUnchanged` y `ownClusterStopped` verdaderos.
- Los tres logs nativos existen y coinciden por hash/tamaño con las observaciones:12.371bytes totales. No imprimí contenido ni valores secretos. Examiné el capturador MFA: formatter/estado/scopes/excepción, actividad real por cinco rutas, al menos dos errores reales y cuatro controles contaminados.
- QA ROOT/R:205casos anteriores exactos; único QA-206nuevo, `planned`, con entorno separado y sin resultados personales.
- Propuesta del ledger:53IDs/280checkpoints/100puntos, otras52tareas exactas, fingerprint y registros previos conservados; sólo A-01.01..05cambian de estado.5×1/4=5/4;87/2→179/4=44,75/100del cierre restante;103→108done y177→172pending. `target_acceptance` siguepending. No es porcentaje global nuevo.

Inspeccioné los resultados nuevos C1referencia15/15, rojo MFA2/2fallidos, C1final15/15, Qualityprimer intento58/59y Qualityfinal02 59/59. No sumo repeticiones, rojos ni controles del revisor a los74casos finales. La compilación de Quality contra las DLL congeladas se acredita por hashes; no la ejecuté personalmente.

## Archivos y símbolos consultados

Lectura íntegra o focal, sin atribuir auditoría exhaustiva de cada archivo:

- ROOT: `AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, `docs/EQUIPO-Y-SKILLS.md`, `docs/PLAN-A01-PASOS-081-085.md`, `docs/ACEPTACION.md` S-38..42, `docs/PLAN-CIERRE-RACKCLICK.json` A-01, propuesta privada `ledger-proposed.json`, `docs/PASOS-081-085-C1-ADMINISTRACION.md`, `docs/QA-CASOS-WASCAR.json`; cabeceras vigentes de continuidad/progreso y READMEservidor.
- Investigación/evidencia histórica: `docs/C1-CONCILIACION-S38-S42.md`, `docs/REVISION-M3-CORRECCIONES-CODEX.md`, `evidence/s1-20261023/c1-logs-d2/REVISION.md`, notas del worker de investigación/preparación. Sus resultados de octubre se leyeron; no se convierten en ejecuciones nuevas.
- R/`development/server/src/RackClick.Server/`: `AdminUserState.cs` (`UserStateStatus`, `SetOrCancelUserState`); `AdminUserPassword.cs` (`ResetOrCancelUserPassword`); `MfaStore.cs` (`RevokePendingChallenges`, `CompleteVerify`, `Burn`); `MfaStore.Enrollment.cs` (`StartEnrollment`, `ConfirmEnrollment`, `LockChallenge`, `ChallengeOpen`, `WriteAudit`); `PostgresStore.Authentication.cs` (`AuthenticateCore`); `PostgresStore.cs` (`Can`, `RequireCurrentSession`, `Session`, `QueryPermissions`); `AdminUsers.cs` (`RequireSecurity`); `AdminEffectivePermissions.cs` (`ReadUserEffectivePermissions`); `AdminGroups.cs` (`ReadUserGroups`, `ReadCustomerGroups`); focos de guards/mutación/commit en `AdminGroupMembers.cs`, `AdminCustomerGroupMembers.cs`, `AdminGrantWrites.cs`; `Program.cs` middleware/salida de errores.
- SQL: `001-foundation.sql` tablas de grupos y `014-mfa.sql` tablas/desafíos. Comparación de hashes de001–051, sin mutarlos.
- R/`development/frontend/src/AdminEffectivePermissions.jsx`: proyección de permisos/ámbitos y procedencia, conservando el escape de React.
- Pruebas: `test_a01_c1_attribution.py` selección/logs/pins; `test_c1_log_secrets.py`/`secret_present`; focos `test_admin_members.py`, `test_admin_grants.py`, `test_admin_effective_permissions.py`, `test_admin_permission_races.py`, `test_admin_user_state.py`; `test_i03_faces_gui.py`/`configure`, `test_i07_topology_api.py`/`candidate_inputs`, `ApiLab`; `MfaHttpMatrixFixture.cs`, `A01MfaAttributionTests.cs` completo, proyecto Quality y `quality.py` privado; snapshots rojo/final/final02 y sus TRX/inputs/recibos. Los restantes runners seleccionados se identifican en los16pins C1; no se presume lectura exhaustiva de todos ellos.
- Evidencia actual: manifiestos, `BUILD.json`, `C1-REFERENCIA.json`, `C1-FINAL.json`, `MFA-ROJO.json`, `MFA-INTENTO-1.json`, `MFA-FINAL.json`, `QUALITY-FINAL.json`, `FUENTES.json`, `LIMITES.json`, `RESULTADOS.md`, `REPRODUCIR.md` y diff del escritor.

## Límites

No ejecuté dotnet, PostgreSQL, navegador, VM, D, instalaciones, servicios, TLS, custodia DPAPI, recuperación portable o entre hosts, Docker ni Restore48. El coordinador ejecutó los laboratorios nuevos de Windows11/PG17.11; mi independencia consiste en lectura de código/evidencia y controles puros propios, no en reclamar otra corrida de esos59+15casos. No edité cambios que apruebo.

El logging MFA procede del pipeline real de la aplicación con proveedor de captura y clave sintética por DI en TestServer. No es stdout/stderr de MFA nativo ni prueba destinos externos, rutas no ejecutadas o volcados. Las capturas nativas C1 cubren sólo los recorridos declarados. La instalación51y aceptación visual/objetivo no se acreditan. La propuesta mantiene ambos pendientes; esta revisión no aumenta una estimación global de entrega.
