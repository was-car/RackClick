# Revisión independiente de UI I07

01.12.2026. Fuente R=`C:/RackClick_SVR/.local/github-installable-20261112/worktree`. Producto sólo lectura; archivos propios exclusivamente en `review-frontend/*`. Reutilizados decisión1+2, contrato actual y revisión previa de persistencia. Aplicada guía local React, sin nueva dependencia, cambios de producto ni build.

## Hallazgo reproducido

**P2 abierto: el validador de respuesta de trazado no comprueba modo/dirección/tipo de los cables externos.** `inventory-internal-topology.ts:69–70`, rama cable de `validTopologyTrace`, comprueba ID/extremos pero acepta ambas orientaciones sin examinar type/powerRole. Dos pruebas Node propias fallan con actual=true/expected=false:

1. Snapshot con un cable power entre A.outlet y B.inlet. Un envelope `mode:ac-upstream`, origin=A.outlet, salto A.outlet→B.inlet es aceptado. Ese salto es aguas abajo; la UI puede mostrar la dirección opuesta como upstream si recibe esa respuesta incoherente.
2. El mismo cable y rutas jerárquicas reales dentro de un envelope `mode:data` es aceptado. Un cable de alimentación no pertenece a una ruta de datos.

`probes.mjs` construye snapshots sintéticos y respuestas completas con actor/revisión/ETag/rutas/UUID válidos; no necesita servidor ni modifica inventario. `probes-01.log` conserva5pruebas,3PASS/2FAIL. El caso de control de AC upstream correcto(inlet→outlet) pasa, evitando atribuir el fallo a una fixture inválida.

El servidor actual sí separa estos casos en `InventoryInternalTopologyTrace.cs:76–92`, `AcCable` y filtro del modo data. **No se ha demostrado que la API emita esos envelopes ni que haya bypass del servidor.** El defecto es de validación defensiva del cliente. Corrección acotada propuesta al coordinador: en la rama cable, rechazar power/power_dc en data; para AC exigir power y roles inlet→outlet upstream/outlet→inlet downstream. Preservar el control de IDs/rutas actual.

## Recorrido revisado

- **Ámbito y actor:** `InventoryPanel` instancia con key de usuario+cliente y snapshot actual; pasa authorityLost y la revisión máxima conocida. `InventoryInternalTopology.jsx:33–46` exige inventory.read en cliente y api.actorId igual al actor, separa inventory.edit y oculta contenido al perder autoridad. Token incluye actor/api.actorId/cliente/revisiones/origen/modo/generación; AbortController y contador descartan respuestas tardías. `loadTopologyTrace` revalida actor y señal tras await y comprueba envelope/revisión/ETag. Pruebas existentes de actor tardío/abort ejecutadas por este revisor pasan.
- **Escritura y coordinación:** los drafts usan requiredCapability inventory.edit y el comando device.update tipado. `InventoryPanel.open`, `inventoryWriteCapability` y `OperationDialog.requireWrite/requireCurrent` conservan actor/cliente/capacidad/revisión, bloquean stale drafts y usan prepareCommand/pendingJournal antes del envío. No hay petición directa alternativa del editor ni segundo inventario maestro local. Se inspeccionaron los guards antes/después de awaits y el onCommit del flujo existente; no se ejecutó el navegador.
- **Datos manuales frente a hardware:** botón de dato manual sólo en dispositivo genérico; helper rechaza source manual en hardware y matriz fuera RJ45/RJ45–IDC. Los terminales de un nodo source catalog están deshabilitados y el catálogo se solicita con fromCatalog:true; no se confía en un mapa físico producido por la GUI. Permite retirada explícita de un nodo sellado, no remap silencioso de sus puertos. El servidor sigue siendo la autoridad de revisión sellada exacta.
- **Retirada explícita:** remove/clear ponen confirmedRemoval=false; un nodo guardado que desaparece activa checkbox required. `topologyUpdateCommand` rechaza también la retirada sin reconocimiento, fuera del simple atributo HTML. El documento se clona y no muta snapshot. La prueba propia de clear sin/con reconocimiento pasa; no afirmo prueba DOM del submit del checkbox.
- **AC:** sólo ofrece puertos power con roles inlet/outlet correctos, manteniendo arrays separados y selection unknown. Checkbox de reconocimiento manual y textos EN/DE/ES declaran dependencia documental. `ac-dependency` en el validador sí exige outputs→inputs para upstream e inputs→outputs para downstream; las pruebas existentes rechazan el atajo inlet→inlet y activeFeed seleccionado. El hallazgo anterior corresponde a la rama distinta cable.
- **Literalidad/XSS:** nombres de dispositivos/nodos/puertos/grupos y route(path).join aparecen como hijos de JSX o valores controlados; no se encontró dangerouslySetInnerHTML/innerHTML/eval ni href construido desde esos datos en los archivos revisados. React conserva su escape. Las pruebas Node comprueban conservación literal de etiquetas `<svg/onload=1>`/`<img>` y que sólo se traducen descriptores de cara/rol; eso no equivale a una ejecución DOM/XSS en navegador.
- **Idiomas y límites:** palabras EN/DE/ES tienen el mismo conjunto de claves no vacías; distinguen documented_path de servicio/PoE/energización no verificados, alternativas AC desconocidas, open_end/continuidad/ciclo/ambigüedad/límite. Nombres propios permanecen literales. Formularios usan labels/fieldset/legend, errores role=alert y resultados aria-live; no se acredita navegación por teclado o legibilidad visual sin navegador.
- **React:** hooks incondicionales y limpieza del efecto de lectura. useMemo limita la ordenación de puertos a snapshot/equipo; los objetos del snapshot siguen en dependencias para revalidar el resultado tras refresh. No se sugieren memoizaciones/dependencias nuevas por una recomendación genérica ni se atribuye rendimiento medido.

## Pruebas propias ejecutadas

Node fijo: `C:/RackClick_SVR/.local/node-v24.21.0-win-x64/node.exe`, SHA256 `ba4e6d110e8c1592a1ecd390f6b05f3da124b13871a5be62b341a07a853c6c32`.

| Ejecución | Resultado | Evidencia |
|---|---|---|
| `node --test development/frontend/tests/inventory-internal-topology.test.mjs development/frontend/tests/i07-topology-transport.test.mjs` |16/16PASS |`existing-focus-01.log` |
| `RACKCLICK_REVIEW_SOURCE=R; node --test review-frontend/probes.mjs` |3/5PASS,2FAIL |`probes-01.log` |

La primera suite es de los autores, ejecutada ahora por el revisor; la segunda son probes negativos propios. Advertencia Node MODULE_TYPELESS_PACKAGE_JSON conservada; no se modificó package.json.

Identidad de fuentes inspeccionadas antes de una eventual corrección:

- `InventoryInternalTopology.jsx`: `a7d80f7a0f8c85ba5832b7cc2c45c2b47ca526d71262ee58049b84721ca4987b`.
- `inventory-internal-topology.ts`: `981e0fd6b760a654e9876b56b059f3632a7ce4fb2fc8415dab073eeeb79bb5ce`.
- `inventory-internal-topology-words.ts`: `f3547ea2e1a07283953bbf75ed5d76142b450e8d04eaeb4efad6f2883ee5a8c1`.
- `InventoryPanel.jsx`: `7e3642c05e874a3be7bd690d5ecb81f53a209abde79be53dac212cfb39f7e94c`.
- `OperationDialog.jsx`: `498098a85cf18b97e52d4c10bba36660ec61621f92ef9c7080b38a85c77eeb38`.

También consultados helpers inventory-operation-permission/api/model/read-views y los tests/harness browser I07 en lectura. Fuente de skill: `C:/Users/w.p/.codex/skills/react-best-practices/SKILL.md`, reglas rerender-dependencies y js-index-maps.

No ejecutado: build/frontend transform, PostgreSQL, API HTTP, navegador/DOM/Edge, QA/VM/D, instalación, Git o commits. No se verificó el bundle de una candidata por ejecutar fuentes Node. La candidata51-01 conserva sus fallos históricos; este informe no la acepta retroactivamente ni sustituye las pruebas integrales del coordinador para51-02.
