# Revisión independiente de los avisos del escaneo R3

02.12.2026 · Clon de publicación en `C:/RackClick_SVR/.local/github-update-20261202/repository`. Revisé el informe sanitizado autorizado del escaneo del índice Git y los blobs correspondientes. El escáner registró **12 avisos reales** de la regla `generic-api-key`. Los 12 corresponden a las apariciones documentales de los mismos dos nombres estáticos de controles del exportador CSV que se identificaron en manual02. Clasificación de este conjunto: **12 identificadores de formulario sin secreto, cero ambiguos**.

| Archivo del índice de publicación | Avisos y localización | Correspondencia |
|---|---|---|
| `docs/manual/reference/COVERAGE-TOTAL.json` | 4, líneas 7770, 7778, 7786 y 7818 | Tres vinculaciones del selector de alcance y una del control de confirmación. |
| `docs/manual/reference/inventory-contracts.json` | 2, líneas 11363 y 11449 | Una definición de campo por control en la ficha `InventoryRc9CsvExport`. |
| `docs/manual/reference/index.html` | 6, línea 2 | El JSON incrustado contiene las cuatro vinculaciones y las dos definiciones. Coinciden cuatro apariciones del nombre de alcance y dos del nombre de confirmación. |

El informe sólo registra la línea de las seis coincidencias en HTML. La correspondencia se comprobó para el conjunto y su multiplicidad. El informe no permite asignar una columna a cada alerta individual.

## Evidencia propia

Usé Python 3.12 en modo `-B` y `git show :<ruta>` para leer los blobs del índice sin imprimir las cadenas señaladas. Verifiqué el modo `staged`, las 12 entradas, la misma regla y el contexto de la propiedad documental `key`. Los tres blobs coinciden byte a byte con los archivos de trabajo revisados.

Contrasté las huellas SHA-256 de los dos identificadores con la clasificación histórica de `evidence/s1-20261202/manual-total/review/SCAN.md`. El selector procede de `development/frontend/src/InventoryRc9CsvExport.jsx:85`, y la casilla de confirmación de la línea 89 del mismo archivo. Las referencias AST conducen a un selector con dos opciones y a un único `input`, respectivamente. La ficha y las vinculaciones del HTML proceden de esos campos. No se reprodujeron sus valores ni se consultaron credenciales, transcripciones u otros informes privados.

| Objeto contrastado | SHA-256 |
|---|---|
| Informe sanitizado del escaneo revisado | `124e8e3aea64d717335d12cbef3876b903d79e5138bb3386e0af0bf466493412` |
| Fuente JSX de los controles | `e7a8ebca773440468495cbe1d875ce0a7b8f5812377be1a7325198c7e71778a0` |
| Cobertura del índice | `02685341ed5dec240dc8b848097f03b0026e8f950753b4e229d4bd79b32a3bf9` |
| Fichas de inventario del índice | `1101d0bc660523d9dad933277786ca0783fd38c53a8a0f1cdc4f584347d8d73c` |
| HTML de referencia del índice | `97f94ca171b8f7320bfbf36a2d6e6839b210508386eba065a00af6e40f3217be` |

## Comprobación separada del ZIP03

El informe del escáner no acredita un recorrido de los miembros del ZIP. Abrí el paquete en memoria y comparé su huella con la del blob del índice. Obtuve **8.528.640 bytes, 54 miembros únicos** y SHA-256 `279f8c123ca63fee8fea9d71ea4cd832534afe763ea8e3ba231a97d18b5d7592`. Verifiqué las longitudes y las huellas de los 53 miembros declarados en su manifiesto. El miembro restante es el propio manifiesto, con SHA-256 `6d599ec42b9a7fbbc5a2ba3b313599ccbeae132fb4338c00f34e932b7ac96f2d`. Los dos HTML corresponden a las huellas del dictamen R3.

Mi intervención clasifica únicamente estos 12 avisos y verifica la integridad del paquete. No ejecuté el escáner, Edge ni el producto. El escaneo y el ensayo de navegador del coordinador son ejecuciones separadas. No apliqué supresiones ni alteré reglas, exclusiones o contenidos para silenciar avisos. El historial Git y los archivos ajenos al conjunto revisado quedan fuera del dictamen.
