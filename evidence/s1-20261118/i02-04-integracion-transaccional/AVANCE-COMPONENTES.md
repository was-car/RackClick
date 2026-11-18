# Paso55 · integración transaccional en curso

18.11.2026. **Componentes probados; I-02.04 no está completado.** Trabajo nuevo de producto en la copia aislada R; los códigos de ROOT y la candidata congelada no se sustituyen por estos resultados. D y todas las VM permanecen intactas.

- Grupo genérico: filas, grafo, almacenamiento, transición y adaptador v1 preservan claves/valores y recibos. La revisión distinta detectó un hueco semántico en el delta; se corrigió con negativos antes de aceptar el componente.
- Consentimiento: preview/ACK/consumo con reloj de PostgreSQL, unión a sesión/epoch/evidencia/recibo y rollback. Metadatos autorizantes compactos evitan leer el historial completo para devolver un replay.
- Autoridad: orden mantenimiento→request→casa→cliente→sesión, capacidades del efecto resuelto y ReadCommitted. La revisión independiente favorable cubre componentes, no la nueva API ni el alcance completo33/8.
- Captura nativa: nueve tablas, OLD/NEW completos, reducción por clave tipada,36secciones con fragmentos64KiB y conteos bigint. Los24casos finales SQL comprueban también que la captura original no se complete en otra transacción. Los13casos anteriores con runtime restringido cubren un subconjunto declarado, no toda la suite owner.
- Transporte: las474pruebas puras registradas incluyen403anteriores y71nuevas de protocolo/transporte/documento. El contador grande se prueba como metadato, no mediante miles de millones de filas.

**En ejecución:** sellado en C# y savepoint que incluye mutación original/recibo; captura de conjuntos y anclas por perfil; procedencia/autorización de plantillas/catálogo/hardware; aplicación de las restantes inversas. Después faltan el controlador común, preview/ACK/API y migración/grants/Restore, cobertura33/8 y revisión integrada. No se habilita una GUI ni una instalación por estas piezas aisladas.

Igualdad de filas: semántica JSONB tipada conforme contrato54§3, NULL distinto de0 y sin conversión decimal por .NET. Fragmentos y raíces protegen los bytes canónicos de cada fila guardada; no se promete igualdad de la escala de representación numérica.

Pruebas locales: PostgreSQL17.11 y SDK10.0.401 fijado; binlogs/credenciales/salidas crudas privados. Los ensayos crean laboratorios independientes y detienen sus clústeres. Las incidencias de fixture/compilación y ejecuciones rojas quedan conservadas, sin contarlas como verdes.

Contabilidad conservada:77done/201pending/2in_progress; I-02.04 e I-02.05 en progreso. Índice34,45/100 del cierre restante, sin crédito nuevo ni porcentaje global nuevo. Las firmas finales y resultados seleccionados están en `REGISTRO-COMPONENTES.json`; las revisiones iniciales no sustituyen la revisión final del flujo integrado.
