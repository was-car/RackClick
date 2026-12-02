# Referencia detallada de RackClick · EN / DE / ES

Abre [index.html](index.html). No requiere servidor, una cuenta, PowerShell ni Internet para leerla. Los enlaces a fuentes de GitHub sí necesitan conexión. Complementa los recorridos y las capturas del [manual principal](../index.html).

La referencia se organiza por **pantalla y significado del control**, con ubicación, permisos, campos, valores, acciones, resultado, errores y cancelación. Los diagramas enlazables son mapas documentales derivados del código; **no son capturas de una instalación ni ejecutan operaciones**. Las capturas reales siguen en el manual principal con su procedencia y sus límites.

## Qué se contrasta

- Aplicación de fuentes **51**, fijada a los hashes de `surface.json`, desde `ServerApp.jsx`, incluyendo la adaptación RC9 realmente importada.
- Instalación **Windows Online 20 / esquema 48**, separada de las fuentes actuales. Un operador interno o una función histórica no se presenta como botón disponible del instalador publicado.
- Plantillas de controles repetidos, opciones, estados, campos generados por descriptores, y variantes de montaje. El mismo botón en 50 clientes no cuenta como 50 funciones diferentes.
- Vocabulario EN/DE/ES y condiciones de código. Un texto heredado no demuestra que esa función esté expuesta en la aplicación.

`COVERAGE-TOTAL.json` permite contrastar los vínculos. **No se deduce cobertura total del número de fichas o de pruebas en verde.** Mientras no terminen la revisión semántica y las clasificaciones pendientes, `totalCoverageClaimed` permanece en `false`. Tampoco es una afirmación de ejecución de todos los casos, de adopción por Wascar ni de compatibilidad de las funciones51 con el instalador48.

## Reproducir la referencia

Sólo para quien mantenga la documentación, desde la raíz del repositorio:

```powershell
python -B tools/docs/extract_windows_manual.py --check
python -B tools/docs/build_total_reference.py --check
```

El inventario AST utiliza **TypeScript 6.0.3** como herramienta externa de análisis, fijada por SHA256 en `analysis-tool.json`. No se añade al producto ni se instala automáticamente. Proporciona la ruta de una copia de ese parser:

```powershell
node tools/docs/extract_manual_surface.cjs --root . --parser 'RUTA-A-typescript.js' --check
```

Cambiar fuentes invalida la fotografía: primero se regenera y revisa el inventario; después se concilian las fichas. Un campo nuevo o un botón no puede aceptarse sólo por enlazar el archivo entero a un capítulo.

## English

Open `index.html` locally. This is a read-only reference, complementing the main illustrated workflows. It describes source51 and Windows Online20/schema48 separately. Diagrams are source-derived documentation maps, not installed-product screenshots. `COVERAGE-TOTAL.json` exposes source pins, bindings and unresolved items. Counts do not establish completeness, execution coverage or user acceptance. `totalCoverageClaimed` remains false while semantic review and classifications are unfinished. The external pinned parser is needed only to regenerate the inventory, not to read the manual.

## Deutsch

`index.html` lokal öffnen. Diese reine Lesereferenz ergänzt die bebilderten Abläufe. Quellen51 und Windows Online20/Schema48 werden getrennt beschrieben. Diagramme sind quellbasierte Dokumentationskarten, keine Bildschirmfotos eines installierten Produkts. `COVERAGE-TOTAL.json` enthält Quellprüfsummen, Verknüpfungen und offene Punkte. Zählungen belegen weder Vollständigkeit noch Ausführung oder Benutzerannahme. `totalCoverageClaimed` bleibt während offener semantischer Prüfung/Klassifikation false. Der extern bereitgestellte Parser wird nur zur Neuerzeugung benötigt, nicht zum Lesen.
