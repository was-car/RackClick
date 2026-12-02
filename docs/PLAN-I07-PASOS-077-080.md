# I-07 · ejecución de pasos77–80 · datos y AC

01.12.2026. Alcance1+2 confirmado por Wascar; rige `CONTRATO-I07-DATOS-Y-AC-v1.md`. La preparación congelada `evidence/s1-20261201/i07-077-080/` conserva la pregunta anterior y no representa el estado vigente. D/VM/QA previa, candidatas49/50, SQL001–050 y pesos se conservan. Sin commits, publicación ni instalación.

## Orden y responsables

1. Coordinador: fijar decisión, contrato y baseline privado de esta fase. Reutilizar investigación y arquitectura anteriores. La reproducción real contra50 ya falla por la ausencia de persistencia del campo tipado y del endpoint de trazado; no es un fallo de fixture.
2. Base de datos: SQL051 aditivo, rechazo de colisiones legadas, validación nativa diferida, catálogo sellado y guardas de pertenencia/tipos/concurrencia; ampliar recibos de esquema. Ownership051, SchemaMigrations y CompensationSchemaAdministration/Command.
3. Backend: entrada tipada de dispositivo, protección de propiedad reservada, lectura autorizada y trazado acotado de datos y AC. Ownership nuevos parciales InternalTopology/Trace, InventoryJson/Devices/HardwareMounting, punto de lectura Store y ruta Program/OpenAPI. No tocar los archivos DB del punto2.
4. Frontend: panel separado de mapa y trazado EN/DE/ES, coordinación de comandos/revisión y confirmación de retirada; Click-Click externo conservado. Ownership componentes nuevos, integración delimitada InventoryPanel, estilos y pruebas propias.
5. Coordinador: consumidores restantes: duplicación con remapeo, import/export con declaración de feature, validación de backup/restore50/51, impacto/consultas. Pruebas API independientes y nativas en PostgreSQL17 nuevo, runtime restringido; build/publicación51 con binlogs privados y frontend fijado. No mezclar obj/bin de compilaciones concurrentes.
6. Ejecutar recorrido de GUI y regresión pertinente sobre candidata51 completa, persistencia/reinicio propio, dos actores, rechazos, Undo/Redo e import/export/backup/restore. Conservar intentos fallidos y separar defectos de fixtures. Crear entrada QA propia; no habilitar casos para D ni convertir pruebas del desarrollador en aceptación de Wascar.
7. Revisión independiente del conjunto, por alguien distinto de los implementadores; corregir reproducciones y repetir sólo los focos afectados. Registrar evidencias, hashes, limitaciones y disponibilidad real.
8. Conciliar exclusivamente I07 y contexto/generadores. Sólo criterios con evidencia y revisión pueden pasar a done. I07 tiene peso0: su cierre no aumenta43,50/100 ni acredita adopción/instalador51. Añadir continuidad/changelog sin reescribir los bytes históricos.

## Compuertas

- Rojo50 observado antes de editar producto. Cada regla nueva tiene negativo/positivo pertinente; no se atribuye fase roja a pruebas añadidas después.
- Datos:2cables+1paso y3cables+2pasos, terminales distintos, sin RJ45–IDC externo ni bridge activo. Óptica sin mapa se declara desconocida.
- AC:1:N y alternativas de ATS separadas; sin unir entradas, sin elegir fuente ni afirmar circuito/energización. PoE sigue documental.
- Cualquier fallo de validación conserva revisión/auditoría/estado; journal y compensación mantienen identidad y no eliminan referencias silenciosamente.
- Sólo nueva candidata y laboratorios aislados. D, las VM, paquetes previos, secretos y resultados manuales no se alteran.
