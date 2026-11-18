# I02.04 · Investigación antes de implementar

18.11.2026. Se revisaron contratos52/53/54, matriz33/8, evidencia49 y fixtures `pg_support`, migrador48, csproj/SDK y permisos runtime. Se reutiliza el worktree existente;227archivos de evidencia previa y644/656fuentes se fijaron antes de editar. No se consulta ni modifica D.

Referencias primarias consultadas: [Microsoft, Utf8JsonWriter](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.utf8jsonwriter?view=net-10.0), para escritura secuencial de JSON sin caché global; [PostgreSQL17, triggers](https://www.postgresql.org/docs/17/triggers.html), para evaluar captura de cambios; locks/ReadCommitted se reutilizan del paso54. No se copió código externo ni se cambió dependencia o versión.

Decisión para la primera tanda: implementar transporte de una sección con buffer fijo, catálogo de efectos y persistencia transaccional como componentes separados. El transporte verifica contexto/cotas e integridad/UTF8, no filas JSON o autorizaciones de inventario. Se reutiliza el decoder estricto del runtime, en vez de un validador Unicode nuevo. La raíz pública incluye dominio, cabecera canónica, índices/longitudes/digests y conteos finales con encuadre inequívoco.

El almacenamiento se ensaya con SQL de componente aplicado explícitamente por el owner a una DB nueva, y llamadas del código bajo otro rol NOSUPERUSER/sinDDL con SELECT/INSERT. No se registra en SchemaMigrations ni se promueve a paquete antes de integrar productores, semántica/guardas, consentimiento y ejecución. Capturar mediante triggers se investigó, pero no se adopta en esta tanda: no inventar un recorder universal sin validar sus efectos, permisos y recursos.

Los contratos siguen exigiendo todo el alcance pendiente. Estos componentes no habilitan operaciones.compensate universales ni operations.redo, no cambian sus endpoints y no acreditan I02.04 completo. La investigación posterior será proporcional a cada integración y conservará esta evidencia válida.
