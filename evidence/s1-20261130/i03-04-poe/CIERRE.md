# Paso61 / I-03.04 · Foco independiente de presupuesto PoE

30.11.2026. Ejecución autorizada por el coordinador después de terminar la corrida60. Autor del foco: `i03_poe61_20261130`. **8/8 pruebas existentes y matriz19/368/6 correctas; reproducción independiente final favorable con resultado idéntico.** El estado formal de61 y cualquier conciliación contable corresponden al coordinador. No se acredita62/63 ni QA de Wascar.

## Resultado nuevo y comandos

Windows11build26300, Node24.21.0 previamente disponible; binarioSHA256 `ba4e6d110e8c1592a1ecd390f6b05f3da124b13871a5be62b341a07a853c6c32`. Ejecución nueva `focus01` a las22:23:19–22:23:20UTC del30.11.2026; no se redatan logs históricos. Ambos comandos devolvieron0, sin fallos, cancelaciones u omisiones. El resumen de proceso/tiempo/pins está en [RESULTADO.json](focus01/RESULTADO.json).

```powershell
# cwd: C:\RackClick_SVR\.local\github-installable-20261112\worktree
& 'C:/RackClick_SVR/.local/node-v24.21.0-win-x64/node.exe' --test development/frontend/tests/poe-budget.test.mjs
& 'C:/RackClick_SVR/.local/node-v24.21.0-win-x64/node.exe' evidence/s1-20261130/i03-04-poe/probe-poe.mjs `
  'C:/RackClick_SVR/.local/github-installable-20261112/worktree' `
  'C:/RackClick_SVR/.local/i0301-20261119' '<nuevo archivo de salida JSON>'
```

El segundo comando reproduce el comprobador exacto archivado, SHA256 `69e0ecd8e110ef65541660666b18f0f50558aa9f445ed93f78a914dc28807880`; `focus01` ejecutó su copia privada de idénticos bytes. Se exige salida nueva. Los dos miembrosRC9 deben conservar los nombres `adopted-source.jsx` y `adopted.html` y sus pins adoptados. Sólo se evalúan funciones puras acotadas enVMNode; no se abre elHTML.

| Ejecución del autor | Resultado observado |
|---|---|
| Ocho pruebas existentes `poe-budget.test.mjs` |8PASS/0FAIL/0SKIP;95.2206msNode,0.141s pared |
| Escenarios de presupuesto/watts |19/19PASS; nulo/0/igualdad/exceso, mezcla heterogénea, unknown, OFF/AC, legacy y límites |
| Elegibilidad por tipo/estado/poe |368/368;160combinaciones de10tiposRC9 y208 de13tipos añadidos, diferenciadas |
| Escalares inválidos en watts y presupuesto |6/6grupos; ausencia/null/NaN/Infinity/-1/cadena0, sin coaccionar a0 |
| Catálogo pinado |99filas;33presets/452puertos por idiomaEN/DE/ES,1356puertos observados,todos conwattsnull |
| Tiempo de la matriz completa |0.094s pared; salida0 |

Son dimensiones de evidencia, no funciones, clics, casosPG o puntos nuevos. [Matriz completa con valores de entrada/esperados/observados y comparaciónRC9](focus01/MATRIZ-CASOS.json). Node emitió `MODULE_TYPELESS_PACKAGE_JSON` por autodetecciónESM del `.ts`, conservado en los logs; no es una excepción ni se editó `package.json` para suprimirlo. La salida completa está en `units.stdout.log`, `units.stderr.log`, `matrix.stdout.log` y `matrix.stderr.log` de `focus01/`.

## Semántica contrastada

Presupuesto nulo es no documentado;0 es valor conocido y el exceso sólo aparece si watts conocidos son mayores.0W de un puerto es conocido, mientras null/ausencia/inválidos aumentan desconocidos. La suma no declara consumo completo cuando faltan watts. Sólo RJ45/RJ45PoEPoEON son elegibles; RJ45 requieretrue, legacyRJ45PoE conservaON salvofalse. Los cuatro estadosfree/reserved/disabled/faulty no modifican esa elegibilidad. OFF9.5yAC90 quedan excluidos; se verificó que el cálculo no muta ninguna entrada. No se confunde esta inmutabilidad con un commit persistido.

La referencia adoptada suma conNumberbinario; para0.1+0.2 devuelve0.30000000000000004. El helper actual suma/compara los decimales representados por `Number.toString()` exactamente medianteBigInt; devuelve0.3y no avisa exceso frente0.3. Es corrección previa registrada en65, declarada aquí sin cambiar producto. Un exceso representado pequeño sí avisa. En escala extrema,la comparación puede conservar un exceso aunque el total convertido para mostrar vuelva al mismoNumber del presupuesto; esa robustez fuera del rango de escritura no autoriza valores fuera de0–90/0–999999. No se recuperan dígitos perdidos alparsearJSON.

El agregador no valida el rango de escritura:90.1W/1000000de presupuesto,si finitos positivos, se agregan en la matriz defensiva. Por lectura,el servidor limita wattsnullable0–90 ypresupuesto0–999999; el editor manual mantiene9999. Se leyeron los negativosPGexistentes de90.1/-1 ybudget-1/1000000,pero **no se ejecutaron esos rechazosHTTP/PG en61**.

`CreateFromCatalog` contiene una guardia preexistente `knownWatts > budget`→422. El catálogo actual pinado genera todos sus wattsnulos; no se demostró defecto alcanzable por esa guardia con estos presets. No se añade ni extiende una restricción de suministro. El resumen esreadonly y sus avisos no bloquean comandos; no acredita medición eléctrica,encaje ni certificación de circuito.

## Archivos y símbolos consultados

R salvo procedenciaROOT explícita; rutas de fuente/pins exactos en [FUENTES-BEFORE.json](FUENTES-BEFORE.json) y [FUENTES-AFTER.json](FUENTES-AFTER.json).

- `development/frontend/src/poe-budget.ts`: `poeEnabled`, `poeBudget`, conversor privado `decimal`.
- `development/frontend/src/PoeBudgetSummary.jsx`: `PoeBudgetSummary`, diccionarioEN/DE/ES, filtrocliente/rack, avisosreadonly.
- `development/frontend/tests/poe-budget.test.mjs`: ocho pruebas existentes; ningún archivo de pruebas nuevo enfrontend.
- `development/frontend/tests/browser-poe-budget-summary.mjs` y `development/server/tests/test_poe_budget_summary_gui.py`: guion/fixure/resumen/entradas, sólo leídos; coordinador ejecuta62.
- `InventoryRules.cs`: `Watts`, `PortTypes`; `InventoryJson.cs`: `Number`; `InventoryDevices.cs`: `Device`, `UpdatePorts`; `InventoryCatalogDevices.cs`: `CreateFromCatalog`. Bajo `development/server/src/RackClick.Domain`/`RackClick.Server` según manifiesto.
- `development/frontend/src/InventoryPanel.jsx`: `number`, editor equipo ypuertos; `inventory-model.ts`: `projectToRc9`, proyecciónnull→undefined para wattsRC9.
- `development/catalog/rc9-catalog.json`: catálogo33×3 pinado; tests existentes `test_inventory_postgres.py.test_port_poe_off_preserves_watts_and_face_identity` y `test_inventory_catalog.py.test_closed_inputs_limits_ap_and_placement`, sólo leídos.
- RC9 adoptadaROOT: `irPoeEnabled`, `irPoeStats`, `irPoeSummary`; rangosJSX45–47/HTML494–504 yhashesde sección dentro de la matriz. PinsmiembroJSX `dda18f60915b0058a8d65329e04464599bb3b3d6e48532dc48efc213328fa7ad`, HTML `63a60c4b52360211e1ae90b2e38541dc76bf372007219868e7c203af9223ea96`.
- Documentación: AGENTS/briefing, continuidad/inicio/contrato/mapa/aceptación/README/equipo, contrato inventario§85, paso58/sus manifiestos; `GUI-PRESUPUESTO-POE-S1.md` ycierres63–68/PoE65deROOT. DocumentoGUIausente enR y sin copiarlo. Evidencia histórica pinada para contexto, no nueva ejecución.
- Grafo best-effort `rackclick-desarrollo`: consulta de símbolos y cobertura dehelper/componente/test/InventoryRules conmetadata_match, índice19.11.2026; sin asumircompletitud ni sustituir lectura real.

## Hallazgos, conservación y límites

**Sin defectoP1/P2 reproducido en este foco.** P3estático de autosuficiencia del comprobador detectado por revisión preparatoria ycorregido antes de ejecutar: pin delcatálogo yconteosno vacuos. No se inventa un rojo ejecutado. [Registro](REVISION-PREPARATORIA.md). La advertenciaNode es diagnóstica, no fallo de producto.

Revisión final distinta: `i03_poe61_20261130/poe_matrix_review` ejecutó una vez sus propios comandosNode:8/8PASS89.5924ms ymatriz19/368/6/99PASS. Comparación íntegra idéntica salvo `actualMeasuredUtc`, SHA256normalizado `22f25c5591adc8ac401fbf12aaa77cabaf75a5ac48c629a1751b941a9c9a765e`; añadió oráculo independiente de fraccionesracionales para19escenarios y verificó368elegibilidades,6inválidos,99presets y38pinsbefore/after. El revisor registró dos fallos posprueba de su generador de dictamen (regexUnicode yconsolaCP1252); corrigió sólo lectura/presentación yreanalizó loslogs ya guardados,sinrepetirNode. Sus tiempos depared no quedaron registrados,no se reconstruyen. [Dictamen](review/DICTAMEN.md) · [resultado propio](review/RESULTADO.json).

Conservaciónexactabefore/after:14fuentesporárbolROOT/R,8rutascontextoporcadaárbol (presencias y ausencias),dosmiembrosRC9 ybinarioNode. Además se comprobaron de nuevo los tres artefactos de contextoR contra los pins registrados en58: DLL `92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d`, app.js `5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e` yCSS `259db36410d51571cc567331bad6852dbbe67871ab64273a992b8affc06c14f7`; los tres coinciden. Es lectura porhash, sin build ni pruebaGUI/PG. [Recibo](ARTEFACTOS-CONTEXTO.json).

Las fuentes relevantes deproducto/pruebas no tienen diff; no se modificaron producto, tests históricos, fixtures compartidos, build/csproj/locks/SQL ni referencias adoptadas. Sólo documentación/evidencia asignadas y runnerprivado. No se editan ledger/continuidad/changelog oQA.

No ejecutado:GUI/navegador,PostgreSQL/HTTP,.NET/build,SQL/migración,instalación,servicios,cuentas,D/VM/QAreal,commits/push/publicación. El coordinador llevará62con pareja coherente yPGpropio; no se duplica su laboratorio ni se presentan losverdes63–68como actuales.

La evidencia no cambia por sí sola elporcentaje global ni los pesos. `PROGRESO-GLOBAL.md` sigue siendo elcriterio; conciliación numérica eI03final corresponden al coordinador yrevisión global63. Adopción porWascar pendiente.
