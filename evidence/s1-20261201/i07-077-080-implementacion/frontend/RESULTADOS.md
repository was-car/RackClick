# I07 · GUI y adaptación · entrega para integración

01.12.2026. **Implementación en R; pendiente de build integrado, Edge real y revisión independiente.** No se ha tocado D, VM, QA, backend, esquemas, API compartida, dependencias, ledger o publicación. Sin commits.

## Cambios

- Componente `InventoryInternalTopology`: panel secundario plegado inicialmente, elección de aparato y terminal; configuración de pasos separada de Click-Click. Campos controlados en el `OperationDialog` existente. Guardar usa el coordinador, revisión y journal actuales; no hay POST paralelo.
- Editor de nodos con UUID persistentes, etiquetas literales y selección por grupos/puertos reales. Datos genéricos manuales requieren declaración pasiva. Catálogo es una intención resuelta en servidor. Retirar nodos/limpiar requiere confirmación; conserva cables externos.
- AC exige terminales power con rol de entrada/salida; alternativas desconocidas. La vista no presenta continuidad entre entradas, una fuente activa o energización comprobada.
- Lectura de trazado con revisión/ETag, ámbito, actor y cancelación. Contrasta los saltos con UUID actuales de cables, nodos y terminales, dirección AC y rutas jerárquicas. Resultados viejos no se muestran como actuales. Traducciones EN/DE/ES; JSX conserva escape React.
- InventoryPanel: **dos líneas añadidas**, import y render antes de ReadViews. CSS propio añadido al final; bytes del CSS anterior preservados como prefijo. Sin rediseñar rack, inspector o gestos.

## Pruebas ejecutadas

Node24.21.0 fijado, Windows. No instalación de paquetes.

1. `node --test development/frontend/tests/inventory-internal-topology.test.mjs`: **rojo9/9** observado antes del helper, fallos de aserción por funcionalidad ausente. Se conserva `RED-unit.txt`; no son errores de importación sin manejar.
2. Primer verde:9/9. Después se añadieron cobertura de traducciones y AC de alternativas; estos dos casos no tuvieron rojo y no se presentan como tales.
3. Último foco: nuevo12 + ReadViews5 + modelo12 = **29/29 PASS**, cero omitidas. Salida `GREEN-focused-final.txt`; los verdes anteriores se conservan. Detecta pertenencia, terminal duplicado bilateral, versión/campos extra, matriz óptica rechazada, retirada sin confirmar, hardware genérico falso, AC mal tipado/rol, shortcut inlet-inlet y servicio activo afirmado, IDs/rutas/revisión incorrectos, cambio de actor y cancelación.
4. Transformación esbuild de `InventoryInternalTopology.jsx` e `InventoryPanel.jsx`: sintaxis OK. `node --check` del runner Edge: salida0. Son comprobaciones de sintaxis, **no ejecución de GUI**.

Corrección propia antes de entrega: una traducción por segmentos podía convertir nombres de grupo/etiqueta literales como `front` o `data` en palabras de UI. El negativo de etiquetas falló antes de corregir:11PASS/1FAIL (`RED-literal-labels.txt`). Ahora sólo se traduce la cara y el rol conocidos; los datos del usuario se conservan literalmente. El foco final incluye esa prueba.

## Preparado, no ejecutado

`browser-i07-internal-topology.mjs` usa el harness Edge/HTTP existente y exige fixture sintético explícito. Crearía dos mapas por GUI, leería datos/AC, comprobaría la confirmación de retirada, otra cuenta sólo lectura, otra sesión autorizada y recarga. Ver requisitos en `QA-PROPUESTA.md`. No se ha usado este runner aún; no acredita persistencia/Edge/Windows/QA.

No repetí las104suites unitarias frontend ni el build completo: coordinación del root para una regresión integrada sobre la candidata51, evitando duplicación mientras DB/backend siguen en trabajo. Tampoco se verificaron aún idioma en navegador, pantalla estrecha ni Click-Click sobre binarios nuevos. El código aprobado anterior no se considera sustituido por esta evidencia local.

## Archivos

Siete archivos de producto/pruebas enumerados con hash en `HASHES.json`. Integración delimitada en `DIFF-INTEGRACION.diff`; nuevos archivos se conservan completos en R. Investigación y recorridos QA en archivos adjuntos.

I07 tiene peso0 y esta entrega no acredita criterios: índice43,50/100 sin cambio; sin porcentaje global nuevo.
