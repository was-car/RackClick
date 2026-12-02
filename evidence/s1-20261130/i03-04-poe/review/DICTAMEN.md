# I-03.04 · Revisión independiente del foco PoE61

30.11.2026, fecha de entrega. Revisor: `/root/i03_poe61_20261130/poe_matrix_review`, distinto del autor. **Dictamen favorable dentro del alcance numérico de61**: reproducción nueva8/8PASS y matriz19/368/6/99PASS; resultado normalizado idéntico al del autor. La conciliación formal de61 y el cierre global63 corresponden al coordinador. No se acredita62 ni aceptación de Wascar.

## Qué ejecuté realmente

Node24.21.0 previamente disponible, sin instalación. Cwd de ambos comandos: `C:/RackClick_SVR/.local/github-installable-20261112/worktree` (R).

```powershell
& 'C:/RackClick_SVR/.local/node-v24.21.0-win-x64/node.exe' --test development/frontend/tests/poe-budget.test.mjs
& 'C:/RackClick_SVR/.local/node-v24.21.0-win-x64/node.exe' `
  '.local/i03-poe61-20261130/poe-matrix.mjs' `
  'C:/RackClick_SVR/.local/github-installable-20261112/worktree' `
  'C:/RackClick_SVR/.local/i0301-20261119' `
  'evidence/s1-20261130/i03-04-poe/review/MATRIZ-CASOS.json'
```

Los dos comandos terminaron0 y se ejecutaron una sola vez por este revisor. Ocho pruebas,8PASS/0FAIL/0SKIP, duración comunicada por Node89.5924ms. Se conservan logs propios `units.stdout.log`, `units.stderr.log`, `matrix.stdout.log` y `matrix.stderr.log`, sin sobrescribir `focus01` del autor. Los tiempos de pared no quedaron registrados al fallar después el generador del dictamen; no se reconstruyen ni sustituyen por tiempos del autor. La advertencia `MODULE_TYPELESS_PACKAGE_JSON` se conserva; no se cambió `package.json`.

Tras ejecutar Node, el generador privado de este revisor falló al buscar el prefijo del resumen: `\W` no reconoció el carácterUnicodeℹ. Se corrigió el lector a prefijos explícitos y se reanalizaron sólo los logs ya guardados. Ese reanálisis completó las aserciones y escribió el JSON, pero imprimirlo íntegro por cp1252 produjo `UnicodeEncodeError` porℹ; se cambió únicamente la salida de consola a un resumenASCII. El reanálisis final terminó0. **Ninguna de estas dos correcciones repitió Node ni modificó producto, pruebas o matriz.** Los incidentes del arnés están identificados en `RESULTADO.json`; no se presentan como fallos PoE ni se ocultan como primera corrida del dictamen correcta.

## Contraste independiente y pins

La comparación íntegra de ambas matrices ignora exclusivamente `actualMeasuredUtc`. HashSHA256 del JSON normalizado, ordenado y compacto: `22f25c5591adc8ac401fbf12aaa77cabaf75a5ac48c629a1751b941a9c9a765e`.

Además de repetir el comprobador del autor, el revisor calculó los19escenarios con fracciones racionales de los decimales recibidos y comprobó los19totales binarios legacy por separado. Verificó las368filas de elegibilidad contra los23tipos leídos de `InventoryRules.PortTypes`, unicidad de la combinación tipo/estado/poe,160filas originalesRC9/208posteriores y16elegibles. Comprobó seis clases de escalares inválidos,33presets/452puertos por idioma y99filas/1356puertos de catálogo conwattsnull. Los conteos son dimensiones de evidencia, no funciones, clics, pruebasPG o puntos adicionales.

Los38archivos observados antes y después permanecieron idénticos: fuentes seleccionadas deROOT/R, referenciasRC9, herramientaNode, runner y recibos del autor. Detalle en `PINS-BEFORE.json` y `PINS-AFTER.json`. Pins relevantes:

| Entrada | SHA256 |
|---|---|
| Runner privado; copia pública exacta `../probe-poe.mjs` | `69e0ecd8e110ef65541660666b18f0f50558aa9f445ed93f78a914dc28807880` |
| `poe-budget.ts` | `c077b04283b3d96213d3488eea4e55aa2e31d6b46b0868257db68fa84e4efa94` |
| `poe-budget.test.mjs` | `9aa996f3c84d8ff6bf6f66f992e0dee70394a98b4381ad6a6719c18406f079a0` |
| `PoeBudgetSummary.jsx` | `a78b93082666ca533d517c6ee9778c8c9250eab501f1b6b88b61156b393fdc47` |
| `rc9-catalog.json` | `764aa2d016057bc8232f86d4b82a5ef7c156667e906460d1b6bdef51ffcfcd92` |
| RC9 JSX | `dda18f60915b0058a8d65329e04464599bb3b3d6e48532dc48efc213328fa7ad` |
| RC9 HTML | `63a60c4b52360211e1ae90b2e38541dc76bf372007219868e7c203af9223ea96` |
| Node | `ba4e6d110e8c1592a1ecd390f6b05f3da124b13871a5be62b341a07a853c6c32` |

## Hallazgos y semántica

- **Sin defectoP1/P2 reproducido en este foco.** Los19casos conservan null≠0, desconocidos, mezcla heterogénea, igualdad/exceso, OFF/AC excluidos y entradas sin mutación. ON disabled/faulty cuenta conforme RC9; RJ45 requieretrue y RJ45PoE legacy permaneceON salvofalse.
- **P3 estático preparatorio corregido por el autor:** el catálogo no tenía pin propio ni cardinalidades obligatorias dentro de la matriz. Ahora se exigen pin y33/452por idioma,99/1356total; verificado por lectura y reproducción. No se inventa una ejecución roja de esa versión previa.
- **P3 del arnés del revisor:** dos fallos de lectura/presentación posteriores a los comandos, descritos arriba y enJSON; sólo se reanalizó evidencia propia existente.
- La diferencia decimal actual frenteRC9 es explícita:0.1+0.2 produce0.3en el helper y0.30000000000000004en `irPoeStats`. La comparación exacta usa los decimales de `Number.toString()` y mantiene excesos representados sin tolerancia; no recupera dígitos perdidos alparsearJSON. Casos extremos fuera del rango de escritura son robustez del agregador, no autorización de valores físicos.
- El helper es agregador defensivo, no validador del rango:90.1W/1000000de presupuesto se agregan en los casos defensivos. Watts0–90/presupuesto0–999999 y negativosHTTP/PG se comprobaron **por lectura de código**, sin ejecutar esos rechazos. La guardia catálogo preexistente no se presenta como defecto alcanzable con presets cuyoswattsinicialessonnull, ni se impone una restricción nueva de suministro.

## Archivos y símbolos consultados

Se leyeron AGENTS y briefing; documentos de cobertura/investigación y cierre del autor; runner, `collect.py`, recibos `focus01`, manifiestos before/after y registro de revisión preparatoria. Código: `poeEnabled`, `poeBudget` y `decimal` en `development/frontend/src/poe-budget.ts`; `PoeBudgetSummary` y sus mensajes; ocho pruebas en `development/frontend/tests/poe-budget.test.mjs`; RC9 pinada `irPoeEnabled`, `irPoeStats`, `irPoeSummary`; `InventoryRules.Watts`/`PortTypes`, `InventoryJson.Number`, `InventoryDevices` y `CreateFromCatalog`; guiones `browser-poe-budget-summary.mjs`/`test_poe_budget_summary_gui.py`. Los caminos completos de las fuentes observadas están en los manifiestos de pins propios.

No ejecutado: GUI/navegador, PostgreSQL, HTTP, .NET/build, SQL/migraciones, instalaciones, servicios, cuentas, D/VM/QAreal, commits/push. No se modificó producto ni se creó test de desarrollo nuevo. No se convierten63–68,58 o recibos del autor en ejecuciones del revisor. El foco no prueba persistencia, límitesHTTP/PG, medición eléctrica ni suministro. Sin modificación de métricas o porcentaje global;62y revisión global63 continúan según coordinación.
