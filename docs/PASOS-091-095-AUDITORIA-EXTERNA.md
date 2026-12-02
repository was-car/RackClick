# Pasos91–95 · A-03 · auditoría externa a21formas

01.12.2026. **Cierre técnico mínimo verificado y revisado.** Se conserva D, las VM, la QA instalada y el paso90 que Wascar aplazó. No se ha actualizado ningún servidor ni publicado un paquete.

## Resultado por paso

| Paso | Qué queda acreditado |
|---|---|
|91 / A-03.01|Censo de75etiquetas actuales fuera21, sin duplicar productores. Se contrastan actorUUID, ámbito, objetos, UTC, revisiones, resultado y request; capturado internamente se distingue de publicado, desconocido y no aplicable.|
|92 / A-03.02|Pérdidas reproducidas y corregidas: UUID de intención conocidos en plantillas/cancelación y pares de revisión observados en MFA/recuperación. Campos finitos en JSONinterno, con la transacción existente y sin ampliar DTOpúblico.|
|93 / A-03.03|PG17.11, rollback provocado después del INSERTaudit, replay/no-op, ámbitos, límites, histórico `notRecorded`, aislamiento y GUI honesta. La lectura no reconstruye recursos ni revisiones antiguas.|
|94 / A-03.04|Cada familia conserva atribución C2/C3/C5 o seguridad. Informes, backup físico, testigos de mantenimiento y eventos son canales diferentes; no suman pruebas, funciones o crédito duplicado.|
|95 / A-03.05|Revisión independiente favorable del resultado mínimo y sus límites, con candidata completa y fuentes identificadas. Aceptación final de Wascar e instalación quedan separadas.|

## Qué cambió y por qué

La lista administrativa ya publicaba metadatos de todos los eventos, pero las21formas tipadas tienen invariantes que no sirven para revisiones personales, de cliente o políticaMFA. Se conserva ese contrato y SQL001–051. No se añaden SQL52, trigger transversal, endpoint nuevo, EF o dependencia. A03 permite cobertura mínima o limitación explícita: la [matriz completa](A03-MATRIZ-AUDITORIA-EXTERNA.md) y su [JSON](A03-MATRIZ-AUDITORIA-EXTERNA.json) identifican cada acción, productor y limitación.

Plantillas privadas/compartidas conservan UUID recibidos de plantilla/dispositivo cuando existen en la intención. Cancelar no demuestra existencia ni crea un UUID. La cancelación genérica usa mapa cerrado y máximo256UUID en total, con `idLimit/limited` si se trunca. No copia nombres, definiciones, claves ni payload arbitrario; mantiene resourceId, validación ejecutora, fences, autorizaciones, digest, recibos y replay.

MFA/recuperación añaden `revisionScope`, `revisionBefore`, `revisionAfter` al `after_json` interno. El anterior procede de la lectura real y el posterior del UPDATE/UPSERT RETURNING, dentro de la misma transacción; no se calcula restando1 ni consultando recursos actuales después. Se distinguen House y políticaMFA. Las respuestas/recibos previos, before_json, política de45días, exención global, emisión/consumo y locks conservan su comportamiento. Una primera política puede tener revisión anteriornull; el foco nuevo de gracia acredita fila existente/no-op, no una aserción específica de esa rama ausente.

La ayuda y mensajes EN/DE/ES de Auditoría ahora hablan de eventos registrados, incluidas cancelaciones, de cuentaUUID registrada/nombre actual y de detalle tipado no publicado. Se mantiene estructura, escape, datos y lógica del componente. El actor de recuperación puede ser la cuenta creada y algunos requestIDs son internos; no se presentan como identidad del operadorWindows o correlaciónHTTP observada.

## Qué se probó realmente

- **MFA/servidor:165/165** seleccionadas, sin fallos ni omitidas, incluidos6focos nuevos. REDcorrecto:6/6 fallaron por falta de revisionScope en DLLoriginal. CanarySQL+6 demuestra que se guarda la revisión observada, no sólo la propuesta. Hay pruebas de almacén y HTTP de laboratorio con los roles correspondientes; no es un servicioWindows/TLS/DPAPI instalado.
- **Inventario:12focos distintos** (8nuevos+4históricos), no otra corrida conjunta12/12. RED03:8métodos y16fallos de subcasos por UUID ausente. GREENinicial11/12; el histórico06 falló por comparación sin orden estable. Seis snapshots de73tablas, filas completas y hashes por tabla demostraron igualdad y dos órdenes/hashglobal distintos del SELECTlegacy. Se adaptó sólo el runnernuevo y se repitió06:PASS. Los8ASTnuevos y5fixtures históricos permanecen iguales.
- **Node:185/185** de los cuatro módulos de auditoría/detalle/administración/contexto, sin fallos ni omitidas. Protegen los parsers y contrato21; no son185eventos nuevos.
- **GUI Edge real EN/DE/ES:** metadatos externos, ausencia de rawJSON/canarios, escape, no arrastre desde contexto disponible, histórico sin contexto,401inyectado porCDP y403real tras retirar membresía por otra cuenta. Seis lecturas externas incluyen5filas SQL declaradas como fixtures y1preferenciaHTTP real: los fixtures no prueban escritores. Cuatro capturas inspeccionadas por implementador y coordinador. Laboratorios cerrados.

La selección de165 excluye expresamente el worker WindowsACL, un flujo de navegador de recuperación completa y un backup/restore nativo. No se cuentan como ejecutados ni como omitidos por el runner. Sus artefactos/clases no cambiaron; conservan su atribución previa. C1/MFA59 y backup físico anteriores se reutilizan con sus hashes, sin repetirlos ni adjudicarlos a la DLLnueva.

Los intentos preliminares quedan conservados: analizadorxUnitboolean, expectativasHTTP500→503 del fixture, normalización de nombre SQL de GUI, y orden del hash histórico. No se convierten en defectos de producto. También se corrigieron finales de línea de la edición localizada antes de pruebas finales; la recompilación frontend produjo exactamente los mismos bytes de la candidata.

## Candidata y entrega

Candidata técnica completa **51-A03-01**,79archivos (61servidor/18frontend): manifiesto `c878d27c0e5f1814e1ea5c67615b34fa17431c85d1deab86767cc74292c7cf00`; DLL `1b00ac5f887cad91e63a2dbe62e713814d186f6227e819b9178046f696b159f9`; frontend `92c305bed921b749a3183391bd5c8471cb51c9fd0dad02e59e7ca72939a1333a`. SDK10.0.401/Node24.21.0/PG17.11. BuildRelease y pruebas desde copias privadas, con binlogs privados y versiones fijadas; defaultdist/bin y candidatas anteriores conservados. No copiar unaDLL suelta a una instalación.

La candidata y las 26 huellas de productores corresponden al worktree aislado `.local/github-installable-20261112/worktree` y a su snapshot de 493 fuentes. Los cambios propios se reflejan también en la raíz exterior, pero no se afirma que ambos árboles completos sean equivalentes: cuatro archivos y cinco versiones diferentes ya distinguían esos árboles antes de A03. En particular, el productor `InventoryDataAdministrationCancellation.cs` sólo estaba en el worktree aislado. Se conserva esa diferencia preexistente, sin copiar fuentes ajenas ni atribuir al árbol exterior una compilación que no se ejecutó allí.

QA212 queda **planned** en el catálogo general;211casos anteriores y resultados personales conservados. Los campos nuevos internos no se anuncian como campos visibles del dashboard ni la GUI de desarrollo como actualización de D.

Fuera21, detalle/contexto administrativos siguen `unavailable/notRecorded`. No hay histórico de nombres completado, operadorSO inferido, contexto universal, diff completo,75ejecuciones individuales, telemetría ni aceptación automática. El UUID privado fuente de un publish confirmado sigue no registrado allí; se conserva como intención interna al cancelar cuando fue recibido.

Sólo91–95pending→done (+5/4): **45,75→47,00/100del cierre restante**,117done/163pending/0in_progress,19resultados puntuados.53tareas/280subpasos/100puntos y fingerprintv5 conservados; otras52tareas exactas, incluidos90/A02 y su aplazamiento. No es un porcentaje global nuevo del producto.

[Plan](PLAN-A03-PASOS-091-095.md) · [Evidencia](../evidence/s1-20261201/a03-091-095/RESULTADOS.md) · [Dictamen independiente](../evidence/s1-20261201/a03-091-095/review/DICTAMEN.md).
