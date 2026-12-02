# Entrega DB51 para integración y revisión independiente

01.12.2026. Fuente R=`C:/RackClick_SVR/.local/github-installable-20261112/worktree`. Encargo exclusivo del coordinador tras ROJO50 API real comunicado; no presento ese rojo ajeno como una ejecución propia.

**Actualización del mismo día:** el seguimiento de bootstrap reprodujo y corrigió dos errores SQL; nuevo hash051`003cd13ae6b0422ddb263ef8ecd07dfb7a692bd45b5f5f8449c81bfb7544e42d`. PostgreSQL17.11 propio verificó instalación,37aserciones nativas como owner y runtime, ACL y preflight de tres colisiones/upgrade/rollback. Ver CORRECCION-BOOTSTRAP.md y diagnose51-b-result.json. La candidata compilada51-02 y sus pruebas API corresponden al coordinador.

## Archivos de producto cambiados

- `development/server/database/051-inventory-internal-topology.sql`: preflight total de colisión, tamaño compacto UTF8 limitado, validador cerrado y matrices, metadatos/correspondencia de catálogo sellados, bloqueos del propietario y constraints diferidos de device/port/group, wrapper estrecho del efecto50. Sin nuevas tablas/columnas ni cambios001–050/componentes.
- `development/server/src/RackClick.Server/SchemaMigrations.cs`: Latest51 y append del archivo051, sin reordenar historial.
- `development/server/src/RackClick.Server/CompensationSchemaAdministration.cs`: guardia estricta1..51 previa a Apply/digests, código51 y validación final de mapas restaurados. Sin bootstrap/upgrade implícito desde50 al preparar runtime.
- `development/server/src/RackClick.Server/CompensationSchemaCommand.cs`: sólo whitelist del diagnóstico `compensation_schema51_required`.

Símbolos consultados: `inventory_endpoint_pair`, `hardware_passthrough`, `hardware_catalog_immutable`, `inventory_validate_mount`, `rc_comp_group_row_valid`, `rc_comp_journal_row_valid/capture/reduced/effect_valid/scope_valid`, `CreateProfileGroups`, `InversePhysicalRequire`, `SchemaMigrations.Apply`, `GrantRuntimeAsync`, `ValidateRestoreAsync`, `RunAsync`, `Secrets.Digest`. Fuentes/documents detallados en INVESTIGACION.md.

## Hallazgos y resolución propuesta

- Alta: colisión legada podía adquirir autoridad sin consentimiento; preflight051 falla23514 ante cualquier valor, sin reinterpretación ni reescritura. Comprobación PG pendiente.
- Alta: validación sólo de device dejaba referencias colgantes tras cambios de children; seis triggers cubren ambos lados y validan estado final. Unicidad interna global separada del UNIQUE externo. Comprobación PG/concurrencia pendiente.
- Alta: hardware requería ampliar journal sin abrir perfil/metadatos; wrapper delega50true y limita excepción a una Udevice y nueva key/notas/color con sellado/scope. Prueba de efecto/Undo pendiente.
- Media: lock sin escritura no basta para snapshots RR; topología requiere RC al mutar, sin U ficticia del propietario ni falsa captura. Bool puro sigue siendo lector. Ensayo de dos sesiones/RR pendiente.
- Media: JSONB añade espacios y normaliza números; helper cuenta tokens sin alterar literales, conserva presupuestos separados y documenta límite numérico/escapes. Profundidad64 y saturación65537. Prueba real de los bordes pendiente.

## Verificación y límites

Ejecutado: lecturas PowerShell/rg, consulta de documentación oficial PG17, inventario estático del registro51 y de triggers/funciones, hashes SHA256. Un conteo Python de tamaños literales se repitió correctamente tras un primer fallo de salida Unicode cp1252; no es prueba de PostgreSQL. `static-result.json` identifica expresamente controles estáticos.

En el primer corte sólo se ejecutaron esos controles estáticos (`static-result.json` es histórico de ese corte). Después, con autorización específica del coordinador, se ejecutaron dos laboratorios propios nuevos: primeroFAIL con reproducción42601 y descubrimiento42703, despuésPASS para la corrección SQL y las fixtures enumeradas arriba. Ambos quedaron detenidos. El diff propio verificable está en CORRECCION-051.diff; no se ejecutó Git.

No ejecutado por este agente: build, tests C#/API, dump/restore, concurrencia de dos sesiones, C#Apply×2, navegador/VM/D/QA o instalaciones. No afirmar verde completo51. La revisión independiente del SQL/C# y la nueva candidata compilada corresponden al coordinador/revisor; mis pruebas no las sustituyen. No edité inventario/backend/frontend, documentos compartidos de continuidad, ledger ni trabajo ajeno.

Entrega parcial interna lista para probar/integrar, sin adopción. Índice de cierre restante43,50/100 conservado; no atribuye porcentaje global nuevo ni acredita80done.
