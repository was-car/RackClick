# Revisión independiente P05 global · 02.12.2026

Revisor distinto de los autores del backend, frontend y wiring. Alcance exclusivo de revisión: restauración global en instalaciones pobladas, pasos129/131 y decisión130 confirmada por Wascar. Inspección en el worktree completo `R`; ningún cambio de producto, DB, VM, D, permisos, dependencias, commits ni publicación por este revisor.

**Estado: revisión estática favorable preliminar, pendiente de ejecutar focos propios y contrastar el build/GUI definitivos. No es adopción ni cierre.**

## Archivos y símbolos contrastados

- `InventoryGlobalRestore.cs`: `GlobalRestorePreauthorize`, `GlobalRestoreAuthority`, `GlobalRestoreCustomers`, `GlobalImpact`, `ValidateGlobalPlan`, `GlobalPublicReceipt`, `PreviewGlobalInventoryRestore`, `CommitGlobalInventoryRestore`, `GlobalInventoryRestoreOperation`, `ReadGlobalInventoryRestoreRescue`, `CancelGlobalInventoryRestore`.
- `InventoryGlobalRestoreEndpoints.cs` y `OpenApiInventoryGlobalRestore.cs`: cinco rutas, actor/cabeceras, límites de cuerpo, proyección, autoridad y contrato.
- `InventoryDataAdministration.cs`: extracción de `BuildInventoryDataBackup`, guardia histórica `inventory_not_empty`, inserción nativa por lista cerrada.
- `PostgresStore.cs`: `Can`, `RequireCurrentSession`, `RejectReportOperation`; incluye los tres kinds globales privados.
- `InventoryClientImport.cs`, `InventoryDataAdministrationArchive.cs`, `InventoryJson.cs`: admisión de mantenimiento, catálogo/tablas/campos cerrados, UUID, longitudes, formato y validación física existentes reutilizados.
- `CompensationConsentIssuer.cs`, `InventoryCompensationV2.cs`, `InventoryInverseAuthority.cs`: epoch tras commit, autoridad actual, barrera de revisión causal y orden House→cliente→sesión.
- `AdminInventoryGlobalRestore.jsx`, adaptador y textos EN/DE/ES: diario opaco, recuperación GET, CAS preview→commit, rescate verificado, confirmación/literal, limpieza local y autoridad/cambio de actor.
- Wiring `Program.cs`, `OpenApiDocument.cs`, `AdminInventoryData.jsx`, `ServerApp.jsx`: ruta grande sólo para preview, registro, bloqueo administrativo sin realimentar su propio flag y refresco sólo para resultado global confirmado.

## Conclusiones de lectura

- La mutación borra únicamente las ocho tablas de inventario de la House por lista interna; los extremos se borran en cascada desde conexiones. No borra `customer`, usuarios, MFA, grupos/grants, preferencias, plantillas, operaciones ni historia de compensación.
- Impacto distingue coincidencia UUID, ausente conservado/vaciado y cliente nuevo. Se restauran nombres coincidentes explícitamente; ninguna unión por nombre ni asignación automática de grants.
- House y clientes están bloqueados antes de retener locks de sesión. El vector completo de revisiones se revalida en commit; autorización actual se repite tras esperas y al commit. La autoridad exige siete capacidades globales, no capacidades sólo de un cliente.
- El rescate global completo se captura y persiste antes de admitir el commit. SHA/longitud/documento/impacto se reconstruyen al consultar; salida pública es una lista cerrada, con descarga autorizada separada.
- Recibo, auditoría y efecto se escriben en una transacción. Revisiones actuales aumentan sin tomar los contadores de la copia; epoch rota sólo tras commit efectivo. El replay histórico conserva la autoridad actual y precede al nuevo límite de clientes/revisiones.
- El diario del navegador conserva UUID/hashes/contexto; no conserva originales, rescate ni secretos. Pérdida de respuesta recupera por GET, nunca reenvía un POST automáticamente. Confirmación de descarga no se presenta como prueba del guardado físico del archivo.
- Cerrar un preview local no lo invalida en el servidor; el texto lo explica. Para una intención desconocida se conserva la referencia y se ofrece consulta/cancelación explícita. No se convierte el restore global en Undo.

No se ha identificado un hallazgo bloqueante en esta lectura. Esto no sustituye las comprobaciones dinámicas siguientes.

## Focos propios preparados, aún no ejecutados

`InventoryGlobalRestoreReviewTests.cs` privado, SHA256 `a5e403839bb56b88ed35c1d331a037dd6409c9bd414ec7dc1c29ef0f2aa1cf6f`. Usa el Harness HTTP real y rol runtime del laboratorio; no sustituye la transacción ni usa un proveedor falso.

1. Cuatro casos: preview/commit realmente esperando el bloqueo House, observado con `pg_locks`; revocar exportación o caducar la sesión mientras espera. Deben rechazar sin efecto/recibo/auditoría nuevos.
2. Fallo forzado de auditoría de commit global: un consentimiento Undo emitido por el host real antes del intento debe seguir pudiendo deshacer después del rollback. Verifica comportamiento real, no un contador de epoch.
3. Dos casos: Undo o Redo pendiente antes del restore global exitoso. Intentar usar el consentimiento con revisión actual debe rechazarlo; pedir un preview causal nuevo con revisión actual tampoco puede revivir la operación antigua, aunque vuelvan los mismos UUID/valores.

El bootstrap antiguo del Harness omite el grant exacto de `rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid)`. El foco concede sólo esa función al rol sintético ya existente para reproducir el contrato de ejecución; no otorga DDL/superusuario/propiedad. El coordinador ejecutará estos focos en su snapshot y cluster nuevo.

## Límites

Esta entrega no ha ejecutado build, Node, HTTP, PostgreSQL, navegador ni reinicio. No certifica Windows/servicio/HTTPS/MFA nativo, despliegue sobre D, durabilidad física de una descarga ni aceptación final de Wascar. Quedan por contrastar el pin del producto definitivo y los resultados de los focos/regresión/GUI del coordinador. La corrección de autorrevisión replay>500 y valoresnull ya aparece en la fuente inspeccionada; su prueba dinámica no se ha atribuido a este revisor.

## Adenda: hallazgo posterior REV-01, pendiente de corrección

La lectura preliminar anterior se conserva como estado histórico; **la revisión final queda pendiente de corregir y verificar REV-01**.

Gravedad P2. `admin-inventory-global-restore.ts:10` usa `positive` con `< Number.MAX_SAFE_INTEGER` tanto para la revisión de la intención como para revisiones finales del cliente. El backend admite incrementar un cliente desde MAX-1 hasta MAX. Esa vista previa (`impact.revisionAfter`) o recibo (`customers[].revision`) válido se rechaza como `response_invalid`; un recibo de ese caso no se recupera mediante GET aunque el servidor haya hecho commit. La revisión de House final MAX sí se acepta; no se atribuye ese fallo a House.

Reproducción ejecutada por este revisor con Node24.21.0, tres archivos TS copiados byte a byte a una referencia aislada y sin API/DB/VM: dos negativos fallan con `response_invalid`, un control HouseMAX/intenciónMAX prohibida pasa. Adaptador de referencia SHA256 `1ef5ca1b272e33247f4da8958e9d938d28d141843d65805fa9239220b7661116`; foco `revision-boundary-review.mjs` SHA256 `aa542bfb2d0ddf7739bd3e8c4ac52a48a7c4fc9d290f95b657955a096d4f24ee`; salida roja SHA256 `765b7308a46b3f88372a60993553db558eabdcce90f35c2de185a5aef94ac583`.

Corrección propuesta al coordinador: permitir todos los enteros positivos seguros para campos de respuesta, y mantener por separado `< MAX` en la revisión de una intención nueva. El revisor no cambia el producto. Los siete focos PG iniciales preparados aquí ya fueron ejecutados por el coordinador (7/7 PASS, sin omitidas); se está contrastando su TRX y ampliando a once con los límites de unión/UUID.

Otro hallazgo de GUI comunicado por el coordinador: el manejador `choose` limpiaba el input antes de leer el File. Es un descubrimiento de la ejecución GUI del coordinador, no de esta lectura estática; se revisará su corrección y no se ocultará detrás del resultado preliminar.

## Adenda: REV-01 corregido y verificado

El autor del frontend separó ambos límites: `positive` admite MAX para respuestas y `validInventoryGlobalRestoreIntent` exige explícitamente revisión menor que MAX. Este revisor ejecutó **las mismas tres pruebas propias**, sin cambiar sus aserciones: 3/3 PASS, sin omitidas, Node24.21.0. Adaptador corregido SHA256 `6dce312a38f64a34f70eb8ac705456e9b98f32253952abc9eaa360cc4ed3d5a1`; foco conservado SHA256 `aa542bfb2d0ddf7739bd3e8c4ac52a48a7c4fc9d290f95b657955a096d4f24ee`; salida verde SHA256 `99efbecf79518dd969dcc67202f0aa020acb66292980ee708e31e5aca6dcefa7`. **REV-01 queda cerrado en fuente**, pendiente de fijar la candidata que incluya esos bytes en el dictamen final.

También se releyó la corrección `choose`: retiene el File antes de limpiar el control DOM. Su comprobación dinámica corresponde al nuevo recorrido GUI del coordinador; no se atribuye todavía como PASS aquí.

## Adenda: límite de los fixtures de House

El coordinador ejecutó la ampliación a once focos propios del revisor (fuente `700d557c1e21cc527f9e2487e8c77a90aebdcd6beb8d5c19cd3b73a06f6a0281`). **Nueve pasaron y dos fallaron antes de cualquier HTTP**, al intentar construir una segunda House: PostgreSQL rechazó el fixture por `23505`, índice `one_systemhaus_per_installation` de SQL001. Es un error de preparación de este revisor, no un fallo de la restauración ni una prueba de rechazo de la rama HTTP de colisión entre House.

Se conserva la fuente fallida y la ejecución original. No se quita ni altera el índice de producción. Sólo esos dos fixtures se sustituyen por dos comprobaciones correctas: la segunda House debe dar23505 con ese índice y dejar el estado idéntico; un cliente para una House inexistente debe dar23503, y un campo extra `systemhausId` en la copia nativa debe rechazarse por HTTP422 sin efecto. Fuente corregida `ade1621bea3d7e338fdb0cd0221627d6d513739cf1867be46de43ecf75ac1ea5`, pendiente de esa ejecución al escribir esta adenda.

La consulta `CheckGlobalCollisions` para una House distinta permanece como defensa adicional por lectura de código. No se acredita una restauración HTTP con dos House coexistentes, porque ese estado está prohibido por el esquema vigente de una instalación. La unión501 y la colisión del UUID de inventario entrante con un cliente actual ausente sí pasaron dinámicamente entre los nueve focos válidos.
