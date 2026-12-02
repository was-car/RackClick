# I03.05 · comprobaciones de candidata técnica final

30.11.2026. Tres recorridos nuevos Edge sobreHTTP/PG17.11, todosPASS, con el manifiesto completo `CANDIDATA-LAB49.json`. No se construyó ni instaló el producto. Las fuentes y sus comandos están en `FUENTES-Y-COMANDOS.json`.

| Recorrido | Evidencia nueva | Persistencia/atomicidad |
|---|---|---|
|Legacy cara/PoE|`legacy-face-receipt.json`, `legacy-face-browser.json`|5guardadosGUI;9tablas exactas;2negativos422atómicos;403/404porámbito;otra cuenta,recarga yreinicio propio.|
|ResumenPoE|`poe-summary-receipt.json`, `poe-summary-browser.json`|OFF/ON,unknown/0/decimales/AC/presupuesto,avisos plegados,otra sesión/recarga,EN/DE/ES y390px;9tablas exactas yreinicio propio.|
|Matriz ortogonal|`matrix-receipt.json`, `matrix-browser.json`, `matrix-checks.json`|33presets/452puertos,23tipos/46puertos genéricos,92guardadosGUI,24cables conservados,otra cuenta,recarga,9tablas exactas yreinicio propio.|

`INTENTOS-Y-CORRECCIONES.json` conserva dos expectativas propias erróneas y los diffs de fixture:DCsinclasificación se normaliza adc enHTTP, y sólo27de33presetsdeclaranpuertos. Nuevas bases en cada intento; ningún defecto ni cambio de producto inferido. Se preservan las fuentes anteriores y logs completos bajo`.local`.

No se declara ejecución exhaustiva de todas las parejasHTTP, creaciónGUI de la semillaSQL, reinstalaciónWindows, disponibilidad enD, certificación física o aceptación manual. Las capturas del rack de23tipos son viewport inferior; las asercionesDOM cubren todos susIDs. Todos los servidores/clústeres propios quedaron detenidos. El expediente general y sus límites están en `docs/PASOS-059-063-MATRIZ-CONECTORES-CARAS-POE.md`.

Adenda de revisión: el límite inglés heredado «No real QA/PG or Windows restart» en el recibo del navegador se conserva. Ese archivo no pruebaPG; el reciboPython separado sí acreditaPG17.11 nuevo de laboratorio, sin acceder aQA real ni reiniciarWindows.
