# Investigación previa · I-02.01 · 17.11.2026

Se revisaron primero contrato§6/ledger I02, continuidad y cierreI01; `InventoryStore.Apply/Execute`, compensaciones de puertos/grupos, `InventoryImpact.EditPortGroups`, `InventoryDevices.UpdatePorts`, `InventoryConnections` y montajes hardware. Fuentes y tests indican tres variantes de inversa acotada (seis atributos de puertos, crecimiento puro y reducción pura), no Rehacer. La antigua conciliaciónC2 del23.10 se conserva como histórica: sus afirmaciones de grupos ausentes no sustituyen el cierre51. Las fuentes de R y la raíz tienen composiciones diferentes previas; se preserva cada una, no se mezclan para construir.

## Fuentes externas consultadas antes de redactar

- [Microsoft Learn: Compensating Transaction pattern](https://learn.microsoft.com/en-us/azure/architecture/patterns/compensating-transaction). Referencia conceptual: una compensación debe considerar cambios concurrentes, evidencia suficiente y comandos recuperables/idempotentes. Su contexto es consistencia eventual distribuida; RackClick mantiene una transacción PostgreSQL local. No se introduce Azure, Saga, framework o motor distribuido.
- [RFC9110 §13.1.1, If-Match](https://www.rfc-editor.org/rfc/rfc9110.html#name-if-match). Base de precondiciones HTTP; se conserva el contrato existente de revisión agregada/ETag e idempotencia, sin inventar que el estándar define la política de Undo/Redo de RackClick.

Decisión: extender conceptualmente los manejadores/auditoría/diario propios mediante catálogo y recibo causal, sin copiar código ni instalar dependencias. No hay cambio de licencia o versión. Descartadas la pila de snapshots offline y una inversa genérica de JSON porque contradicen concurrencia/alcance ya fijados. Son decisiones técnicas del lote, no recortes aceptados por Wascar ni una aprobación de implementación.

En52 sólo se define:33comandos del despachador observado, variantes y reglas. La evidencia anterior se reutiliza por identidad, sin nueva ejecución PG/Node/Edge, ni consultas a D/VM o notas personales. Se preparan comprobaciones de integridad/cobertura del documento y revisión distinta; no se confunden con pruebas del comando `operations.redo`, que no se ha añadido.
