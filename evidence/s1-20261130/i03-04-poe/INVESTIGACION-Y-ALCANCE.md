# I-03.04 · Preparación del foco de presupuesto PoE

30.11.2026, fecha de entrega del encargo. Preparado mientras se contrastaban59/60; el coordinador autorizó la ejecución61 después de terminar la corrida60. El resultado nuevo está en `focus01/`, separado de la evidencia histórica. Esta nota de investigación no acredita61 por sí sola; cierre formal ycontabilidad a cargo del coordinador.

Criterio literal: «Presupuesto nulo/cero/límite/excedido y watts heterogéneos/desconocidos, OFF/AC excluidos. No nueva restricción de suministro sin contrato».

Se reutilizan `poe-budget.ts` (`poeEnabled`, `poeBudget` y conversor privado `decimal`), `PoeBudgetSummary`, las ocho pruebas existentes de `poe-budget.test.mjs` y el guion existente `test_poe_budget_summary_gui.py`/`browser-poe-budget-summary.mjs`. Helper, ocho pruebas, componente y guion Python coinciden por SHA256 entre ROOT y R. No se crea otro test en `development/frontend/tests`: el criterio principal ya tiene cobertura. La matriz aislada amplía evidencia de límites y compara las funciones puras con la referencia pinada; no cambia comportamiento.

Referencia primaria local: RC9 adoptada, miembros HTML `63a60c4b52360211e1ae90b2e38541dc76bf372007219868e7c203af9223ea96` y JSX `dda18f60915b0058a8d65329e04464599bb3b3d6e48532dc48efc213328fa7ad`, ya contrastados en58. Se leen las copias privadas `.local/i0301-20261119/adopted-source.jsx` y `adopted.html` de ROOT y se exige el pin antes de ejecutar exclusivamente `irPoeEnabled`, `irPoeStats` e `irPoeSummary`. No se evalúa la aplicación completa. La referencia define diez tipos; las trece ampliaciones actuales se distinguen, sin atribuirlas a RC9.

Investigación previa reutilizada: `docs/GUI-PRESUPUESTO-POE-S1.md` y `evidence/s1-20261017/seis-tandas-63-68/poe65/CIERRE.md` de ROOT, más cierre63–68, contrato de inventario y paso58. El documento GUI no está presente en R: se consulta el original de ROOT y se registra su procedencia sin copiarlo ni reparar enlaces históricos ajenos. Esas ejecuciones de octubre son historia; no se presentan como ejecuciones nuevas. El propio producto adoptado es la fuente primaria pertinente para semántica y paridad; no se añade dependencia, biblioteca, instalación o cambio de versión. Node24.21.0 existente usa módulos incorporados y lectura TS nativa.

La lectura directa y el grafo best-effort de `rackclick-desarrollo` ubican los símbolos actuales; los cuatro caminos consultados muestran `metadata_match`, índice19.11.2026, sin presumir completitud. La lectura real de los archivos y sus hashes prevalecen para esta tanda.

Límites del encargo: sólo Node puro y evidencia nueva; sin GUI, PostgreSQL, HTTP, .NET/build, SQL/migraciones, D, VM, QA real, instaladores, cuentas o publicación. Sin commits/push. El coordinador ejecutará62 y cualquier comprobación PG propia sobre pareja coherente. La revisión independiente y la contabilidad corresponden al coordinador; no se editan ledger, continuidad, changelog, pruebas históricas, fixtures compartidos o producto.

Observaciones para contrastar, sin corrección intuitiva:

- RC9 suma `Number` binarios; el helper actual suma y compara los decimales representados por `Number.toString()` con BigInt. Para0.1+0.2 frente0.3 la referencia devuelve0.30000000000000004 y el helper0.3/sin exceso. Es diferencia explícita y corrección ya registrada en65, no cambio nuevo ni igualdad universal de las sumas.
- Elegibilidad idéntica: sólo RJ45/RJ45PoE, `true` explícito o legacyRJ45PoE sin `false`. Ni `disabled` ni `faulty` apagan PoE documentado. OFF conserva watts; AC queda excluido. Desconocidos no equivalen a0.
- El resumen distingue presupuesto nulo/0 y avisa datos incompletos; la presentación RC9 original sólo mostraba presupuesto cuando era mayor que0. No se infiere suministro real, medición o certificación.
- El helper es agregador defensivo, no validador del rango de escritura: números finitos positivos superiores a90/999999 también se agregan. El servidor valida watts0–90 (`InventoryRules.Watts`, `InventoryJson.Number`) y presupuesto0–999999; el editor manual mantiene máximo9999. Los negativos HTTP/PG existentes se leen, no se ejecutan aquí.
- Guardia estática preexistente `CreateFromCatalog`: `knownWatts > budget` produce422. La matriz nueva contrastó el pin del catálogo y99filas (33presets/452puertos por idioma),todos sus watts iniciales nulos. Por tanto no se demostró un defecto alcanzable por esa guardia con elcatálogoactual. No se extiende esa guardia ni se impone una restricción nueva; no se ejecutó esa rutaHTTP/PG.
