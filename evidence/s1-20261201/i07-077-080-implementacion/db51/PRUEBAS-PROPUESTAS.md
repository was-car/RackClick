# I07 · prueba nativa y guardias51

Preparado01.12.2026 por implementador DB. **Sin ejecutar PostgreSQL/build en este agente.** `native.sql` es una fixture real que falla si se suprime/relaja el validador o los triggers de children; hace rollback de todos sus datos. Ejecutar sólo en el laboratorio nuevo identificado por coordinador, bajo READ COMMITTED, primero como owner y después como runtime con sus permisos ordinarios. No deshabilitar triggers. No se toca D/VM/QA.

## Cobertura ejecutable

`native.sql`: tamaños UTF8 compactos exactos con espacios/puntuación dentro de literales, Unicode, techo64KiB, profundidad y borde8192/8193 ordinario real; datos1:1 literal; ATS2inputs/2outputs; forma cerrada, versión, UUID nulo/malformado, tipos, cardinalidad; terminales ajenos o repetidos entre nodos; fuente catálogo en genérico; AC sin inputs/con datos/roles incorrectos/selección activa; map inicial y rollback de delete/retype/role/DC; retirada explícita antes de reducir; hardware sintético patchpanel24 en revisión sellada y metadatos exactos; fraude ordinal; borrado completo del propietario. El último NOTICE sólo se produce tras pasar las aserciones; el ROLLBACK exterior conserva el laboratorio.

## Preflight50 y atomicidad (otro destino schema50)

`preflight.sql` proporciona `pg_temp.i07_preflight51(migration_sql text)`. El runner del coordinador debe abrir una transacción owner schema50, cargar esa definición y llamar con parámetro Npgsql cuyo valor sea **el archivo051 completo real**. La fixture conserva inventario/recibos/funciones existentes, inserta un device sintético con `properties.rackclickInternalTopologyV1` sucesivamente null, objeto vacío y un mapa aparentemente válido; exige23514 + ConstraintName`inventory_internal_topology_legacy_collision` y rollback de cada subtransacción. Comprueba fila original byte-equivalente, ningún recibo51, función histórica50 exacta e inexistencia de `_v50`/triggers/funciones nuevos. Después instala51 limpio dentro de la transacción del caller, permitiendo probar Apply×2 antes de rollback. El Apply completo se prueba además en una transacción que revierte también el insert de recibos si falla. No corregir el legado durante el test.

En una nueva transacción sin colisión, Apply debe instalar51, dejar1..51 sin huecos y conservar digests001–050; repetir Apply no agrega recibos ni modifica topología/operaciones/auditoría o funciones. Modificar temporalmente digest51, retirar recibo51 o partir de50 debe hacer que `CompensationSchemaAdministration.GrantRuntimeAsync/ValidateRestoreAsync` rechacen `compensation_schema51_required` o `migration_digest_mismatch` **sin upgrade implícito**. La CLI sólo puede reflejar ese código cerrado, nunca SQL/connectionString. El test no acredita que el exportador/importador ya soporte51.

## ACL y concurrencia

- `runtime-acl.sql` comprueba con el runtime real ausencia de superuser/owner/DDL/TEMP/TRUNCATE o membresía privilegiada y presencia de funciones invoker/triggers habilitados. Sus permisos ordinarios SELECT/INSERT/UPDATE/DELETE de inventario se conservan; no nuevos GRANT de escritura de evidencias. Funciones nuevas SECURITY INVOKER, búsqueda fijada pg_catalog,public. Roles sin SELECT no ganan lectura al llamar al bool; el coordinador debe ensayar también ese rol aislado negativo.
- Dos sesiones RC: A crea mapa sobre(A,B) sin commit; B intenta eliminar/retiparB y espera la fila propietaria. Tras commitA, B debe23514 y quedar intacto. Orden inverso: B eliminaB primero; A espera y tras commitB debe23514. Mantener el UNIQUE de cable externo además de la pertenencia interna.
- REPEATABLE READ: un UPDATE device con key y un child UPDATE en aparato ya mapeado deben25001; sin U ficticios de owner/eventos/revisión/auditoría. El bool puro puede leer un snapshot coherente y devuelve sólo validez, sin adquirir autoridad.
- Compensación/replay/ACL HTTP corresponden al runner API del coordinador: device.update genérico/hardware, conflicto de revisión, mismo requestId sin segundo efecto, retirada/Undo/Redo, modificación ajena rechazada y diario/sellado/scope conservados. Probar notas/color con mapa y rechazo de perfil/dimensiones/metadatos arbitrarios; wrapper051 no sustituye validación de preview inverso.
- Dump/restore real51 a otra base nueva: guardia51, mapas/diario y Undo tras restore, constraint final válido y ACL runtime. Sin recuperación nativa probada no declarar backup51 verificado.

## Límites

No se ejecutaron esos escenarios por este agente. La puerta ROJO50 comunicada por coordinador cubre el comportamiento API ausente previo; no equivale a rojo nativo individual de cada aserción. El contrato de cierre exige el verde PG17, revisión independiente y consumidores completos; estos archivos sólo preparan evidencia reproducible para ese recorrido.
