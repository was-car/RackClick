# Revisión independiente · I-01.06 · 17.11.2026

**Favorable sobre la fuente final `19a6e0ad7f913a01bf7e78920d0631bd14d0313f1c3f9fe392716d187977a512`. `criterionMet: true`.** Revisor: agente `i0106_qa_review`, distinto del implementador. Alcance literal: «Añadir guiones por botón/campo, habilitados sólo en candidata seleccionada real; conservar resultados». No cierra I01.07, el resultado I01 completo ni la aceptación de Wascar.

## Hallazgo y resolución

**R-01 · Gravedad media · resuelto por el autor y verificado.** La fuente inicial `e066e4ad…` parseaba el manifiesto y posteriormente lo reabría para calcular su identidad. Un cambio entre ambas lecturas podía combinar el contenido de un manifiesto no revisado con el hash del aprobado. Mi prueba determinista hizo disponible QA112–117 con CSS cambiado, sin cambiar DLL/app.js y dejando el manifiesto aprobado en disco. Esto sucedía dentro de la medición; no era sólo el límite documentado de cambios posteriores a generar la guía. Se reprodujo dos veces; se conserva la última salida roja en `CONTROLES-ANTES.log/json`.

El autor corrigió la causa: parseo y SHA256 proceden de `manifest_bytes`, una sola lectura. No implementé ni edité esa corrección. El mismo control pasa sobre la fuente final: devuelve una identidad no aprobada y los seis casos permanecen no disponibles. Sin hallazgos abiertos bloqueantes en el alcance revisado.

## Comprobaciones ejecutadas por este revisor

- Windows, Python 3.12, sin instalaciones. Suite inicial: **52/52 PASS**. Suite final: **53/53 PASS**, 0 fallos/errores/omisiones; comando `C:/Python312/python.exe -X utf8 -B -m unittest tools.tests.test_qa_group_guide tools.tests.test_qa_guide -v`. Salida final copiada sin alterar a `PYTHON-SUITE-FINAL.log`.
- **Cuatro controles propios: 3 PASS/1 FAIL antes; 4/4 PASS después.** Manifiesto coordinado con payload y cambio entre lecturas; selección cambiada y separación manual/RC9; traversal y junction con bytes válidos; conservación de catálogo/almacenamiento/metadatos. Código en `test_independent_i0106.py`, salidas en `CONTROLES-FINAL.log/json`.
- Los fixtures propios copian únicamente la aplicación F12-48-01 a un laboratorio privado nuevo. Se midieron independientemente el manifiesto aprobado y los **76 payloads** (58 servidor, incluidos 48 SQL; 18 frontend), antes del positivo. Marcadores de roles y punteros son sintéticos. No hay DB, servidor iniciado ni aprovisionamiento real de cuentas en estos fixtures.
- Comparación directa con `before/worktree`: mismos 186 IDs; los otros **180 casos y sus metadatos son iguales**; script desde `const key=` byteidéntico, con claves manual/RC9 e importación que conserva registros no incluidos; los 35 tests históricos son byteidénticos.
- Inspección de los dos HTML generados: perfiles manual/RC9 correctos, 186 casos, fingerprints actuales de QA112–117 y seis casos no disponibles. No leí punteros/configuraciones reales ni resultados personales para esta comprobación.

## Contraste funcional de guiones

QA112/113 concuerdan con `InventoryPanel.groupEditor/undoPorts`, `InventoryGroupCompensationScope` y sus textos: ampliación pura, último grupo, UUID, confirmación requerida, Cancelar/reabrir y eliminación con preview. QA114–116 concuerdan con `OperationDialog.queryPending/cancelPending/submit`, guardas de actor/cliente/revisión, avisos de recuperación y actualización de cliente. QA117 concuerda con `InventoryPanel.reorder/instant` y `IntegratedPhysicalRack`: títulos Subir/Bajar, orden por IDs y escritura rápida sin diálogo.

La candidata del catálogo coincide con la identidad de evidencia49: manifiesto `3ef5e4e9…`, servidor `768df75e…`, frontend `f46d3b69…`, esquema48. Los seis casos exigen la selección local medida, registro exacto de candidata, configuración válida y marcador de roles. Declaraciones de hash o fuentes de desarrollo por sí solas no los habilitan. Las precondiciones y el resultado Bloqueado explican pendientes/segundo perfil ausentes, sin fabricar un Pass.

## Reutilización y límites

Leí los resultados de autor de Edge (8 bloques) y del paso49 (20 API/PG, 54 Node y un escenario Edge/cuatro bloques); **no los ejecuté nuevamente**. También leí las mutaciones del autor; no son pruebas independientes nuevas mías. El rojo de autor previo a implementar la función permanece descrito como función no admitida, sin convertirlo en defecto del producto anterior.

No ejecuté Edge, PostgreSQL, Node, MFA, TLS, SCM, New/Restore, VM, D ni instalación. No comprobé procesos vivos, esquema aplicado, permisos actuales o cuentas reales. La disponibilidad es un snapshot documental, sin bloqueo atómico de todos los archivos ni vigilancia posterior. No autentica el host remoto ni demuestra QA manual realizada. La conservación dinámica de notas en navegador se apoya en el JS byteidéntico y en la evidencia Edge del autor, con atribución explícita.

Sólo creé pruebas/evidencia en esta carpeta y fixtures/logs privados en `.local/i0106-20261117/review-private`. No modifiqué producto, herramienta, catálogo, ledger, documentación compartida, selección QA ni trabajo ajeno. No hubo commits, push o publicación. `CONSULTADOS.json` enumera archivos/símbolos y hashes; `VERIFICACION.json` fija el alcance y `SHA256SUMS.txt` sella únicamente esta carpeta.

El índice de cierre restante al inicio era 32,49/100; no es porcentaje global. Esta revisión no cambia contabilidad ni reestima el porcentaje de entrega completa. La acreditación de I01.06 corresponde al coordinador; I01.07 y aceptación final siguen pendientes.
