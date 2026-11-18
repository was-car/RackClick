# I-01.06 · Plan de guiones ligados a candidata

> Ejecución: Codex, con `superpowers:executing-plans`; una revisión independiente acotada al estabilizar el cambio. Sin commits.

**Objetivo:** añadir guiones por botón/campo, habilitados sólo en candidata seleccionada real, conservando resultados (paso50 del plan numerado).

**Arquitectura:** reutilizar `qa_guide.py`, el catálogo y el almacenamiento/exportación existentes. QA112–117 tendrán una compuerta específica: selección manual/RC9 válida, cuentas preparadas y manifiesto/76 archivos de aplicación medidos, que coincidan con la candidata revisada del paso49. La guía informa un snapshot al generarla, no salud del servidor, instalación ni aceptación de Wascar.

**Tecnologías:** Python3.12 estándar, HTML/JS existentes y Edge/CDP en perfil sintético nuevo. Sin dependencias ni build de producto.

**Especificación:** `PLAN-CIERRE-RACKCLICK.json`, I-01.06; `PASO-049-CANDIDATA-DESHACER-GRUPOS.md` y evidencia49 sellada. I01.07 queda fuera.

## Límites

- D, las VM, selecciones QA y observaciones personales intactas. No leer resultados de Wascar.
- Conservar roles, idioma y GUI RC9; sólo herramienta documental y guiones.
- Fuente de la selección: `current.json` → `manual-qa.json` → `artifactDirectory` dentro del laboratorio identificado o un hijo directo de `versions`.
- El hash de `manifest.json` se fija en el catálogo; los nombres y bytes de servidor/frontend se contrastan con ese manifiesto. Rechazar enlaces/reparse y rutas que salgan del ámbito antes de recorrerlas.
- Las selecciones actuales siguen sin habilitar estos casos. Copias reales de artefactos en un fixture nuevo prueban el positivo; no se simula que se instaló esa candidata.

## Focos de revisión

Declaraciones de hash sin archivos; un solo lado del par correcto; archivo adicional/ausente/alterado; rutas redirigidas o fuera del laboratorio; conservar notas antiguas al cambiar caso/versión y separación manual/RC9.

## Tanda única

- [x] Capturar estado Git, fuentes, guías, catálogo y137 evidencias anteriores; investigar reutilización.
- [x] Escribir negativos/positivo de la compuerta y registrar rojo sobre herramienta previa.
- [x] Implementar medición de sólo lectura y compuerta específica; actualizar únicamente QA112–117 y su registro de candidata. Mantener formato de notas/importación/exportación.
- [x] Ejecutar suite de guía y foco nuevo, positivo con candidata real/negativos, y Edge con perfil nuevo para conservación/exportación/importación. Regenerar guía manual y RC9 sin cambiar selección.
- [x] Revisión independiente; conciliar sólo I01.06 si cumple, regenerar registro/contabilidad y contrastar integridad final.

No se repite la batería de producto49 ni se acreditan pruebas PostgreSQL nuevas por generar HTML. La investigación y los resultados se conservan en `evidence/s1-20261117/i01-06-guiones/`.

[Revisión independiente](../evidence/s1-20261117/i01-06-guiones/review/DICTAMEN.md). Disponibilidad condicional de guiones, no aceptación manual ni cierre de I01.07.
