# Paso 36 · transición a la política MFA de 45 días

12.11.2026 · F-10.03. Ejecución del coordinador y revisión independiente final. Continuación autorizada en el worktree existente; D y las instalaciones se conservan, sin operaciones de VM, commits ni publicación.

**Objetivo:** comprobar cuentas anteriores a la política, altas posteriores y persistencia de sus fechas; mantener la exención global confirmada y no reiniciar plazos al desactivar.

**Especificación:** checkpoint F-10.03 del ledger v4, decisión `DECISION-MFA-GRACIA-45-DIAS-29-10-2026.md` y conciliación v4. La antigua excepción QA temporal D7 no sustituye la exención vigente, que depende de ambas capacidades globales y sólo alcanza al factor propio.

**Arquitectura y herramientas:** reutilizar SQL 015, `PostgresStore.Migrate/CreateUser/EnsureMfaGracePolicy`, estado público y laboratorio PostgreSQL 17.11. Sólo ampliar pruebas si no aparece defecto. Mantener Npgsql directo, SQL y dependencias actuales. Compilar pruebas con binlog privado, sin reconstruir producto.

## Investigación y decisión

Reutilizar los pasos 34–35, `MfaAccountManagementTests`, `MfaGraceEnforcementTests` y la GUI ya probada. Revisar migración real y alta por API: los fixtures actuales que ponen `created_at=NULL` no demuestran por sí solos el recorrido de migración. Fuentes primarias: [ALTER TABLE PG17](https://www.postgresql.org/docs/17/ddl-alter.html), apartado de columna y valor por defecto; [fechas PG17](https://www.postgresql.org/docs/17/functions-datetime.html), `clock_timestamp`. SQL015 añade primero la columna nullable y después el default, sin política activa. Se conserva el código; sin biblioteca nueva ni otra decisión de Wascar.

## Tareas

- [x] Fijar base, criterio y hashes; contrastar evidencia existente antes de editar.
- [x] Crear `MfaGraceTransitionTests.cs`: base nueva con SQL001–014 e historial auténtico, migrador actual a48 sin inventar fechas; alta por `CreateUser` antes y después de activación, con replay que preserve fechas; desactivación de cuenta antigua/nueva y recomposición del almacén sin ampliar plazo; pérdida de capacidad global que termina la exención, sin apagar la política.
- [x] Ejecutar los cinco casos nuevos y una regresión pertinente única. Separar fixtures de calendario/sesión de un reinicio real de Windows; no afirmar prueba nativa ni habilitar QA por código.
- [x] Solicitar revisión distinta y repetición acotada en otro PostgreSQL nuevo. Corregir bloqueantes antes de acreditar sólo F-10.03; conservar F-10.04/.05 pendientes.
- [x] Actualizar evidencia, CHANGELOG, continuidad y ledger sin rebase ni pesos nuevos. Regenerar progreso → hoja maestra → plan numerado, comprobar QA personal intacta y escanear la selección.

## Focos de revisión

No rellenar fechas históricas desconocidas. Las cuentas creadas antes de la activación reciben el plazo completo desde ella aunque ya tengan fecha conocida. Las posteriores usan su creación persistida. El replay y una nueva instancia de `PostgresStore` no cambian fechas. Desactivar el factor no desactiva la política ni renueva gracia. Los nombres de grupos, ámbitos de cliente y el antiguo D7 no conceden exención global. No acreditar el enforcement completo del paso 37 por repetirlo como regresión.
