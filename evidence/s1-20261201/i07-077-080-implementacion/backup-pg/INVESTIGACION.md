# I07 · prueba nativa de backup/restore y concurrencia

01.12.2026. Encargo de pruebas exclusivamente: nuevo `test_i07_topology_backup_pg.py` y esta evidencia. Producto, SQL, otros tests, candidata, D/VM/QA, dependencias e instalaciones fuera del alcance.

Reutilización inspeccionada: TopologyApi/InventoryPostgres para bootstrap, roles, HTTP tipado, snapshot, trazado y compensación; MatrixLab/configure/pg_support para un cluster nuevo y cuentas separadas. CLI compilada `--compensation-schema`: policy proporciona exactamente tres exclusiones DATA; prepare-runtime aplica permisos y ValidateRestore, no existe operación validate-restore independiente. CompensationBackupRestoreContract conserva schema/diario/consentimientos y sólo omite DATA de las tres colas. SQL051 establece aislamiento RC y rechazo25001 para RR; retype inválido debe23514.

Fuentes PostgreSQL17 consultadas 01.12.2026: [pg_dump custom y exclusiones](https://www.postgresql.org/docs/17/app-pgdump.html), [pg_restore no-owner/no-acl y transacción](https://www.postgresql.org/docs/17/app-pgrestore.html); reutilizadas fuentes de locks/constraint triggers de db51. No incorporar biblioteca o fuente ajena. Compatibilidad: herramientas17 fijadas en toolchain existente y candidata completa externa51; no descargar ni actualizar.

Prueba propuesta: crear mapa/UUID/cables y operación real mediante HTTP; pg_dump custom con --no-owner y las tres exclusiones DATA; pg_restore --no-owner --no-acl --single-transaction en base/owner nuevos; CLI prepare-runtime y comparación exacta de tablas no excluidas, digests/historia/partes, queues vacías; nuevo login, replay, Undo/Redo y trazado. Concurrencia mediante dos psql runtime vivos: observar espera real en pg_stat_activity, liberar owner, rechazo23514, bytes del inventario/diario y xmin del owner conservados fuera del UPDATE explícito; RR25001 sin efectos.

Estas pruebas no son una instalación Windows portable ni QA de Wascar. Credenciales, pgpass, dumps y logs sólo bajo nuevo R/.local; evidencia pública se limita a pins, contadores y resultados medidos. Investigación y preparación no acreditan ejecuciones.
