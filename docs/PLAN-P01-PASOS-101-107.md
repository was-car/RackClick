# P-01 · importación normal · pasos 101–107

01.12.2026. Encargo autorizado de Wascar. Preservar D, VM, instalaciones, resultados personales y paso90 aplazado. Partir del worktree aislado y candidata51-A03-01, sin sobrescribir el árbol concurrente. Sin commits, publicación o despliegue.

## Investigación y decisión

Ya existe Administración → Datos de inventario, API de backup/restore nativo global, validador cerrado de archivos, inserción parametrizada, diario de incertidumbre y consulta/cancelación. Se reutilizan; ese restore exige destino vacío y no guarda el original en el servidor, por lo que no equivale a P01. `rc9_restore.py` es sólo laboratorio y su SQL no es entrada de producto. Se adaptan sus validaciones de campos/grupos/extremos a C# y a identidades del nuevo lote.

RC9 proyecto0.8 y exportación de cliente comparten estructura y no tienen discriminador de alcance: se identifica «proyecto RC9; alcance declarado en el plan», no se adivina por nombre de archivo. Rack0.8-rack carece de jerarquía: el operador la proporciona. Nativos `RackClickInventoryBackup` y `RackClickInventory` tienen su propio tipo/versión. Una versión desconocida o incompatibilidad conserva el original en staging, pero bloquea el commit.

El flujo es aditivo y explícito: **crear clientes nuevos**, con UUID nuevos por plan. No busca un cliente existente por nombre ni reemplaza datos. Proyectos RC9 sin identidad de cliente requieren asignaciones por índice de rack a claves de cliente propuestas/confirmadas por el operador; esas claves, no nombres, agrupan. Los homónimos pueden tener claves distintas. Las ubicaciones/nombres son datos, no autorización. Merge/reemplazo no se anuncian como implementados ni se trasladan contablemente a otro resultado.

## Contrato de integración

Se conserva SQL001–051. Staging y plan se guardan en la tabla durable `operation`, con kinds privados reconocidos por la guarda de lecturas genéricas. Auditoría sólo recibe metadatos/huellas/conteos, nunca original/base64. Se usan sesión/Origin/CSRF/actor/revisión, locks transaccionales y capacidad global de transferencia (`reports.export`) junto con HouseManage/SecurityManage/CustomerCreate/InventoryEdit. No basta ocultar la UI.

- `POST /api/v1/imports/stage`: `{contentBase64}`, If-Match/Idempotency-Key/actor. Persiste bytes exactos y SHA antes de confirmar inventario, incluso si hay diagnóstico bloqueante. Retorna kind, requestId, stageId, operationId, systemhausRevision, originalSha256, byteLength, format, sources y blockingCodes. `sources`: sourceKey estable y metadatos de ubicación de cada unidad importable; no payload de seguridad.
- `POST /api/v1/imports/{stageId}/preview`: `{mapping:{customers:[{key,name}],assignments:[...]}}`, mismas cabeceras; requestUUID de este paso es planId. Asignación nativa: `{sourceKey,customerKey}`. RC9: añade `{site,building,room,rackName}` explícitos. Deben cubrir todas las unidades una sola vez. Retorna plan seguro con UUID/nombres destino, conteos y mapping; planSha256 vincula original, actor/House, revisión y decisión. El original y el plan persistidos no se modifican.
- `POST /api/v1/imports/{planId}/commit`: `{planSha256,originalSha256,confirmation:"IMPORT NEW CUSTOMERS"}`, If-Match e Idempotency-Key originales de commit. Aplica todo o nada, sin modificar seguridad, preferencias, nombre de House ni clientes previos. Recibo confirmado sólo tras commit. Permisos/sesión se revalidan tras locks y antes de confirmar.
- `GET /api/v1/imports/operations/{requestId}`: proyección segura propia del actor/House; committed/cancelled/notRecorded, nunca base64 interno.
- `POST /api/v1/imports/operations/{requestId}/cancel`: fence para cualquiera de los tres pasos con su UUID y revisión originales. Stage: `{step:"stage",originalSha256}`; preview: `{step:"preview",stageId,mappingSha256}`; commit: `{planId,planSha256,originalSha256}`. No deshace un commit. Repetir la misma intención conserva resultado; otra intención rechaza409. La respuesta200 usa el contrato de estado, no un recibo de commit supuesto.
- `GET /api/v1/imports/{stageId}/original`: descarga exacta como attachment, autorizada y del actor/House. No ejecutar el contenido ni publicarlo como HTML.

Límites de archivo/recuentos reutilizados32MiB/500clientes/100000filas, más presupuesto explícito de100000entradas del mapa, incluidos alias de cliente y nodos de topología. Nativos: una identidad de cliente fuente por cliente destino; no se permite aplanarlos. RC9: agrupación por claves explícitas al carecer de identidad nativa de cliente. Tipos/grupos no representables bloquean antes del inventario y se conserva el original. Las propiedades desconocidas se conservan opacas; sólo referencias estructurales tipadas se remapean.

El diario del navegador sólo guarda IDs/huellas/revisión/intención por origen/House/actor, no archivo, asignaciones completas, cookies o tokens. El digest de intención de preview usa SHA256 del fragmento JSON mapping UTF-8 exacto enviado, fijado antes del await; no es una promesa de equivalencia entre órdenes/espaciados JSON. El plan completo sí se sella con su documento interno canónico. La recuperación consulta el mismo UUID; `notRecorded` conserva incertidumbre hasta una cancelación confirmada que impide una llegada tardía. La UI presenta asignaciones y mapeo plegables, confirmación y recarga del inventario, conservando EN/DE/ES y React escape.

Correcciones de la revisión de candidata01 incorporadas en02: hash de plan emitido en minúsculas compatible con su validador; NUL sólo sustituido en la proyección diagnóstica antes de jsonb (bytes del original intactos); cancelación de stage/preview; rechazo del aplanamiento nativo; límite común de identidades y contrato OpenAPI de cancelación. BOM ya estaba soportado desde la primera implementación, no fue un defecto corregido. No se modifica la referencia offline adoptada.

## Ejecución y cierre

101: clasificación versionada y ambigüedad explícita.102: plan/mapeo y original.103: API transaccional y guardas.104: adaptación fiel sin SQL externo.105: GUI/diario.106: laboratorio PG17/HTTP y navegador con10clientes sintéticos, revocación, fallo a mitad, recarga y revisión distinta.107: comprobar criterio/evidencia y actualizar sólo el crédito acreditado; aceptación de Wascar separada.

Antes de cambiar código se fijó baseline privado de fuentes/candidata. Investigar→probar ausencia del nuevo flujo→implementar→una regresión afectada al estabilizar→revisión independiente. SDK10.0.401 y dependencias vigentes; binlogs privados. No instalar en D ni presentar una DLL suelta como entrega completa.

Fuentes oficiales reutilizadas: [transacciones PostgreSQL17](https://www.postgresql.org/docs/17/tutorial-transactions.html), [JSON DOM .NET](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/use-dom), [CSRF ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0). No se añaden bibliotecas ni versiones.
