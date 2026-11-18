# Matriz de cierre técnico F-10

16.11.2026. Sólo lectura y conciliación de evidencia actual; no nueva implementación ni ensayo de VM.

| Condición del cierre v4 | Fuente y evidencia | Alcance verificado / límite |
|---|---|---|
| Panel/API por usuario, own y administrativo | `MfaAccountPanel.jsx`, `MfaAccountEndpoints.cs`, `MfaAccountManagement.cs`; F10.01, Node66 y Edge1/8 | Mi seguridad y usuario seleccionado, enable/disable/reset, estado y recibos; EN/DE/ES. Mismo frontend20. |
| Autoridad global y reautenticación | `RequireMfaManagementActor`, `MfaSessionVerified`; AccountManagement14, Closure2 y DashboardHTTP3 | Administración ajena con security.manage global+sesiónMFA; propia con contraseña y MFA cuando corresponde. No QR/semilla de otra persona. |
| Exención propia por ambas capacidades | `MfaAccountState`, `MfaGraceDueSql`; AccountManagement, Grace7 y Transition5 | Ámbito cliente/nombre de grupo no exime. Quitar una capacidad termina exención; pending no se cancela por desactivar. No antigua excepción temporalD7. |
| Revisión, idempotencia y auditoría | `ChangeMfaAccount`, `LockOperation`; AccountManagement, Closure2 y Concurrency7 | Recibo exacto, operación/actor/recurso ligados, una auditoría/revisión, conflictos explícitos. No secretos en estados/recibos. |
| Revocación y concesiones | Gestión transaccional y `MfaSessionAllowedSql`; F10.02/F10.04 | Cambio MFA retira sesiones/desafíos. Grants/afiliación no rellenan marcador MFA de una sesión de contraseña. Cookie vencida deja de servir aunque exista su fila. |
| Concurrencia y rollback | Concurrency7 con bloqueo PostgreSQL observado, fallo de auditoría y fallo tardío de recibo | Un commit ante revisión común, replay no duplica, autoridad/sesión retirada en espera rechazada y rollback íntegro de tablas declaradas. No todas las intercalaciones posibles. |
| Fechas y transición de existentes/altas | SQL015, `Migrate`, `CreateUser`, `EnsureMfaGracePolicy`; Transition5 | Esquema14auténtico→48 sin fechas inventadas ni activación por migración. Alta HTTP antes/después de rollout y replay. Recomposición, no reinicio Windows. |
| Plazo no renovado al desactivar | AccountManagement, Closure2 y Transition5 | Deadline/días/creación/activación preservados, login durante gracia y exención propia después. |
| Exigibilidad para lector/técnico/admincliente | Boundary6 y Grace7 | Cookies HTTP previas200→401, grants reales y guardia actual. Sesiones ya verificadas mantienen vigencia. |
| Rutas alternativas, desafíos y proveedor ausente | `Program.cs`, autenticación y MfaStore; Boundary6 y RestrictedRecovery2 | Excepciones exactas; subrutas/cookie renombrada no abren API. Authenticate/Login históricos no evitan requisito. Enroll/verify/recover no dan acceso sin completar el factor exigido. |
| Último administrador y recuperación pendiente | LastAdministrator5 y RestrictedRecovery2, referencias F08/F09 | No cancelar pending ni entrar con factor anterior tras reset/recuperación. El módulo no sustituye custodia/procedimiento operativo de pérdida de claves. |
| Negativos revisados por otro autor | Dictámenes sellados F10.01–.04 y nueva revisión conjunta | Repeticiones propias2/7/5/6registradas; revisión final independiente favorable registrada en review/DICTAMEN.md. |
| Contenido integrado en candidata actual | Perfil48-admin-data-01; manifiesto+76archivos/3metadatos, cinco ZIP y relaciones anidadas | Artefacto20 íntegro con DLL768/frontend035 ya probados. No significa New20/reinicio/Restore48 ensayados. |
| Aceptación manual cuando corresponda | `QA-MFA10-WASCAR.md`, recibos B19 y publicación20 | Parcial histórica de administración; aceptación del criterio actual completo y operación instalada20 pendientes. D no se consulta ni modifica. |

## Hitos conciliados tras el dictamen

- `definition_confirmed`: conservar `done`, decisión45/exención ya confirmada y v4 vigente.
- `implementation_complete`: `done` técnico, por F10.01–.04 y la matriz completa, sin otra feature.
- `technical_tests_same_scope`: `done` por reutilización verificada:51casosPGdistintos,66Node y Edge1/8; no nuevas ejecuciones.
- `independent_review_same_scope`: `done`, con nuevo dictamen conjunto favorable.
- `integrated_current_candidate`: `done` como contenido de candidata20 sellada, con límite expreso de no ensayo nativo20.
- `target_acceptance`: **pending**. Wascar y ensayo operativo mantienen su evaluación real; no se fabrican resultados.

Sólo F10.05 acredita1/2punto. No cambia pesos ni estados de otros módulos/dependencias, y no cuenta otra vez casos o revisiones como trabajo distinto.
