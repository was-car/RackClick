# Dictamen independiente · paso 38 / F-10.05

16.11.2026, fecha de informe según el cliente. Revisión distinta de la implementación y de la preparación del cierre. Worktree `C:\RackClick_SVR\.local\github-installable-20261112\worktree`, HEAD `25c6226e0c82696e496e483e506035cd7cade4fa`. Sólo escribí este dictamen y auxiliares propios bajo `C:\RackClick_SVR\.local\f1005-review`; no edité los cambios que apruebo, pruebas, ledger, resultados anteriores o QA personal. Conservé el árbol concurrente de la raíz y D.

## Dictamen y gravedad

**Favorable al cierre técnico de F-10.05 y del criterio técnico conjunto F-10 conforme a la decisión de 45 días/exención global.** Sin hallazgos nuevos P1/P2/P3 confirmados en el alcance examinado. Las fuentes, aserciones y recibos conservados cubren API/panel propio y administrativo, autoridad/reautenticación, revisión/idempotencia/auditoría, último administrador, revocación, concesiones sin acreditar MFA, concurrencia/rollback, transición y exigibilidad. No se necesitó modificar producto ni repetir una suite para este cierre.

La conclusión permite conciliar implementación, pruebas y revisión técnicas como `done`. También permite `integrated_current_candidate=done` **exclusivamente como contenido de artefacto20**, identificado y contrastado por sus bytes. `target_acceptance` permanece **pending**: no hay New20/reinicio nativo20 ni aceptación completa de Wascar acreditados por este bloque. El hito de contenido no demuestra funcionamiento bajo SCM, Restore48 o custodia operativa; esos pendientes y las integraciones operativas de F-07/F-08/F-09/F-11 conservan sus criterios propios.

## Contraste del criterio completo

| Condición | Código y evidencia contrastados | Conclusión y límite |
|---|---|---|
| Panel/API own y administración ajena | `MfaAccountEndpoints.MapMfaAccounts`, `MfaAccountPanel`, `AdminUsers`, `ServerApp`; gestión14, cierre2, HTTP3, Node66 y Edge1/8 de34 | Estado, enable/disable/reset y recibos por actor/usuario. El panel usa flags del servidor, confirmación y contraseña propia; conserva EN/DE/ES y escape de React. El recorrido de Edge es previo, con proveedor DI sintético. |
| Autoridad vigente y reautenticación | `ChangeMfaAccount`, `RequireMfaManagementActor`, `MfaSessionVerified`, `RequireSecurity`, `RequireCurrentSession` | Administrar otra persona exige `security.manage` global y sesión MFA; la ruta administrativa no sustituye la contraseña de la ruta propia. Un factor propio activo exige sesión verificada. Revalida tras bloquear contexto y destino. |
| Ámbitos y exención | `Can`, `MfaAccountState`, `MfaGraceDueSql`; gestión, gracia, transición y Boundary | La exención exige ambas capacidades globales actuales, sin ámbito cliente/grupo de clientes. Nombres de grupo y administración de cliente no la conceden. Retirar una capacidad termina la exención. Sólo permite desactivar el factor propio; no el ajeno vencido ni cancelar pending. |
| Revisión, replay y auditoría | `LockOperation`, `ChangeMfaAccount`, `ReadMfaChangeStatus`; gestión/cierre/concurrencia/HTTP | Intención ligada a acción, actor, destino y revisión; replay exacto, conflicto explícito y una revisión/operación/auditoría. Estado, recibo y auditoría no incorporan semilla, QR, contraseña o ciphertext. El diario del adaptador admite sólo la intención pública cerrada. |
| Revocación y concesiones | Gestión MFA, `SetOrCancelGrant`, `SetOrCancelGroupMember`, `MfaSessionAllowedSql`; concurrencia7 y Boundary6 | El cambio MFA revoca sesiones/desafíos y retira códigos cuando corresponde. Grants y afiliación reales no rellenan `mfa_verified_at`: una sesión de contraseña sigue sin poder administrar MFA ajeno. La sesión verificada del control positivo es fixture, no un TOTP de producción. |
| Concurrencia y rollback | `MfaAdministrationConcurrencyTests`, fallo de auditoría existente y fallo tardío de recibo | Esperas observadas con `pg_blocking_pids`, una confirmación ante revisión común, misma intención sin duplicación y autoridad/sesión retirada durante espera rechazada. Rollback compara las tablas declaradas. La retirada durante espera usa SQL controlado del fixture; no una API administrativa concurrente ni todas las intercalaciones posibles. |
| Transición y plazo persistido | SQL015, `SchemaMigrations`, `CreateUser`, `EnsureMfaGracePolicy`, `MfaAccountState`; Transition5 | Migración real14→48 preserva creación histórica desconocida NULL y no activa política. Alta HTTP antes/después del rollout, replay y recomposición conservan creación/activación/deadline. `ON CONFLICT DO NOTHING` evita renovar la activación. Desactivar no amplía plazo. Recomposición no equivale a reinicio Windows. |
| Exigibilidad y sesiones anteriores | `Session`, `RequireCurrentSession`, `AuthenticateCore`, `EnforceMfaGrace`; Grace7 y Boundary6 | Lector/técnico/administrador de cliente con grants reales y cookie HTTP anterior pierden acceso al vencer; la fila puede seguir presente. Después de contraseña válida, la transición materializa revocaciones y audita una vez. Sesiones ya verificadas conservan vigencia. Calendarios antiguos son preparación de laboratorio. |
| Rutas alternativas y desafíos | Middleware de `Program`, `Authenticate`/`Login`, `CompleteVerify`, `StartEnrollment`, `ConfirmEnrollment`, `RedeemRecoveryCode`; Boundary/RestrictedRecovery | Cinco excepciones API exactas; subrutas y desafío renombrado como sesión no abren API. Start/verify incorrecto/recuperación no conceden sesión normal. Sólo factor confirmado emite sesión/CSRF nuevos. Proveedor ausente falla explícitamente, sin fallback password-only exigible. |
| Último administrador y pending | `MfaLastAdministratorRecoveryTests`, guardas administrativas y recuperación restringida | Se conserva identidad/autoridad al recuperar, se rechaza desactivar la última cuenta y disable no cancela reenrolamiento pendiente, incluso con fixture verificado/global exento. No sustituye la emergencia operativa de pérdida de claves. |

Se contrastó el diff del guion de Edge: tres esperas comprueban `matches(':disabled')`, incluyendo fieldset padre, y se añade diagnóstico de estados. No elimina aserciones, cambia el limitador ni reintenta un POST. Los dos fallos de Browser y los fallos de preparación de fixtures de36/37 siguen registrados; no son correcciones funcionales del producto ni una secuencia originalmente verde.

## Verificación ejecutada por este revisor

Windows de desarrollo, Python `C:/Python312/python.exe`, comprobaciones de lectura y cálculos locales. Los tres comandos siguientes terminaron **exit0/PASS**:

```text
C:/Python312/python.exe -X utf8 -B C:/RackClick_SVR/.local/f1005-review/audit_integrity.py
C:/Python312/python.exe -X utf8 -B C:/RackClick_SVR/.local/f1005-review/check_candidate_content.py
C:/Python312/python.exe -X utf8 -B C:/RackClick_SVR/.local/f1005-review/check_closure_inputs.py
```

- **99 entradas de manifiestos FUENTES y 33 de REUTILIZACION previos** coinciden, contando sus repeticiones entre bloques; no son99 fuentes distintas. Los cuatro documentos38 contrastan26 fuentes distintas,14 referencias heredadas y28 referencias de reutilización, también verificadas por este revisor.
- **48/48 SQL** coinciden entre fuente y `Quality/bin/Release/net10.0/database`. Diff de producto/SQL/frontend desde HEAD vacío y ninguna fuente de producto no seguida por Git en los directorios comprobados. Se conservan las cuatro clases de pruebas nuevas y el cambio de esperas Browser; no los implementé.
- Se recalcularon hashes y leyeron mediante XML los contadores/casos de **15 referencias correspondientes a12 TRX distintos del autor**, incluidos los intentos fallidos, y **4 TRX de revisores anteriores**. Esos cuatro revisores ejecutaron2/7/5/6 repeticiones; no se suman como casos nuevos ni ejecuciones de este revisor.
- La unión por identidad de caso coincide: **51 casos PostgreSQL distintos** =44 del último foco +7 de concurrencia. Las regresiones24/33/31/44 se solapan. Desglose: gestión14, cierre2, concurrencia7, HTTP3, gracia7, transición5, exigibilidad6, último administrador5 y recuperación restringida2. Los recibos originales registran PASS sin omitidos en sus ejecuciones finales; no se ejecutó una suite51 en este cierre.
- **76/76 archivos** de distribución y los mismos76 dentro del bundle coinciden con el manifiesto; manifiesto exacto y **5/5 ZIP** conservan tamaños/hashes. La integridad del coordinador añade79 entradas con metadatos en bundle/core y las relaciones anidadas; se cotejó con los pines recalculados y el dictamen previo de paquete20.
- Fingerprint v4 recalculado `e7a85f3f5f95421bed4b4aecd190a2190910634be52f2208d3d8f59b101ae9ee`,53 resultados/280 checkpoints/100 puntos. El ledger seguía en2447/84 durante la revisión, SHA256 `cceafa976e047be2e8f8591662a7f96b626370408246def350cf7d9752ee6fe2`.

Salidas propias: `integrity-result.json`, `candidate-content-result.json`, `closure-inputs-result.json` bajo `.local/f1005-review`. Incluyen los recibos comprobados y el cálculo de unión. **No ejecuté pruebas PostgreSQL, Node o Browser, MSBuild, instalación, VM, SCM o consultas a bases de datos en este bloque.** La ejecución fresca es la comprobación de integridad y lectura crítica. No abrí credenciales, transcripciones ni binlogs.

## Atribución reutilizada y artefacto20

Se leyeron resultados, matrices y dictámenes de34–37:24/24PG,33/33PG,31/31PG y44/44PG del coordinador, con2/7/5/6 propios de sus revisores. Los66/66Node y Edge1/1 con8 comprobaciones proceden de34 y conservan esa atribución; Node se contrasta por recibo y dictamen anterior, no por otra ejecución de este revisor. F-07.05/F-08.02 aportan trazabilidad previa con sus versiones y límites, sin convertir sus pruebas históricas en actuales de48.

Identidad actual: servidor `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`, pruebas `3ed633483a1da58ab7b092e7555ea40711888c5e26787a4e20e5ffe7edfc84f6`, frontend `03537b7f59e0d71ef83f45401a95377578f716ce26030ab9ff6086570c017ef4`. Perfil `schema48-admin-data-01`, manifiesto `f7b971f31dd5f424dbce35c9c18a4c6c75c8968f31d10c5df8bbfe215e5b8a53`.

El recibo original de paquete20 declara `installed=false`/`adopted=false` y publicación20 declara ausencia de New20/reinicio. Los recibos B19 observan proveedor/política45/exención después de reinicio, con factor `none` y frontend distinto: no prueban TOTP en B ni20. `QA-MFA10-WASCAR.md` registra satisfacción del usuario con su cuenta administrativa10; no atribuye todos los negativos ni aceptación actual completa. Esta revisión no cambia esas observaciones ni sus casillas.

El cierre no certifica ausencia universal de secretos en historial/logs/paquetes, todas las familias de reautenticación de F-11, custodia/DPAPI/SID efectivos de la nueva candidata, rotación/pérdida de claves, Restore48, otro host, TLS nativo20 o QA/adopción completa. Los HTTP examinados usan TestServer o Kestrel loopback con material/DI sintéticos según sus recibos; las simulaciones de fechas y sesiones verificadas están declaradas.

## Entradas selladas y conciliación

Se revisaron los cuatro documentos38 antes de conciliar estados; copias de esos bytes quedan en `.local/f1005-review/reviewed-inputs`. Sus hashes de entrada son:

| Documento | SHA256 revisado |
|---|---|
| MATRIZ-CIERRE.md | `dae3f0239bac2af4b3fca4a3071cdcceb3f7d02b59e630392ad7fe562862e72d` |
| RESULTADOS.md | `6597642c6fe34f87439faee94a38b30573abe6fe80241a055eec2bd89493b5c7` |
| INTEGRIDAD.json | `1908cce18ce878f54539cb34db2fb8d274c4fd2916fc9f46008e11649aad6aa1` |
| REUTILIZACION.json | `8c7cca3b5765b23557af59fd8d5787f7a62d4309cf2a1883fd570d0d41f838ab` |

Archivos/símbolos consultados adicionales a la tabla: AGENTS/briefing, planes34–38, decisión29.10, conciliaciónv4, ledger y `progress_report.scope_fingerprint/validate`; los cuatro `RESULTADOS/FUENTES/PRUEBAS/REUTILIZACION` y dictámenes previos; `MfaAdministrationClosureTests`, `MfaAdministrationConcurrencyTests.WaitForBlocked`, `MfaGraceTransitionTests.CreationHost/LegacyDatabase/Times`, `MfaGraceAccessBoundaryTests.Host/AddScopedUser/Expire/Code`, `MfaAccountManagementTests.Laboratory`, gracia/HTTP/último administrador/recuperación restringida; SQL015 y cadena001–048, manifiesto de distribución20, recibo/revisión/publicación de paquete20 y observaciones B19/QA10. Las fuentes de autenticación, ámbitos, MFA y frontend se identifican en la tabla y en INTEGRIDAD.

Es coherente acreditar **sólo F-10.05 pending→done con su1/2 existente**:2447/84→2489/84 = **29,63/100 del cierre restante**, frente a29,13 previo. Los hitos conciliados no suman puntos adicionales ni alteran53/280/100, pesos, dependencias u otras tareas. No es un porcentaje global nuevo del producto. La aceptación del objetivo permanece pending. Este revisor no aplica el ledger, publica, adopta ni opera D; el coordinador puede conciliar los metadatos conforme a este dictamen conservando estas entradas.
