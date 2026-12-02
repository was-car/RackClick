# I07 · candidata51-01 bloqueada en bootstrap

Ejecución nueva iniciada `2026-12-01T08:16:22.754081+00:00`, Windows11/PostgreSQL17.11, duración44.453s. Manifest externo `8304c1d2ae2984ce6aa0cb887b8c1333e8482400e88373f422233778c160cdeb`, DLL `bc6bab3e151a8b984df7fe5032f25f2af7da6ddcf48cbfbd59cfe0303e6a4dcb`, frontend `12c80b150117882d81d3cc645a671916fd6a7f65866cb7d951fd6ca3b2943563`;79archivos exactos antes/después.

**14tests seleccionados,14fallos de setUp,0errores de unittest. Ningún fixture completó bootstrap y ninguna acciónHTTP deI07 se ejecutó.** El CLI de bootstrap devuelve1. El log nativo del cluster nuevo contiene el diagnóstico repetido: `syntax error at end of input at character 4301`, durante `CREATE FUNCTION public.rc_internal_topology_valid(house uuid,customer uuid,device uuid,topology jsonb)` de la migración51.

Hallazgo **P1 bloqueante de inicialización**: la candidata no prepara una base nueva. Esto no es un resultado funcional rojo/verde de los14focosI07. El mismo soporte de fixtures completó los dos rojos previos de candidata50; las fuentes congeladas se conservan. Se notificó inmediatamente al coordinador y al responsableDB, sin editar producto/SQL.

Comando del runner: argumentos iguales al primer rojo, cambiando candidata a `R/.local/i07-7780-20261201/candidate51-01`, el manifestSHA anterior y output a `R/.local/i07-topology-api-green51-01`; sin `--case`, selecciona14focos. Fuente ejecutada `91d608461e352f3296ca49e6132a695d6d0b0ca6937ca9f0be4f8771a4aa8483`, copia exacta privada. Resultado estructurado saneado: `51-01-result.json`.

Límite del registro original: `restrictedRuntime:true` era una bandera de la plantilla del runner, no una comprobación alcanzada en esta ejecución. Todos los setUp fallaron antes de sus asserts de privilegios. El soporte sí creó identidades owner/runtime separadas conforme a MatrixLab; no se atribuye aquí preparación nativa de runtime51. El runner actual registra `fixturesReady` y calcula esa bandera sólo después de verificar cada fixture; también conserva stdout/stderr del bootstrap en archivos privados, porque el helper reutilizado sólo devolvía su código y descartaba el diagnóstico.

ClusterPG detenido, ningúnASP.NET iniciado, candidata intacta. Sin instalación/build/D/VM/QAmanual ni secretos en evidencia pública. No hay verde51 ni adopción. Índice43,50/100 conservado. Próximo: candidata nueva tras corregir migración y repetir el foco mínimo antes de ampliar.
