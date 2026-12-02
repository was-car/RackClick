# Plan A-04 · pasos 96–100

01.12.2026. Ejecución autorizada por Wascar. Preservar D, instalaciones, resultados personales y paso 90 aplazado. Trabajar con la candidata completa 51-A03-01, manifiesto `c878d27c0e5f1814e1ea5c67615b34fa17431c85d1deab86767cc74292c7cf00`, desde el worktree aislado. No reconstruir producto si los focos no detectan un defecto.

1. **96 / A-04.01.** Aclarar 30 días como conservación mínima y concretar la política actual sin purga automática. Conservar recibos, fences y todas las dependencias de compensación; diferenciar consulta, replay, nueva inversa y pérdida de historia.
2. **97 / A-04.02.** Separar auditoría transaccional, logs de aplicación y ciclo de servicio. Reutilizar la API paginada y sus metadatos; ofrecer un procedimiento de exportación mínima sin cookies, cuerpos, nombres o JSON interno. La respuesta 503 y su log comparten traceId; no inventar un enlace universal con requestId/eventId.
3. **98 / A-04.03.** PG17 nuevo con la candidata exacta: antes, en y después de 30 días respecto a ancla UTC de fixture; resultado antiguo, tombstone, evidencia incompleta, rollback, ámbitos y correlación observada. No cambiar reloj de Windows ni usar históricos como nuevas ejecuciones. Exportador: negativos antes de implementación y positivos/negativos pertinentes después.
4. **99 / A-04.04.** Manual de consulta y exportación con límites, capacidad, destinos privados, conservación y respuesta a evidencia ausente. Ningún comando de purga o reconstrucción desde el navegador.
5. **100 / A-04.05.** Revisión distinta de fuentes, pruebas y límites, preservación de huellas, escaneo seleccionado y contabilidad sólo acreditada. Aceptación final de Wascar separada.

La retención de backups y de claves MFA continúa en C5/F-06; esta tanda no la redefine. La pérdida total de recibos/fences o una restauración anterior al commit no permite demostrar el pasado: detener el reenvío, conservar el borrador y resolver mediante restauración/contraste autorizado. `notRecorded` no es éxito, cancelación ni prueba de que una solicitud retrasada no llegará.

Se mantienen Npgsql, SQL 001–051, DTO, endpoints, GUI y dependencias. Se reutilizan las investigaciones de operaciones pendientes, A03 y las evidencias de compensación I-02; las nuevas ejecuciones tienen recibos propios. Investigación oficial y decisión en `evidence/s1-20261201/a04-096-100/INVESTIGACION-Y-DECISION.json`.
