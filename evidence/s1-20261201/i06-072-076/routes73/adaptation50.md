# Adaptación del arnés para candidata50

Autorizada por el coordinador el01.12.2026 tras el rechazo seguro de hardwaremove por el journal49. El PASS73 de candidata49 y sus fuentes ejecutadas/recibos se conservan exactos en routes73-01; esta modificación del arnés no reinterpreta aquella ejecución como esquema50.

Antes de editar se revisó el verificador de manifiesto completo deQa-I04/Qa-I06 y la política local de artefactos fijados. Reutiliza SHA256/pathlib y contratoCANDIDATE.json, sin nuevas dependencias ni cambios de producto. Fuentes primarias ya consultadas enresearch.md siguen aplicando; sólo se amplía selección explícita de entrada.

Decisión: añadir --candidate y --expected-manifest-sha256 como pareja. El SHAexterno debe coincidir; después validar la totalidad de78archivos/schema50, lista real exacta y bytes de cada registro, sin rutas fuera del candidato. Derivar DLL, frontend, esquema y recuento desde ese manifiesto confiable. Sin ambos flags se conserva el modo original49 con sus pinsDLL/frontend77. No modificar aserciones de rutas, SQL, revocación ni guionEdge. No ejecutarEdge hasta confirmación de candidata50/pines y APIgreen.
