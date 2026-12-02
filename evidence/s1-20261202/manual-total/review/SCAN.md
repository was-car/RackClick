# Revisión independiente de los doce avisos del escáner

02.12.2026 · Revisor `/root/p05_global_review`. Alcance cerrado: reporte **sanitizado** de staged comunicado por el coordinador, doce avisos `generic-api-key` con contexto de propiedad `key`. No se abrió Match/Secret, credenciales u otros informes privados. No se modificaron reglas, exclusiones, contenido o índice Git para silenciar avisos.

## Clasificación

**12/12 `nonsecret_form_control_identifier`;0 ambiguos en este conjunto. El escáner produjo12 avisos, no0.** Son copias de dos nombres estáticos de controles del exportador CSV RC9, no tokens/API keys, secretos generados, UUID de una instalación o valores de cuentas.

| Ubicación de los avisos | Cantidad | Procedencia comprobada |
|---|---:|---|
| `COVERAGE-TOTAL.json:7770,7778,7786` |3|Una clave documental de campo enlaza el select de alcance CSV y sus dos opciones.|
| `COVERAGE-TOTAL.json:7818` |1|Clave documental del checkbox de confirmación de alcance.|
| `inventory-contracts.json:10485` |1|Mismo nombre de campo de alcance, en la ficha InventoryRc9CsvExport.|
| `inventory-contracts.json:10571` |1|Mismo nombre del checkbox, en esa ficha.|
| `index.html:2`, payload JSON incrustado |6|Dos entradas de contrato y las cuatro referencias de cobertura anteriores, idénticas a los JSON revisados.|

Las dos cadenas son identificadores ASCII de14 y15 caracteres. Se correlacionaron sin reproducir sus valores mediante SHA256:

- Campo de alcance CSV: `24ee9874ad8d53de33477d3a7da23bfa0838b83b2bfc88270d7885736018d8e1`.
- Campo de confirmación: `976c1460e667e54b8974a6594857fd4843ab4b8b9564ebbf1337c29bed69f21e`.

No se confunden con los IDs AST: los valores señalados son los nombres de los controles; los sourceSites distintos que los documentan se enumeran abajo.

## Procedencia UI y cadena de identidad

1. `development/frontend/src/InventoryRc9CsvExport.jsx:85:28` es un `select` con evento `onChange`; su atributo estático `name` coincide exactamente con la primera cadena. `:85:174` y `:85:242` son las dos `option` hijas del mismo selector. El campo decide el alcance del CSV, no transporta credenciales.
2. `InventoryRc9CsvExport.jsx:89:208` es un `input` checkbox con evento `onChange`; su atributo estático `name` coincide exactamente con la segunda cadena. Es acuse local de alcance antes de enviar, no factor de autenticación ni secreto.
3. Las cuatro referencias aparecen en el AST fijado; el módulo actual y su pin AST tienen SHA256 `e7a8ebca773440468495cbe1d875ce0a7b8f5812377be1a7325198c7e71778a0`.
4. El mismo hash figura en `evidence/s1-20261202/github-current-quickstart/IDENTIDAD-FUENTES.json`, que registra543 fuentes y su correspondencia con la candidata revisada. Se contrastó la entrada de este módulo; no se afirma haber repetido aquí una auditoría de las543 fuentes. La huella del recibo reutilizado es `4ee6fc78034f811b642e41c3fab36ac379800570871e92417c6654556ed8ed78`.
5. Se parseó el payload real del HTML: contiene exactamente seis propiedades con esas dos cadenas —dos en `contracts[53].fields`, cuatro en `coverage.bindings`—. El objeto `payload.coverage` es igual al JSON de cobertura revisado. Además se compararon los87 contratos completos contra sus tres JSON de entrada, retirando únicamente `group` y los IDs de navegación que añade el builder:87/87 idénticos. No se tomaron expresiones de un HTML diferente o de un resumen manual.
6. Se leyeron los blobs staged con `git show :<path>` desde Python, sin imprimirlos. Sus hashes coinciden con los archivos revisados y con el dictamen previo:

| Archivo staged y revisado | SHA256 |
|---|---|
| `docs/manual/reference/COVERAGE-TOTAL.json` | `f27fa64e22a0e2bc3955b3fafefa5f3db932c537f962a1c75529a92982dc49c6` |
| `docs/manual/reference/inventory-contracts.json` | `525ece6b456940b4618da2920e4881415f8b6d5f88c43da0866fc667ac028af0` |
| `docs/manual/reference/index.html` | `9c32e76269e06722a907d0a0e4b29994280a74cf03f73ba33ccde35f97568104` |

## Ejecución y límites

Ejecutado por el revisor: lectura del reporte sanitizado autorizado; parseo JSON de las seis líneas de archivos JSON; cruce AST/source; verificación de recibo público; parseo del JSON incrustado y comparación de sus seis apariciones; SHA256 de archivos/blobs staged. Sin ejecutar escáner de nuevo, producto, build, DB, servicios, VM, credenciales o código de exportación. El escaneo oficial y los ensayos finales de navegador/ZIP son ejecuciones del coordinador, no del revisor.

El reporte sanitizado sitúa los seis avisos HTML en la misma línea y no conserva columnas/Match. Por eso se documenta la correspondencia del conjunto de seis apariciones en esa línea, sin inventar una asignación individual por columna o una inspección del raw eliminado. Sus identidades y multiplicidades coinciden con las seis apariciones explicadas de los JSON de entrada.

Esta clasificación permite conciliar **estos doce avisos concretos** como metadatos de formulario sin secretos. No declara limpio el historial, el resto del repositorio o cualquier fichero no examinado; no implica0 hallazgos del escáner. No hubo supresión ni renombrado para evitar la regla. La publicación y su comprobación remota siguen a cargo del coordinador.
