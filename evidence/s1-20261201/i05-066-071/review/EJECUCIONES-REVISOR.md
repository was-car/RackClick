# Ejecuciones propias e incidencias

No se ejecutan PostgreSQL, GUI, build ni entradaQA. Todas las salidas y scripts de esta revisión se escriben exclusivamente en review/.

| Orden | Comando/foco | Resultado observado |
|---|---|---|
|1|`C:/Python312/python.exe -B evidence/s1-20261201/i05-066-071/review/review_checks.py`|Exit1, `SyntaxError: '(' was never closed`, línea63. Paréntesis omitido en el script nuevo del revisor; no se ejecutaron los controles. Corregido únicamente ese archivo de revisión.|
|2|Mismo comando tras corrección|Exit0,34 controles PASS; `CONTROLES-PROPIOS.json`.|
|3|Consulta de disponibilidad `Get-Command node`|Node no está en PATH. No es una ejecución de tests. Se emplea después el Node fijado por `development/toolchain.lock.json`.|
|4|Node24.21.0 del lock, `--test .local/github-installable-20261112/worktree/development/frontend/tests/connection-batch.test.mjs`|Exit0,7/7 PASS,357,6904ms. AdvertenciaMODULE_TYPELESS_PACKAGE_JSON conservada en `connection-batch-output.txt` sin modificar producto.|
|5|`C:/Python312/python.exe -B evidence/s1-20261201/i05-066-071/review/review_literal_receipts.py`|Exit0,19 controles PASS; `LITERALIDAD-BYTES-REVISOR.json`. Son verificaciones independientes sobre archivos descargados por el autor, no una nueva ejecuciónGUI/PG.|
|6|`C:/Python312/python.exe -B evidence/s1-20261201/i05-066-071/review/review_manual_bindings.py` mientras se ajustaban/copían las guías|Exit1, `AssertionError: Guide and HTML exact in ROOT/R`, después de comprobar el contenido estructurado/HTML deROOT. Sin reciboPASS ni crédito. Se comunica al coordinador para esperar la copia final y repetir este foco.|
|7|Mismo foco después de estabilizar las copias finales|Exit0,29 controles PASS; `QA-VINCULOS-REVISOR.json`. No se ejecutó el launcher.|
|8|`review_final_receipts_and_proposal.py`, primer intento|Exit1 en contabilidad por expectativa del revisor: contaba sólo checkpoints de tareas puntuadas para los totales de estados. El ledger tiene280 checkpoints,268 puntuados; los12 restantes se incluyen en done/pending pero no en puntos. Los puntos467/12 y497/12 ya eran correctos. Sólo se corrigió el resumen del script de revisión, sin tocar el ledger.|
|9|Mismo foco, con totales y conservación de arneses históricos contrastados|Exit0,28 controles PASS; `RECIBOS-Y-PROPUESTA-REVISOR.json`. Verificación de propuesta únicamente, sin aplicar cambios.|
|10|`review_checks.py` al estabilizar las fuentes finales|Exit0,34 controles PASS; mismos controles, no34 nuevos. Actualiza pins de los tests finales en `CONTROLES-PROPIOS.json`.|

Los recibos finales posteriores se registran en los JSON propios y en el dictamen. No se convierte ningún intento fallido ni lectura histórica en una ejecución nueva correcta.

## Adenda tras aplicación

`review_applied_addendum.py`: exit0,28 controles propios PASS en el primer intento. Ledgers reales y sufijos históricos exactos; sin generadores/PG/GUI/build propios. Se conserva el dictamen anterior y se emite ADENDA-APLICACION.json/MD.
