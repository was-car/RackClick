## Adenda vigente · 18.11.2026

55 y56 están completados técnicamente en fuentes49 y laboratorios. El texto siguiente describe la primera tanda y conserva sus límites históricos; no es el estado actual. Ver [cierre56](PASO-056-GUI-Y-PRUEBAS.md), [manual EN/DE/ES](MANUAL-DESHACER-REHACER-49.md) y evidencia i02-05-cierre. D/VM/instalador48 se conservan;57/aceptación y Windows49 pendientes.

# I-02.05 · Pruebas, GUI y manual de compensación

18.11.2026. Paso56 en ejecución, dependiente de la implementación completa del55. Conservar D y reutilizar la evidencia vigente; sin desplegar ni modificar instalaciones.

## Tanda 1

1. Fijar fuentes, evidencias anteriores y artefactos privados. Reutilizar las163 pruebas unitarias,9 PG y24 controles de revisión registrados en55, sin presentarlos como ejecuciones nuevas.
2. Añadir cuatro casos de componente sobre PG17 nuevo y rol restringido: dos escritores con la misma identidad de evidencia esperando un bloqueo observado (commit y abort), identidades independientes concurrentes y fallo externo de auditoría con rollback de datos/evidencia y preservación del control anterior.
3. Repetir los20 casos HTTP existentes y el escenario GUI existente de Deshacer de grupos con una copia identificada del servidor de desarrollo y frontend48. No confundir este recorrido v1 con las inversas v2 ni con Rehacer.
4. Documentar cobertura por nivel y pasos manuales, con las funciones aún no integradas expresamente indisponibles. Mantener el catálogo QA y los resultados personales intactos al no cambiar comportamiento visible.
5. Revisión independiente acotada, comprobación de integridad y registro de resultados. Mantener crédito0,55/56 en progreso y las pruebas de integración restantes abiertas.

## Pendientes para completar56

Tras55, ejecutar por familia las guardas frente a cambios ajenos y reutilización de UUID de inventario, corrupción semántica/contextual, concurrencia de comandos, replay autorizado, consentimiento, rollback y causalidad Undo/Redo. Integrar y probar GUI/manual EN/DE/ES con autorización real y persistencia; actualizar QA sólo según disponibilidad efectiva. Revisión distinta del recorrido completo antes de acreditar el punto.

No hay modificación de producto en esta tanda: se añade cobertura al componente existente. No corresponde inventar una fase roja de un defecto que no se ha observado. Cualquier fallo de fixture se registra aparte; si aparece un defecto real, reproducir antes de corregir.

[Dictamen de la tanda](../evidence/s1-20261118/i02-05-pruebas/review/DICTAMEN.md). El punto56 sigue en progreso, sin crédito; la revisión no sustituye la integración de55.
