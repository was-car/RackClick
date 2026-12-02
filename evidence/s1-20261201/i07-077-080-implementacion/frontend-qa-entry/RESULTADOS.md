# I07 · entrada QA propia · preparada para el coordinador

01.12.2026. **Preparada y fijada; sin ejecutar seed, PostgreSQL, servidor, navegador o lifecycle.** No se ha usado D, VM, cuentas reales ni QA previa. No acredita disponibilidad ni resultados manuales.

## Entrega

Seis archivos nuevos en R: `tools/windows/Qa-I07.py`, `tools/build_i07_qa_guide.py`, `docs/QA-I07-LOCAL.json`, `ABRIR-QA-I07.cmd`, `DETENER-QA-I07.cmd`, `GUIA-QA-I07.html`. Las entradas CMD son ASCII/CRLF.

La candidata51-04 se fija por manifest`f8a21c0c47342543f2f86d3d32ef155ca33f8b771dc6a0799644eb4b37cfad97`, DLL`43ab34fdd85af155fe4e3d6304596a87362e7de88bf2471ecd8d38059bdaef73` y frontend`edbf01df528315d56f91a9318d90f60c71e46124f6ea58aa81952fa939c3191f`. El coordinador indica esta candidata; el agente sólo comprobó sus79archivos por lectura. ROOT debe disponer de esa copia exacta antes del lifecycle.

HOME/SCOPE/PROFILE/entrypoint, base, puntero y perfil Edge propios de I07. Sólo directorios `manual-qa-i07-<32hex>` bajo `.local/labs`; sólo loopback y runtime restringido `rc_runtime_<suffix>`. Rechaza ámbito, origen, base/rol, archivo de artefactos, schema o pins alterados. El wrapper reutiliza Job/supervisor/serve de Qa-Local mediante referencias sustituidas dentro de este proceso; no importa ni usa el estado actual de I06. La copia de candidata se crea una sola vez y se valida también al reabrir/detener.

La fase inicial estaba deliberadamente sin pins y fallaba antes de leer/capturar estado. Tras recibir los pins del coordinador quedaron fijados; `availability` sigue `prepared_pinned_not_executed`.

## Seed preparado, no ejecutado

`seed(lab,database,artifacts)` devuelve `(ids,passwords)`. Bootstrap nativo51; cuenta `i07-writer`; jerarquía, Dose2RJ45 sin mapa, extremos de datos, ATS2inlets+2outlets sin mapa y extremos AC creados por API. Dos cables de datos y cuatro cables AC externos, ninguno crea un paso interno por inferencia. Cuentas/grupos sintéticos mediante SQL de fixture cerrado y endpoint nativo de contraseña. `i07-peer`:read/editcliente; `i07-reader`:sólolecturacliente. Tres contraseñas aleatorias independientes, exclusivamente privadas.

`ids.i07={deviceId,acDeviceId,reader,peer}` sirve al runner Edge. Se amplió **sólo el runner propio** para leer `RACKCLICK_I07_PASSWORDS_JSON` del entorno privado y crear contextos de autenticación con la contraseña independiente. No se mete el mapa de contraseñas en fixture público, recibos o documentación. Sharedsupport sin cambios. WriterES,readerDE,peerEN y captura390px preparados; no se afirman como ejecutados.

## Verificado

- `probe-guards.py`: **11/11 PASS**, sin procesos/PG. Scope/directory, rechazo de configuración ajena, rol owner prohibido, E/S previa a pins impedida, idioma faltante y escape HTML, CMD propiosASCII/CRLF. Pruebas posteriores al componente nuevo; no tuvieron fase roja y no se presentan como tales.
- Generador propio `--write`/`--check`:5casos en3idiomas, HTML exacto, sin modificar DB/resultados. Estado todavía preparado.
- Parse AST de Python y `node --check` del runner: salida0. `verify_candidate` sobre la copia R de51-04:79archivos y pins comprobados por lectura.

No se ejecutó el comando start/open/stop ni se crearon HOME/labs/cuentas por este agente. El lifecycle real queda al coordinador. La guía no registra Pass de Wascar ni cambia estados de sus casos anteriores. I07 conserva peso0; índice43,50/100 sin crédito nuevo.
