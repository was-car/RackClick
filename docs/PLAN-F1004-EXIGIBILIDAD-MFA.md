# Paso 37 · obligatoriedad MFA tras 45 días

12.11.2026 · F-10.04. Coordinador implementa cobertura y revisor distinto contrasta el resultado. Continuación autorizada en el worktree existente, conservando33–36. D y las instalaciones no se consultan; sin commits ni publicación.

**Objetivo:** comprobar exigibilidad para lectores, técnicos y administradores de cliente, sesiones anteriores y rutas alternativas; conservar la exención propia del global por ambas capacidades. Especificación: checkpoint F-10.04 v4 y decisión45 del29.10.

**Arquitectura:** reutilizar PostgresStore, middleware, MfaStore y laboratorio PG17.11 con runtime sin DDL. El vencimiento invalida inmediatamente el acceso de la cookie aunque su fila todavía exista. Después de contraseña válida, la transición que materializa el requisito elimina sesiones/consume desafíos. Un desafío nunca equivale a sesión API.

## Investigación y decisión

Reutilizar los pasos34–36, F-07.05 y F-08.02/recuperación restringida, con sus hashes y límites. Revisar las cinco excepciones exactas del middleware, login HTTP/histórico y las guardias de verificación/enrolamiento/recuperación. Fuentes primarias: [PG17 fechas](https://www.postgresql.org/docs/17/functions-datetime.html), ya contrastada, y [OWASP MFA](https://cheatsheetseries.owasp.org/cheatsheets/Multifactor_Authentication_Cheat_Sheet.html) para separar verificación, recuperación y cambios de factor. Ninguna guía sustituye la política45/exención confirmada. No introducir biblioteca ni cambiar implementación sin defecto reproducido.

## Tareas

- [x] Fijar base, criterio e invariantes de producto; distinguir revocación lógica de borrado físico y reutilizar la evidencia vigente.
- [x] Añadir `MfaGraceAccessBoundaryTests.cs`: tres roles HTTP con cookie anterior válida → vencimiento →401en lecturas/mutaciones sin cambios; login202sin sesión y acceso sólo después de confirmar TOTP nuevo. Probar factor activo con verify real, login histórico sin sesión, proveedor ausente (dos casos), desafío renombrado/subrutas no exentas.
- [x] Ejecutar seis casos nuevos y una regresión pertinente sobre binario final, con binlog privado al compilar sólo pruebas. Mantener límites del host DI y del reloj de fixture; no afirmar instalación/DPAPI/SCM.
- [x] Revisión distinta y repetición acotada en otro PG nuevo; resolver bloqueantes antes de acreditar exclusivamente F-10.04. F-10.05 y aceptación completa permanecen pendientes.
- [x] Actualizar evidencia, CHANGELOG, continuidad y ledger sin pesos/rebase nuevos. Regenerar progreso → hoja maestra → numerado, verificar QA personal intacta y selección sin secretos.

## Focos de revisión

Comprobar que los tres perfiles tienen permisos reales y acceso positivo antes/después del corte, no sólo nombres de rol. Los fallos de contraseña no ejecutan enforcement ni recuperan acceso. Los logins históricos y el proveedor ausente nunca abren sesión exigible. Las excepciones de rutas son exactas y el cambio de nombre de cookie no convierte un desafío en sesión. La exención global no sirve para desactivar factores ajenos ni cancelar reenrolamiento pendiente. No recontar tests ni acreditar cierre conjunto38 por regresión.
