# I07 · segundo rojo sobre archivo legado

Ejecución nueva en Windows11/PostgreSQL17.11, iniciada `2026-12-01T08:02:51.523087+00:00`, duración17s. Candidata50 y sus78archivos verificados con el mismo manifest/DLL de ROJO-50.md.

Comando: mismo runner y argumentos de candidata/workspace del primer rojo, cambiando `--output` a `R/.local/i07-topology-api-red-legacy-20261201-a` y `--case legacy-reserved`.

**1test,1failure,0errors.** Un archivo global válido `formatVersion:1/schemaVersion:48`, derivado de una jerarquía/Dose de2RJ45 creados por HTTP, obtiene200 de `/api/v1/admin/inventory-data/preview`. Su copia con el único cambio de añadir una topología plausible a `device.properties.rackclickInternalTopologyV1` también obtiene200. La expectativa del contratoI07 es422 para impedir promover claves reservadas desde formatos legados. El control200 demuestra que el rojo no procede de un archivo inválido o de permisos insuficientes.

Snapshot, revisión y todas las tablas de inventario/diario/operación/auditoría permanecen exactos tras el preview. Nuevo cluster y DB, owner/runtime separados y restringidos. PG/ASP.NET detenidos. Sin modificaciones de producto, SQL, build, instalación, D, VM o QAreal. Sin utilizar logs históricos ni ejecutar otros casos de la suite ampliada.

Fuente exacta ejecutada `e654ed760d5bc7a2e418b86bb05a6908e7eb8eeee116e2f9308d677f390ffcea`, conservada dentro del output privado. Resultado saneado en `red50-legacy-result.json`; no contiene credenciales/CSRF. Rawlogs privados en `.local`.

Hallazgo **P2 funcional esperado de50**: la previsualización legada admite la clave que51 debe rechazar. Pendiente el verde51 y el round-trip de formato2 autorizado por el coordinador. Índice43,50/100 sin crédito nuevo.
