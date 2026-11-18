# Paso 47 · revisión de seguridad por rutas

17.11.2026. Ejecutar el criterio existente F-12.04 sobre la candidata44 exacta (servidor768, SQL48, frontendf46d). F-12.03 se conserva con su observación de certificados; no se investiga ni cambia el almacén de Windows en esta tanda. D y todas las VM quedan fuera. No hay commits, publicación, nuevas dependencias ni cambios de producto previstos.

## Tareas

- [x] Fijar Git, fuentes, candidata y evidencias previas. Usar el worktree existente review/f09-05-20261112; no crear otro piloto ni reconstruir la DLL para revisar.
- [x] Elaborar matriz ruta→datos externos→SQL/identificador→autorización→salida→prueba. Cubrir auth/MFA, clientes/inventario, administración, plantillas y reportes HTML/SVG/CSV/Excel, por familias representativas y auxiliares compartidos. Los comandos CLI de migración/recuperación se distinguen de los listeners runtime.
- [x] Revisar valores SQL parametrizados y origen cerrado de tablas/columnas/filtros dinámicos; React/DOM y escritores de documentos, sin asumir que JSON o CSP sustituyen escape; separación owner/runtime y secretos.
- [x] Reutilizar55 casos de45 (52 con peticionesHTTP+3auxiliares),3recorridos/16bloques reales de46 y regresiónNode43 por identidad de artefactos. Ejecutar de nuevo negativos pertinentes de ámbito/lectura/escritura, entradas hostiles y DDL en laboratorio PostgreSQL17.11 nuevo y acotado. Ejecutar un recorrido DOM/descarga con datos hostiles si el existente es compatible con la pareja final.
- [x] Usar búsquedas/SAST y escaneo de secretos como complemento. Clasificar hallazgos, no convertir coincidencias o ausencia de coincidencias en seguridad demostrada. Si hay defecto de producto, conservar reproducción y sólo entonces corregir con negativo previo, candidata nueva y regresión afectada.
- [x] Revisión independiente acotada del conjunto y evidencia, sin repetir por inercia las suites. Documentar cobertura exacta y límites; actualizar sólo F12.04 si cumple el criterio, más continuidad/changelog y registros generados. Conservar QA personal y los pesos vigentes.

## Criterio de cierre

Valores externos tratados como datos; identificadores SQL sólo desde listas internas; texto hostil literal en UI/SVG/reportes; autorización por ámbito vigente en lectura/escritura/replay; secretos fuera de artefactos; ejecuciónSQL sin propiedad/superusuario/DDL. Pruebas negativas y controles válidos ligados a DLL768/SQL48/frontendf46d, no sólo SAST. No promete auditoría universal, penetración externa, rotación de secretos, instalación nueva, F12.05 ni adopción.

El checkpoint pesa0: índice32,13/100 del cierre restante sin incremento. No calcular otro porcentaje global ni sumar pruebas como puntos.

[Dictamen independiente](../evidence/s1-20261117/f12-04-rutas/review/DICTAMEN.md). Cierre técnico de47; F12.05 y adopción siguen pendientes.
