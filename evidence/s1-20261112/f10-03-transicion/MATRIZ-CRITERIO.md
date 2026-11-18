# Matriz F-10.03

| Parte del criterio | Comprobación | Límite |
|---|---|---|
| Existentes desde activación, sin fechas inventadas | RealSchema14MigrationPreservesUnknownCreationAndDoesNotActivateOrRestartGrace: historial14 auténtico, migrador48, NULL preservado y política ausente antes de activar | Migración PG, no instalador/Restore; identidad y cliente sentinel, no inventario completo |
| Existentes con creación ya conocida | HttpAccountsBeforeAndAfterRolloutUsePersistedDatesAndReplayNeverRenewsThem: POST real anterior al rollout, deadline activación+45 | Activación explícita del helper; proveedor del host desactivado |
| Altas posteriores desde su creación | Mismo caso HTTP: segundo POST con rollout antiguo, creación+45 y replay sin cambios | Fecha antigua del rollout controlada por fixture |
| Activación persistida | Nueva fuente/Store, Migrate y Ensure repetidos; RealProviderRolloutInitializationIsPersistedAndNeverRestarted reutilizado/repetido | Recomposición de aplicación/conexiones, no reinicio nativo |
| No renovar al desactivar | DisablingAnOldOrNewFactorAndRecomposingTheStoreNeverRestartsItsDeadline,2casos; fecha, deadline y días conservados tras nuevo login | Factor de fixture, sin TOTP real |
| Exención global confirmada distinta de antigua D7 | GlobalExemptionHasNoTemporaryExpiryAndEndsWhenOneGlobalCapabilityIsRemoved; ambas capacidades actuales, política activa y retirada por API | No decidir otra política ni restaurar bypass temporal; ámbitos cliente ya cubiertos en regresión |
| Revisión independiente | review/DICTAMEN.md | Favorable;5/5repetidos en otro PostgreSQL17.11 nuevo, detenido, sin build |

Sólo F10.03 acredita1/2. V4, pesos y estados.04/.05 conservados. No usar RequireAll inmediato como prueba de gracia45.
