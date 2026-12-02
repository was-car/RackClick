# Adenda frontend · corrección del validador de cables

01.12.2026. Repetición independiente sobre las fuentes fijadas tras la corrección del autor. Se conserva `REVIEW.md` y los logs01 con el hallazgo rojo; esta adenda establece el estado actualizado.

**P2 cerrado en el alcance revisado.** `inventory-internal-topology.ts:64–76` ahora rechaza origen incompatible, cable power/power_dc dentro de modo data y cable AC cuya clase/roles no correspondan a la dirección pedida. Se conservaron las comprobaciones previas de ID, extremos, aparato y rutas. En AC upstream admite inlet→outlet; downstream outlet→inlet. Las dependencias internas siguen verificando sus arrays distintos, sin puente input→input ni fuente activa elegida.

Releída la corrección y ejecutado por este revisor con el mismo Node24.21.0 fijo:

| Ejecución propia | Resultado | Log |
|---|---|---|
| Cinco probes independientes, sin cambiarlos tras el rojo | **5/5PASS** |`probes-02.log` |
| Foco existente inventory-internal-topology + i07-topology-transport, incluyendo nuevo caso del autor | **17/17PASS** |`existing-focus-02.log` |

Son22pruebas Node ejecutadas ahora por el revisor, de las cuales5son probes propios. No convertirlas en pruebas DOM/Edge, HTTP, PostgreSQL o del bundle distribuido. Node conserva la advertencia MODULE_TYPELESS_PACKAGE_JSON, sin cambios de dependencias/package.json.

SHA256 final del helper: `9492c967eea118abf12a52f098423de33135f6c7de084f8ccbc81a4cc2f153a4`. `InventoryInternalTopology.jsx`, words, InventoryPanel y OperationDialog conservan los hashes registrados en `REVIEW.md`; la corrección se limita al helper y su prueba. Se mantiene la revisión de actor/cliente/revisión, confirmación de retirada, manual/sellado, literalidad y vocabulario EN/DE/ES del informe previo.

No queda P1/P2 abierto identificado por esta revisión frontend. La opinión es favorable para esta extensión de fuente y las pruebas Node ejecutadas, **pendiente de Edge/integración final**. No es aprobación global de la candidata51-04 ni aceptación de Wascar. El coordinador comunicó sus ensayos SQL/quality/ACL/collision y correcciones adicionales de catálogo; no son ejecuciones de este revisor y no se suman a este resultado.

Sin escritura de producto, builds, PostgreSQL, navegador, VM/D/QA, Git o commits por este agente.
