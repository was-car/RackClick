# I-02.03 · Plan de protocolo y contraste de guardas

18.11.2026. Paso54. Se ejecuta el tramo de concreción previsto en52/53. Codex redacta; revisión independiente de arquitectura al final. No commits/push.

**Objetivo:** fijar comparaciones/identidad/revisión/autorización/locks por las33órdenes y8variantes, contrastando lo existente y conservando explícitamente la implementación pendiente.

**Arquitectura:** mantener Npgsql/SQL y handlers existentes; protocolo de guardas por efecto y contexto causal. No motor de snapshots, ORM o biblioteca nueva. El estado real del producto lo determina la evidencia, no esta matriz.

**Especificaciones:** [contrato52](CONTRATO-REHACER-COLABORATIVO-I02.md), [contrato53](CONTRATO-EVIDENCIA-Y-CONSENTIMIENTO-GRUPOS-I02.md), [perfil53](PERFIL-EVIDENCIA-GRUPOS-V2-I02.json).

- [x] Inspeccionar Git y preservar fuentes/QA/210evidencias/paquete previo. Reutilizar I01 y dictámenes52/53 antes de ampliar definición.
- [x] Investigar locks/aislamiento en PostgreSQL17 y contrastar entrypoints reales, sesiones/Can, inversas puras y administración. Registrar límites de ejecución.
- [x] Definir12guardas y12perfiles con33órdenes/8variantes; cierre de conjuntos completos, ausencias, capacidades por efecto, dependencias físicas, causalidad y noUPSERT/no desplazamiento.
- [x] Concretar orden propuesto y distinción con orden actual, almacenamiento/adaptador/transporte para55. Calcular tamaño de las representaciones extremas sin llamarlo prueba HTTP.
- [x] Ejecutar contraste estático/documental propio y revisión independiente del expediente completo. Resolver contradicciones antes del crédito.
- [x] Conciliar sólo I02.03, regenerar registros y verificar integridad/selección QA sin tocar D.

Artefactos: [matriz](MATRIZ-GUARDAS-INVERSAS-I02.json), [protocolo](CONTRATO-GUARDAS-INVERSAS-I02.md), [paso54](PASO-054-GUARDAS-INVERSAS.md), [expediente](../evidence/s1-20261118/i02-03-guardas/RESULTADOS.md). La implementación/pruebas de inversas pendientes permanecen en55–57; no se acreditan por la definición.

[Revisión independiente](../evidence/s1-20261118/i02-03-guardas/review/DICTAMEN.md). Sólo protocolo I-02.03; no nuevas inversas, ejecución de producto o aceptación de I02 completo.
