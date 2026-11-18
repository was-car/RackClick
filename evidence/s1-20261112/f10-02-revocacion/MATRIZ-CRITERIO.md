# Matriz F-10.02

| Exigencia | Prueba actual | Resultado / alcance |
|---|---|---|
| Revocar sesiones/desafíos | AccountManagement14, Closure2 y cambios concurrentes nuevos | Revocación de todos los accesos del destino, con conteos de auditoría; no otras cuentas. |
| Concesión no eleva password-only | NewGlobalGrantsOrGroupMembershipNeverUpgradeAPasswordOnlySession (2casos) | APIs de grants/membership reales;403sinmutaciones y marcador MFA nulo. Nueva sesión verificada como control positivo. |
| Dos intenciones, misma revisión | DifferentConcurrentChangesAtTheSameRevisionCommitOnlyOneAndRevokeAllTargetAccess | Dos peticiones observadas bloqueadas, un commit y un412, sin efectos del perdedor. |
| Duplicado simultáneo | ConcurrentIdenticalRequestReturnsOneReceiptAndDoesNotRepeatRevocationOrAudit | Misma respuesta/revisión única, una auditoría/recibo. |
| Revocación durante espera | AuthorityOrSessionRevokedWhileWaitingCannotAuthorizeTheQueuedChange (2casos) | Bloqueo observado, fixture revoca antes de liberar,401/403sin cambio objetivo. |
| Atomicidad | AuditFailureRollsBackPolicyFactorSessionChallengeRecoveryAndRevision + FailureInReceiptAfterAuditRollsBackEveryRevocationAndRevisionAndAllowsANewAttempt | Fallos de auditoría y recibo no dejan aplicación parcial. |
| Revisión distinta | review/DICTAMEN.md | Favorable;7/7repetidos en otro clústerPG17.11, detenido, sinbuild. |

Sólo F10.02 acredita1/2. V4, pesos, alcance45/exención, .03–.05 y hitos completos conservados. La lectura de estado/otras funciones no se redefine como operación MFA por este paso.
