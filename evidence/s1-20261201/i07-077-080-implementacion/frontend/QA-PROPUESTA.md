# I07 · recorridos visibles propuestos para la guía

Propuesta para el coordinador; no habilita disponibilidad en D ni sustituye resultados de Wascar. Requiere candidata51 comprobada y laboratorio I07 propio. No se han ejecutado aún estos recorridos en Edge por este agente.

1. Abrir cliente → herramientas secundarias → **Pasos internos y trazado**. Elegir un equipo genérico con dos terminales de datos. **Configurar pasos internos** → **Añadir paso pasivo de datos**. Escribir nombre literal, elegir A y B por grupo/etiqueta, marcar declaración pasiva y guardar. Se espera commit confirmado y el mismo UUID de cada puerto/cable.
2. Elegir puerto inicial → **Trazar ruta**. Se esperan saltos **Cable externo** y **Paso interno pasivo**, rutas actuales y advertencia de servicio/PoE no verificados. No se afirma que un router una sus interfaces.
3. En equipo con dos inlets power y outputs reales, configurar **Añadir dependencia AC**, elegir ambas entradas y salidas y confirmar límite documental. Trazar **AC hacia arriba** desde una salida. Se esperan dos alternativas, fuente desconocida y ninguna unión entre entradas.
4. Abrir editor → retirar nodo o **Retirar todos los pasos**. Intentar guardar sin marcar confirmación: no se despacha el comando. Confirmar expresamente permite la retirada interna y conserva cables externos.
5. Recargar y abrir otra sesión autorizada: mismos nodos y terminales. Con cuenta sólo lectura se ve mapa/trazado, sin botón de edición. Un cambio de cuenta, ámbito o revisión invalida la lectura previa y no muestra su resultado como actual.
6. Cambiar EN/DE/ES: textos de acciones, estados y límites traducidos; nombre escrito por usuario conservado. Pantalla estrecha: controles dentro de ancho disponible, selección por desplegable, sin alterar rack/frontal/trasera.

Runner preparado: `development/frontend/tests/browser-i07-internal-topology.mjs`. Entrada explícita `fixture.i07`: deviceId genérico sin mapa, acDeviceId con dos entradas/una o más salidas sin mapa, reader con lectura y peer opcional autorizado. Sólo laboratorio loopback del harness existente.
