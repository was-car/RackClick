# Adenda independiente de diseño I07 · revisión congelada

01.12.2026 · Estado: **ready_for_scope_decision**. Propuesta actual suficiente para elegir alcance; no aprobación de implementación, candidata o adopción.
Se conserva el dictamen original. D01–D04 quedan concretadas en diseño; sus invariantes y resultados requieren pruebas reales si se incluye el trazado.

- **D01:** E2 usa panel Panduit DP24688TGY y Dose sintética con dos terminales explícitos; E4 es control negativo sin mapa/SKU, sin retirar fibra del alcance propuesto.
- **D02:** matriz interna y autoridad del mapa separadas de cables externos; RJ45↔IDC interno no habilita ese cable externo ni continuidad por propiedades libres.
- **D03:** cabecera más dos extremos, unicidad de terminal en ambos ordinales, FK y comprobación diferida, con carrera y pares invertidos como verificaciones futuras.
- **D04:** resultado tipado, revisión y terminación; estados advertidos sin alterar topología, servicio no verificado; PSE/PD sólo con rol respaldado, sin inferir por color/alias/AP ni convertir desconocido en dato.

Wascar decide los ejemplos necesarios y si la primera entrega incluye rutas pasivas, límite externo o alcance AC adicional. La consulta de alcance sigue pendiente.
Detenerse sin mapa, no inventar polaridad/fibra y fijar cotas/HTTP son decisiones de ingeniería; no se convierten en preguntas de producto ni en exclusión de fibra.
Si se incluye, 80 exige contrato afinado, migración/implementación, consumidores y pruebas propias PG/GUI/compensación/backup-restore; este documento no acredita ninguna.
Cuatro checkpoints y seis milestones I07 pending; peso0, crédito0 e índice43,50/100 intactos. Sin nueva estimación global.

Cinco controles documentales C1–C5 PASS, detallados en ADENDA-DISENO.json; ROOT/R sólo contrastados byte a byte para propuesta MD y ejemplos JSON.
COMPROBACION-EJEMPLOS.json contiene dos diagramas escritos del coordinador: evidencia reutilizada, sin motor, PostgreSQL, navegador, compilación ni acuerdo de Wascar.
Propuesta final congelada SHA256: `f1a484c08601458e40db4e16ca388420909ad08250a1ba6cd8aba7d0d1f491b0`. Esta adenda fija la versión actual; VERIFICACION.json conserva su hash histórico sin reescribirse.
Ejemplos JSON SHA256: `6061bbff6cb0cfb7adfbb2b7ba4fc6eea8e28f7f53a9951226d0b7b7b41918fd`. El grupo K histórico puede diferir en LF/CRLF ROOT/R; no se normalizó ni se reclama igualdad binaria general.
Sólo se añaden esta adenda, su JSON y SHA256SUMS en review; los tres archivos originales quedan exactos. Fuentes actuales fijadas por hash; revisión congelada.
