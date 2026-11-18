# Corrección I0106 · medición coherente del manifiesto

La revisión independiente reprodujo un fallo medio sobre herramienta `e066e4ad99cf47506e25f4eafbe1310552b99238018dcecb52a448eb71cf52aa`: el análisis podía usar un manifiesto alterado que describía otro CSS y el hash final otro manifiesto aprobado. No se trata de una modificación posterior a generar; la medición mezclaba dos versiones y habilitaba los seis guiones indebidamente.

El autor añadió un negativo independiente en `test_qa_group_guide.py`: fixture sintético con DLL/JS/CSS, sustitución determinista al leer el manifiesto, CSS ajeno preservado y selección previamente válida. Antes falla `True is not false`; después pasa. El revisor conserva su propia reproducción en `review/CONTROLES-ANTES.json`, no sustituida por la del autor.

Cambio mínimo: guardar `manifest_bytes`, analizar ese buffer y calcular SHA256 del mismo buffer. Fuente final `19a6e0ad7f913a01bf7e78920d0631bd14d0313f1c3f9fe392716d187977a512`. No cambia catálogo, funciones de almacenamiento, aplicación o selección.

Regresión final53/53 (18nuevas+35existentes), sin omitidas. Tres mutaciones sobre esa fuente detectadas11/2/1fallos. El resultado HTML del fixture real es byteidéntico al utilizado por Edge; se contrasta sin presentar un segundo recorrido Edge como ejecutado. La corrección no promete medición atómica de todos los archivos ni retención después de generar: sigue siendo integridad de snapshot documental, no autenticación o guardia del host.
