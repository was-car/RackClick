# I07 · candidata51-03 ·2focosPASS

Ejecución nueva iniciada `2026-12-01T08:28:45.715620+00:00`, Windows11/PostgreSQL17.11, duración36.594s. Manifest externo `643e7e53e911de5d32c0bae651e652322f471b5aded45e77fb6bb15d26ce322e`; DLL `43ab34fdd85af155fe4e3d6304596a87362e7de88bf2471ecd8d38059bdaef73`; frontend exacto de02. Los79archivos permanecen exactos antes/después.

**2tests/2PASS/0fallos/0errores.** Repetidos únicamente los dos fallos de02, con el mismo runner y expectativas:

- `data-idc-catalog`: resolución servidor de24pares de catálogo sellado, Dose genéricaIDC/RJ45, ruta de3cables+2pasos internos en ambos sentidos, rechazo409/connection_incompatible del cableRJ45/IDC externo y409/internal_topology_exists al pedir otra adopción.
- `catalog-compensation`: adopción tipada de24pares, campos y puertos/grupos de hardware exactos; preview/impacto/ACK/Undo/Redo nativos de device.update, restaurando los mismosUUID de nodos y terminales.

El coordinador corrigió únicamente la construcción deUUID de puertos del mapa de catálogo como strings canónicosD, evitando pasar JsonValue<Guid> al lector estricto deIDs. Línea observada y hash de su fuente en51-03-fix-source.json. Este agente no modificó producto ni relajó las aserciones o el parser. El defecto funcional observado en02 queda cubierto por este verdefocal.

Comando del runner: candidata `R/.local/i07-7780-20261201/candidate51-03`, manifestSHA anterior, outputnuevo `R/.local/i07-topology-api-focus51-03`, `--case data-idc-catalog --case catalog-compensation`. Fuente ejecutada idéntica a02: `d221701f4599d1ff172169e3ef1a276bea93b463e9d3b5ceb156e1f5d938a032`. Dosfixtures nuevos y runtime separado/restringido verificado; ambosASP.NET y el cluster detenidos. Resultado saneado en51-03-result.json, rawprivado en.local.

**No se ha repetido la suite14completa sobre03.** Sus12focos restantes sólo están acreditados en02. Pendiente la regresión final del conjunto al estabilizar la candidata; no GUI/QAmanual, instalación, D/VM, build, pg_dump/restore nativo ni adopción. Índice43,50/100 conservado.
