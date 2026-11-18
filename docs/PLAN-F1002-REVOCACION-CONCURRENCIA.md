# Paso35 · revocación y concurrencia de administración MFA

12.11.2026 · F-10.02. Ejecución por el coordinador y revisión independiente al finalizar. Continuación autorizada sobre el worktree existente; sin commits, publicación ni acceso a D/VM/servicios instalados.

**Objetivo:** contrastar revocación de sesiones/desafíos, concesiones que no convierten una sesión de contraseña en sesión MFA, cambios concurrentes y rollback. Especificación: checkpoint F-10.02 del ledger v4 y decisión45días del29.10. No modificar pesos ni política.

**Arquitectura:** reutilizar PostgresStore y Laboratory de MfaAccountManagementTests, PostgreSQL17.11 nuevo y rol runtime sin DDL. Extender cobertura del comportamiento existente; producción sólo cambiaría ante defecto reproducido, con negativo previo. No hay cambios visibles ni nueva candidata Windows.

## Investigación y decisión

Reutilizar el paso34 y los tests de administración/gracia/HTTP, sin recontarlos como ejecuciones nuevas. Contrastar bloqueo de Systemhaus, comprobación de sesión/autoridad vigente y transacción común de política, factores, códigos, sesiones, desafíos, revisión, auditoría y recibo. Fuentes primarias consultadas: [bloqueos PG17](https://www.postgresql.org/docs/17/explicit-locking.html) y [pg_stat_activity PG17](https://www.postgresql.org/docs/17/monitoring-stats.html). Reutilizar Npgsql/SQL existentes; sin bibliotecas ni cambios de versión. Los focos esperan bloqueos observados en PostgreSQL, no suponen concurrencia por un retardo fijo.

## Tareas

- [x] Auditar pruebas y evidencia existentes; fijar hashes de producto y metadatos de entrada.
- [x] Añadir `MfaAdministrationConcurrencyTests.cs`: concesión real a sesión password-only; dos cambios con igual revisión; duplicado concurrente de una petición; revocación de autoridad y de sesión durante espera; fallo tardío de recibo que revierte el cambio completo. Controles positivos antes/después y snapshots en rechazos.
- [x] Compilar sólo pruebas con binlog privado y ejecutar focos nuevos + regresión afectada una vez sobre binarios finales, en PG nuevo. Conservar fallos de fixture si aparecen; no presentar cobertura verde inicial como defecto corregido.
- [x] Revisión distinta, con repetición acotada en otro laboratorio. Resolver hallazgos antes de acreditar únicamente F-10.02; mantener36–38 pendientes.
- [x] Actualizar resultados, matriz, continuidad, CHANGELOG y ledger; regenerar progreso→hoja maestra→plan numerado y verificar. Escanear selección sin secretos, preservar QA personal y D.

## Revisión

Comprobar que una concesión no cambia `mfa_verified_at`; que el conflicto deja un solo commit; que el replay no duplica auditoría; que la espera no conserva autoridad/sesión revocadas; y que un fallo después de insertar auditoría revierte también revocaciones y revisión. Los fixtures no prueban DPAPI, token de servicio ni instalación Windows. La GUI ya contrastada en34 se reutiliza por invariancia.
