# Contraste independiente de las correcciones editoriales R3

02.12.2026 · Revisor del dictamen inicial. Clon de publicación en `C:/RackClick_SVR/.local/github-update-20261202/repository`, rama `documentation/manual-r3-20261202`, con modificaciones documentales sobre `48a7b97eff4ec817f930d4498312899e739bdd63`. Directorios del producto, bases, cuentas, VM y resultados de Wascar fuera de esta intervención.

## Resultados reproducidos en esta ronda

| Objeto | Comprobación propia | Resultado |
|---|---|---|
| Fichas de interfaz | `C:/Python312/python.exe -X utf8 -B tools/docs/test_reference_semantics_r3.py` | 13 pruebas pasaron. Comparé además las seis fichas modificadas con sus callbacks y las variantes de sus descriptores. |
| Controles Windows | `C:/Python312/python.exe -X utf8 -B tools/docs/test_windows_results_r3.py` | Cuatro pruebas pasaron. Leí las cinco entradas `installed.open/access/verify/export` y `backup.export-folder` en la proyección JSON y las contrasté con el lanzador y el exportador en PowerShell. |
| Fotografía Windows | `C:/Python312/python.exe -X utf8 -B tools/docs/extract_windows_manual.py --check` | Coincidencia reproducida de 35 campos, 44 acciones, 27 estados, 9 CLI, 15 suboperaciones, 31 fuentes y 37 códigos del lanzador. |
| Paquete histórico | `C:/Python312/python.exe -X utf8 -B tools/docs/compare_native20_reference.py --archive <ZIP20 autorizado> --check` | Coincidencia completa del JSON editorial. Rehice el cruce de miembros y la comparación de líneas del lanzador con una sonda independiente de Python, en memoria. |
| Conservación | SHA-256 recalculado con `hashlib` sobre el ZIP02 documental | `9d54ead1aa680a07e96539960102c9e866e1aa334e0fb65ea947c1a78a1ea5bb`, igual al del dictamen inicial. |

El cruce complementario leyó la base con `git show HEAD:docs/manual/reference/inventory-contracts.json`, las fichas actuales y `surface.json`. En cada uno de los seis módulos comparé los conjuntos completos de sitios de acciones antes/después, y contrasté la existencia del sitio y de los cuatro textos editoriales en ES/DE/EN para las filas corregidas. Resultaron 49 filas nuevas o modificadas en seis módulos. La unión de sitios se conservó en los seis. El ensayo del autor que encontró fallos en el manual02 no forma parte de mis ejecuciones de esta ronda.

### Interfaz

Ahora los botones para crear sitio, edificio, sala, rack, equipo, hardware, Dose, dispositivo final y parejas remiten a sus propios efectos. El sitio real de duplicación conserva la revisión de conexiones internas y puertos reservados. La limpieza de equipos seleccionados y la cancelación del extremo Click-Click tienen consecuencias documentadas distintas. Recuperar una intención y abrir el panel de plantillas se describen por el efecto de sus callbacks. La navegación a herramientas conserva el alcance de foco/desplazamiento.

Contrasté las 9 variantes de edición con `development/frontend/src/InventoryPanel.jsx:144–149,172–176,192–206,214–219,238`. Comparé el borrado de sitio/edificio/sala con la condición de la línea 153 y el lote con las líneas 155–161. La operación ya distingue la vista previa de rack/equipo de la solicitud para órganos de la jerarquía. Las fichas de importación distinguen el cambio de página que revoca el acuse del mapa paginado a 50 filas. Comprobé los dos botones de topología, retirada local de una pareja y las variantes de ampliación frente a las fuentes citadas en el primer informe.

### Panel Windows

El panel deriva los resultados a su acción correspondiente. La apertura del navegador o del fichero privado es distinta de verificar tras el reinicio. El exportador empieza en un proceso hijo, y su ficha de destino distingue cancelación con `success=false` y salida 0. También explica la incertidumbre si falla la escritura del recibo administrativo después de establecer `export_complete`. Esta última condición es una inferencia estática de las líneas 75–80 del exportador.

### Procedencia de Online20

La sonda independiente leyó únicamente el ZIP autorizado `RackClick-Windows-Online-20.zip` y su miembro `RackClick-Core20.zip` con `zipfile`/memoria. Recalculó `2644dc115ed03086a5a1d60b5e6418989350ebaf08942e8c07d81a5bdda813fb` para el ZIP exterior. Los índices contienen 63 y 201 nombres únicos respectivamente. La sonda volvió a calcular los hashes de los 31 archivos fijados, contrastó los bytes con el miembro esperado, y buscó posibles nombres alternativos de las 17 ausencias en ambos índices. Obtuvo 13 archivos de bytes idénticos, 1 lanzador reconstruible y 17 rutas de fuente ausentes. No apareció el mismo nombre base de estas últimas en otro directorio de los dos índices consultados.

Del cotejo de las líneas del lanzador, conservando terminadores, deduje independientemente las sustituciones de las líneas 9, 10, 11, 12 y 259. Coinciden con `@@CORE_SHA@@`, `@@NATIVE_SHA@@`, `@@PY_SHA@@`, `@@PY_BYTES@@` y `@@RECIPE_SHA@@`. No hubo otras diferencias. El pin del núcleo corresponde al núcleo incluido. La comparación del lanzador no constituye una comprobación independiente de dependencias externas referenciadas por esos valores. Los fuentes C# ausentes pueden tener contrapartida compilada. El resultado identifica miembros y conserva el límite de edición. Un archivo de operador presente en el ZIP no otorga por sí solo autorización de uso de su procedimiento.

## Tres precisiones solicitadas a la autoría

1. `InventoryPanel / create-device` indicaba que el alta se produce en el rack activo. Según `development/frontend/src/InventoryPanel.jsx:174`, al abrir se propone el activo, el primero disponible o la selección vacía. `development/frontend/src/InventoryCatalogFields.jsx:20` expone el destino editable. La propuesta inicial y el destino confirmado deben poder distinguirse.
2. `InventoryPanel / prepare-connection-pairs` y el primer paso de `tech-batches` describían tres selecciones por lado. En `development/frontend/src/ConnectionBatchFields.jsx:10–11` se eligen el **grupo/tipo**, cuya opción identifica al equipo, y el **puerto** del grupo. Al cambiar de grupo queda vacío ese puerto y se retira el acuse de reservados.
3. `installed.export.result` presentaba `export_complete` y `export_cancelled` como los dos resultados posibles «según su recibo». `tools/windows/server-install/Export-RackClickServerBackup.ps1:32,44,75–80` devuelve asimismo fallos y al cancelar sale antes de escribir el recibo administrativo. Mostrar el canal del resultado, los casos de cancelación/fallo y la comprobación específica para éxito.

**Estado a la emisión de esta ronda.** Las tres precisiones se comunicaron al coordinador para corrección y relectura. Continúan pendientes la revisión del catálogo de resultados operativos y el contraste de que las fichas, idiomas e ilustraciones resultantes llegan al HTML entregado. No ejecuté operadores, aplicación, servicios ni PostgreSQL. Este dictamen no acredita la aceptación personal ni modifica la métrica del proyecto.
