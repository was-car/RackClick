# A03 · revisión independiente del paso95

01.12.2026. Revisor: agente `a03_scope_review`, distinto de los implementadores. Propiedad de esta revisión: sólo este archivo. Fuentes revisadas en `C:/RackClick_SVR/.local/github-installable-20261112/worktree` (R); documentos vigentes en la raíz. No implementé los cambios, modifiqué producto/ledger ni repetí PostgreSQL, compilaciones o GUI.

**Dictamen favorable para el cierre técnico mínimo de91–95 en la candidata identificada, con los límites siguientes.** No encontré un hallazgo bloqueante dentro del alcance revisado. A03 exige por acción cobertura mínima o limitación explícita, atomicidad probada y lectura entendible; no exige crear un contexto universal. La matriz enumera75 etiquetas posibles del código, no75 ejecuciones. La aceptación final del objetivo por Wascar sigue pendiente; paso90 aplazado, instalación, D y VM quedan fuera de esta acreditación.

## Contrato y alcance contrastados

Leí AGENTS/BRIEFING, el ledger A03 vigente, contrato §4, S-42, contrato21/GUI55, `docs/PLAN-A03-PASOS-091-095.md` y ambas formas de `docs/A03-MATRIZ-AUDITORIA-EXTERNA`. La separación entre metadatos publicados y datos internos capturados es explícita. Los75 eventos externos conservan `detail=unavailable` y `context=notRecorded`; los nulos no se presentan como ausencia de cambio. La matriz conserva las limitaciones de revisiones, objetos, nombre histórico, origen de cuenta y request generado internamente.

Contrasté el diff autorizado de12 archivos y el helper nuevo `CancellationAuditIntent.cs`: proyección cerrada de UUID, máximo256 agregado y truncado indicado; no copia nombres, cuerpos arbitrarios o secretos ni valida la ejecución del comando cancelado. Las dos cancelaciones mantienen el recurso público y la transacción existente. Plantillas conservan IDs de intención conocidos y el dispositivo fuente de capture sin ampliar recibos públicos. MFA y recuperación añaden pares de revisiones del agregado real, obteniendo el valor posterior con `RETURNING`; no reconstruyen el anterior mediante resta ni desde recursos vivos. La política gracia45/exención global, autorización, fences y replay conservan su alcance.

Símbolos consultados: `CancellationAuditIntent.Capture/Projection`, `OperationCancellation.Cancel`, `InventoryStore.CancelCompensationV2`, ambos `Execute` de plantillas, `PostgresStore.ChangeUserMfa`, `GenerateOwnRecoveryCodes`, `EnforceMfaGrace`, escritores de enrolamiento/canje MFA, `MfaPolicyAdministration.RequireAll`, `RecoveryAdministrator.Run`, `ReadAudit`, `ReadAuditContext/ContextCoherent`, parsers de detalle y adaptadores frontend. Leí también los nuevos focos Python/C# y sus inyecciones de fallo posterior al INSERT de auditoría.

## Comprobaciones propias de sólo lectura

- Candidata:79/79 entradas, bytes y SHA256 coincidentes. Manifiesto `c878d27c0e5f1814e1ea5c67615b34fa17431c85d1deab86767cc74292c7cf00`; DLL `1b00ac5f887cad91e63a2dbe62e713814d186f6227e819b9178046f696b159f9`; app.js `92c305bed921b749a3183391bd5c8471cb51c9fd0dad02e59e7ca72939a1333a`.
- 493/493 huellas de fuentes congeladas coinciden; diferencia respecto de baseline exactamente12 archivos modificados y un helper nuevo. Matriz:75 filas únicas y26 huellas de productores coincidentes.
- SQL001–051 y siete archivos de lectores/contratos v1 conservan bytes respecto del baseline. El original de `AdminAudit.jsx` coincide con su huella previa; el sufijo del componente desde `export function AdminAudit` sigue idéntico y conserva72 finales CRLF. Los cambios visibles son textos EN/DE/ES.
- Estos controles fueron scripts Python `-B` por stdin y lecturas/búsquedas PowerShell; no son pruebas nuevas de comportamiento ni compilaciones. Una primera comprobación del sufijo usó una ruta previa inexistente; se corrigió a `AdminAudit.before.jsx` y la comparación posterior terminó correctamente.

## Evidencia de ejecución revisada, ejecutada por otros

Inventario: recibo final SHA256 `511e16b6a400e8dd20732799a1d437d7a1f26309703b456bc0d5a61200d3db55`. RED03:8 métodos,16 fallos de subcasos,0 errores/omitidas en referencia. GREEN inicial:11/12; el fallo histórico06 permanece archivado. El diagnóstico compara73 tablas, filas completas y hashes por tabla en seis snapshots y demuestra orden variable del hash legacy. La adaptación se limita al runner nuevo; los ocho AST nuevos y fixtures históricos se conservan. Se repitió sólo06, correcto. Son12 focos distintos verificados —8 nuevos y4 históricos— en dos corridas finales, no una corrida conjunta12/12.

MFA: RED03 tiene6/6 fallos en referencia. Leí el resultado final, su TRX y cierre del log:165 ejecutados/165 correctos/0 fallos/0 omitidos, incluidos los seis focos A03. El TRX tiene SHA256 `9e45b6159ce276b37d032533e1e5efc8202d09357459f722fa99051f848288eb`; fija la misma DLL y manifiesto, inputs sin cambios y clúster propio detenido. Los casos excluidos por selección no se convierten en omitidos ni cobertura ejecutada.

Leí el cierre Node:185 correctos,0 fallos/omitidos. Revisé los recibos GUI de R: publicación acotada, EN/DE/ES y retirada de valores antiguos; cinco filas SQL son fixtures de lectura, no evidencia de sus productores.401 se inyectó con CDP;403 posterior a retirar membresía fue real. La primera corrida GUI fallida por nombre del fixture queda registrada. No atribuyo estas ejecuciones a este revisor ni a Wascar.

## Hallazgos y límites

Observación documental de gravedad baja, resuelta antes del dictamen: la fila de publish compartido sugería conservar la fuente privada también al confirmar. JSON/MD ahora distinguen el UUID histórico no registrado en publish y el `privateTemplateId` interno de intención conservado en cancelación. No se infiere desde la plantilla viva.

Persisten como límites explícitos: revisión anterior nullable al crear inicialmente política MFA —el foco nuevo de gracia acredita fila existente/no-op—; máximo256 UUID de intención; ausencia de proyección pública universal, diff completo, nombres históricos u operador Windows acreditado. No se han rellenado eventos antiguos.

C2 conserva inventario/plantillas/compensación; C3 informes/exportación; C5 importación/restauración/backup. A03 concilia su atribución y no suma esos resultados nuevamente. Testigos de rotación/pérdida MFA y manifiestos de backup físico siguen canales propios; diagnósticos de autenticación tampoco se inventan como etiquetas `audit_event`. La revisión no recalcula progreso, pesos ni aceptación. Para completar la entrega siguen rigiendo integración operativa y QA final de Wascar.
