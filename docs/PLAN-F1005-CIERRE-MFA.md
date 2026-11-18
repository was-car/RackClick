# Paso 38 · revisión conjunta de política y administración MFA

16.11.2026 · F-10.05. Fecha de informe según el cliente. Continuación autorizada en el worktree existente; conservar los pasos33–37 y D. Sin operaciones de VM, SCM, cuentas instaladas, commits ni publicación.

**Objetivo:** contrastar el criterio completo de F-10 y registrar una revisión independiente del resultado, reutilizando la evidencia válida. Especificación: ledger v4, checkpointsF-10.01–.05 y decisión de45días/exención global del29.10. No volver a decidir la política ni rebaselinar pesos.

**Método:** verificar bytes, fuentes, recibos de pruebas y revisiones antes de considerar código nuevo. No implementar otra pantalla ni generar otra candidata para un cierre documental. Las pruebas aprobadas sólo se repiten si hay un cambio o un hueco concreto. La matriz final debe cubrir panel, acciones, autoridad/reautenticación, sesiones/desafíos, concurrencia/rollback, transición y exigibilidad.

## Investigación y decisión

Reutilizar planes y resultados34–37, F-07.05/F-08.02 y la versiónv4. Las fuentes primarias oficiales ya consultadas están fijadas en esas evidencias; no hay una nueva técnica ni dependencia que investigar. Contrastar además aplicación/frontend actuales con manifiestos de distribución, bundle, payload y entrega20 existentes. Un artefacto integrado no acredita por sí solo instalación limpia, Restore, custodia/SCM ni aceptación de Wascar.

## Tareas

- [x] Fijar el ledger y las fuentes de entrada, comprobar hashes/recibos privados y públicos sin abrir credenciales, y detectar cualquier cambio desde los cuatro dictámenes.
- [x] Elaborar `MATRIZ-CIERRE.md`, `REUTILIZACION.json`, `INTEGRIDAD.json` y `RESULTADOS.md`: unir los casos por identidad sin sumar repeticiones; atribuir pruebas PostgreSQL/HTTP, Node y Edge a sus ejecuciones reales. Distinguir alcance de laboratorio, contenido de candidata y ensayo nativo.
- [x] Contrastar el paquete20 en lectura y conciliar los hitos de F-10 con evidencia: implementación/pruebas/revisión técnicas frente a integración operativa y aceptación. Mantener explícitos los pendientes de F-07/F-08/F-09/F-11; no acreditarlos por este cierre.
- [x] Obtener dictamen distinto sobre el criterio completo y sus límites. Resolver bloqueantes antes de acreditar sólo F-10.05 con su1/2existente. No fabricar aceptación manual ni pedir repetir una política ya confirmada.
- [x] Actualizar paso38, continuidad, CHANGELOG y ledger; regenerar progreso → hoja maestra → plan numerado, comprobar estructura/pesos, preservar QA personal y escanear la selección final.

## Focos de revisión

La exención exige ambas capacidades globales y sólo permite desactivar el factor propio; no cancelar pending ni administrar a otra persona con una sesión de contraseña. La fecha no se reinicia al quitar factor, reiniciar el host o repetir el alta. Las sesiones sólo de contraseña vencidas pierden acceso aunque su fila siga presente; la transición tras contraseña válida materializa revocaciones. Los desafíos y la recuperación no dan API hasta confirmar factor. No llamar ejecución nueva a un TRX histórico ni tratar la prueba administrativa de Wascar del29.10 como aceptación de todos los negativos actuales.
