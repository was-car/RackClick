# Matriz F-10.04

| Criterio | Prueba / frontera | Resultado y límite |
|---|---|---|
| Lectores, técnicos y administradores de cliente al vencer45días | ExpiryClosesEachScopedRolesOldCookieAndOnlyConfirmedEnrollmentRestoresApi,3casos | Grupos y grants de cliente,200antes/401después; nombre de grupo no concede exención |
| Sesión anterior no da acceso | Mismos3casos, GET/POST con cookie válida anterior, snapshot idéntico | Fila todavía presente, acceso ya invalidado; no afirmar purga física hasta login válido |
| Transición revoca sesiones/desafíos | Login202tras vencimiento, conteos y auditoría | Se eliminan sesiones y consumen desafíos antiguos de ambas finalidades al materializar requisito |
| Desafío no equivale a sesión | Cookie desafío normal/renombrada, verify cruzado, start y confirm |401hasta TOTP; nuevo CSRF/sesión verificada permite proyecto y cookie vieja sigue inválida |
| Factor activo / login histórico | ExpiryDerivesVerifyRequirementAndHistoricLoginCannotTurnTheChallengeIntoASession | Desafío sin API, wrapper histórico rechaza, TOTP HTTP válido abre sesión; preparación de factor por fixture |
| Sin proveedor / contraseña errónea | MissingProviderAndHistoricLoginNeverBypassExpiryWithOrWithoutAnActiveFactor,2casos | Cookie vencida bloqueada; wrongpw no aplica enforcement;409/503sin bypass de contraseña válida |
| Rutas alternativas | Subrutas de login/verify/enroll-start, mutaciones MFA, cookie renombrada | Exactitud de excepciones y guardia central; no liberar prefijo MFA entero |
| Recuperación y global propio | MfaRestrictedRecoveryHttpTests2 + MfaLastAdministratorRecoveryTests5 + Account/Transition | Recuperación no abre API antes de factor nuevo; exención vigente sólo por ambas capacidades y factor propio |
| Revisión distinta | review/DICTAMEN.md | Favorable;6/6propios en otro PostgreSQL17.11 nuevo, detenido, sin build |

Sólo F10.04 acredita1/2. F10.05 e hitos completos permanecen pendientes; no se cambia política45 ni se restaura excepción temporalD7.
