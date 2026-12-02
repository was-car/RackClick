# I07 · backup PostgreSQL51 y concurrencia · resultado real

01.12.2026. **PASS:** dos pruebas reales de backup/concurrencia y un refuerzo focal de concurrencia, PostgreSQL17.11 sobre Windows11. Candidata51-03 de79archivos: manifest`643e7e53e911de5d32c0bae651e652322f471b5aded45e77fb6bb15d26ce322e`, DLL`43ab34fdd85af155fe4e3d6304596a87362e7de88bf2471ecd8d38059bdaef73`. Candidata conservada; laboratorios y servidores detenidos.

Único archivo de test añadido: `development/server/tests/test_i07_topology_backup_pg.py`. Se importaron TopologyApi, InventoryPostgres, ApiLab/MatrixLab, configure, Client y ApiResult; no se editaron esos auxiliares ni producto/SQL/otros tests. CLI compilada consultada: CompensationSchemaCommand(policy/filterRestoreList/prepare-runtime), CompensationSchemaAdministration(GrantRuntimeAsync/ValidateRestoreAsync) y CompensationBackupRestoreContract. La investigación y fuentes oficiales constan en INVESTIGACION.md.

## Backup y restauración nativos

Fixture sintética creada mediante HTTP: Dose pasiva, dos cables externos, extremos con UUID, mapa tipado `device.update`, revisión, operación y diario originales. Se ejecutó pg_dump custom real, `--no-owner` y exactamente las tres exclusiones DATA devueltas por la CLIpolicy. El archivo y su TOC quedaron privados. Destino: base vacía, owner nuevo y runtime distinto; pg_restore real con `--no-owner --no-acl --single-transaction --exit-on-error`, sin bootstrap ni cambios de datos para hacer pasar el restore. `prepare-runtime` ejecutó la validación nativa51 y aplicó ACL del runtime.

- 70tablas no excluidas y5010filas comparadas exactamente antes de login en destino, incluidas propiedades, puertos/conexiones,51recibos de esquema y132partes del diario. También secuencia de eventos exacta.
- Las colas tenían20filas en origen y0en destino; schema de las tres colas conservado. El filtro de TOC no necesitó exclusiones adicionales: el dump ya las había omitido.
- ValidateRestore confirmó10journals y10operations; mapa nativo válido y runtime sin propiedad/DDL/TEMP/privilegios de modificación de evidencias.
- Login nuevo en destino; snapshot/UUID/mapa/cables exactos, replay del request original con recibo y filas idénticos, Deshacer/Rehacer con preview y ACK nativos, y trazado real después de restaurar. Origen intacto después de esos cambios del destino.
- Archivo privado793254bytes, SHA256`8a9b433f8186cf4adcd616d2c16ab63d39672510236a4a786aa4901184d4288f`. El dump contiene sólo fixture de laboratorio, incluidos usuarios sintéticos; no se incluye aquí.

## Dos sesiones y aislamiento

Dos procesos psql autenticados como runtime, transacciones RC distintas. A sostuvo la fila del aparato mediante un UPDATE explícito del mapa; B intentó retipar grupo/puertos. Se observó `wait_event_type=Lock` real en pg_stat_activity antes de liberar A. B terminó23514 por `inventory_internal_topology`, sin cambios confirmados de inventario/diario. Una edición válida de puerto bajo RC se confirmó después y conservó el xmin del aparato: el trigger no realizó un UPDATE artificial del propietario. Actualizaciones de dispositivo y child en RR se rechazaron25001, conforme a SQL051, conservando filas y xmin; RR no usa23514 porque la guardia rechaza el aislamiento antes de validar el mapa.

## Comandos, versiones de test y salida

Comando base:

```text
C:/Python312/python.exe -B development/server/tests/test_i07_topology_backup_pg.py --workspace C:/RackClick_SVR --candidate C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/i07-7780-20261201/candidate51-03 --expected-manifest-sha256 643e7e53e911de5d32c0bae651e652322f471b5aded45e77fb6bb15d26ce322e --output NUEVO_DIRECTORIO_PRIVADO_R_LOCAL
```

Primera ejecución: R/.local/i07-backup-pg51-03-a;2tests,0fallos,0errores;40,219s totales. TestSHA`03ba6d87b49dbf61925f2aaa16a31771a1878763f3873a9b0075c65fc3e7159c`.

Después se reforzó exclusivamente la prueba de concurrencia con el child UPDATE válido confirmado, porque un rollback por sí solo escondería un UPDATE artificial incorrecto del trigger. Segunda ejecución con `--case concurrency`: R/.local/i07-backup-pg51-03-b;1test,0fallos,0errores;20,890s. Test finalSHA`ab31f5b670e7b8d25147b9ed276c9793675f91bdfd1dadfaee1073081a7a8e4f`. El método de backup no cambió entre ambas versiones; no se presenta la segunda ejecución focal como repetición del backup. AST y CLIhelp también comprobados. Los dos result JSON saneados acompañan esta evidencia; logs, cuentas, pgpass, SQL de sesión y dump sólo permanecen bajo .local.

## Hallazgos y límites

Sin hallazgos bloqueantes en los dos recorridos probados. La distinción RR25001/retype23514 queda registrada para evitar atribuir un SQLSTATE distinto al observado. Estas ejecuciones no prueban recuperación MFA portable, revocación de sesiones del instalador, NAS/retención, otra versión PostgreSQL, una instalación Windows limpia o el paquete portátil. El origen tenía0consentimientos históricos: el restore validó esa ausencia, y los nuevos ACK/Undo/Redo se generaron en destino; no se acredita transporte de todos los historiales por ese caso vacío.

Cero builds, instalaciones, cambios de producto, Git, navegador/Edge, D/VM/QA previa, dependencias o datos reales. El restore usó el mismo cluster nuevo con otra base/owner; no acredita traslado a otro host. La adopción y la revisión independiente del conjunto quedan al coordinador/Wascar. Índice43,50/100 conservado; no crea porcentaje ni peso nuevo.
