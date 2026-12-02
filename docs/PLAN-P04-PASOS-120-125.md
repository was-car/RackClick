# P04 · ida/vuelta JSON y extensiones · pasos 120–125

01.12.2026. Ejecución solicitada por Wascar. Se conserva D, todas las VM y el laboratorio manual P01/Demo50. Se trabaja en el worktree completo existente y copias privadas, sin commits, publicación, instalación, cambios de dependencias ni migraciones.

## Alcance y decisiones

Demostrar la exportación actual → otra base PostgreSQL nueva → importación → exportación. Reutilizar P01 (staging, original exacto, mapeo, commit), P02 (inspección) y P03 (cliente/rack/backup). No reconstruirlos ni contar sus pruebas antiguas como ejecuciones nuevas. CSV/XLS/HTML/SVG son informes, no copias restaurables.

La importación normal crea clientes y UUID nuevos por plan. El comparador seguirá el identityMap persistido sólo para identidades y relaciones tipadas, incluidos nodos de topología. Comparará todos los campos y extensiones; las cadenas UUID desconocidas siguen siendo literales. No eliminar genéricamente id/fechas/números ni ordenar arrays de extensiones. Diferencias permitidas: nombres destino explícitos, nuevas revisiones y fecha del archivo de backup. La restauración global en una base vacía es otro recorrido y conserva UUID.

Los formatos RC9 son entradas de conversión a inventario nativo; no existe exportador actual que reconstruya su JSON original. El original exacto sigue disponible aparte. Los campos que sólo son metadatos se conservan como datos y no crean permisos, ubicaciones o conexiones por inferencia.

Huecos identificados antes de implementar: metadatos de la raíz de proyecto RC9 no llegan al inventario exportable; rackclickLocation se excluye; una extensión llamada rc9OriginalId se sobrescribe. Corrección focal: conservar rackclickLocation local; ante colisión del alias generado rc9OriginalId, guardar el objeto completo de campos desconocidos de origen en rc9PreservedSourceFields antes de asignar ese alias. Si el origen usa también esa clave, su valor se conserva dentro de la copia. Aplicar el límite de8KiB después de añadir toda la procedencia; no truncar. El original archivado nunca cambia.

**Decisión de ámbito tras revisar el diseño preliminar:** se descarta copiar la raíz global a cada rack. El HTML RC9 real contiene rackclickClientMeta/rackclickLocations/changeLog de varios clientes; esa copia revelaría datos de B a un lector de A. La conservación completa se demuestra con un protocolo compuesto: JSON actual nativo de inventario y todos los originales exactos de procedencia pertinentes (dos archivos en un fixture de origen único), con UUID de etapas y hashes explícitos. Todos se transfieren al laboratorio nuevo; el original se archiva allí mediante staging autorizado, sin un segundo commit de inventario. Los metadatos globales permanecen archivados bajo permisos globales, no aplicados ni mezclados con seguridad/configuración del destino. El JSON actual por sí solo no los transporta. No se inventa un formato de backup que diga lo contrario, ni se cierra P06 o una futura cápsula de traslado con esta prueba.

La mezcla recursiva de properties ya existe y debe reutilizarse: hermanos no mencionados quedan, array/escalar/null explícito reemplaza sólo esa clave. La topología tipada conserva su validación especial. No sustituirla por el operador SQL jsonb ||, cuya mezcla no es recursiva.

## Secuencia y responsabilidades

- 120: matriz de formatos/versiones, límites, capacidades y diferencias permitidas.
- 121: fixtures combinados con homónimos, grupos distintos con gn repetido, IDs legacy opacos, metadata global y extensiones anidadas.
- 122: prueba HTTP real en bases independientes para cliente/rack/backup v1/v2, comparación semántica y restauración global vacía.
- 123: negativos previos para los tres huecos de conservación; corrección mínima y pruebas sobre candidata completa.
- 124: editar conocidos conservando desconocidos; rechazos por tamaño y rollback sin cambios; negativos del comparador para demostrar sensibilidad.
- 125: revisión independiente de código, comparador y resultados; manual, evidencia, QA y ledger sólo al superar las comprobaciones. La aceptación final de Wascar queda separada.

Agente implementador de metadata: InventoryImportSource.cs y nueva clase pura de pruebas. Agente de pruebas: comparador independiente y nueva clase HTTP, sin modificar producto/helpers compartidos. Coordinador: baseline, build privado, ejecución, integración/documentación. Revisor distinto: dictamen propio, indicando lo ejecutado realmente.

## Investigación previa

Inspección de sólo lectura de p04_gap_map y contraste del coordinador: InventoryImportSource.cs, InventoryJson.cs, InventoryDataAdministrationArchive.cs y evidencia sellada P01/P02/P03. El trabajo anterior demuestra descarga/commit/recibos; no demuestra la matriz de ida/vuelta completa.

Fuentes primarias consultadas el01.12.2026: [JSON PostgreSQL17](https://www.postgresql.org/docs/17/functions-json.html), [JsonNode.DeepClone](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.nodes.jsonnode.deepclone?view=net-10.0), [JsonNode.DeepEquals](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.nodes.jsonnode.deepequals?view=net-10.0). Se reutilizan Npgsql y System.Text.Json fijados; sin código externo, dependencias o licencias nuevas. La igualdad JSON semántica no garantiza identidad física ni fidelidad de bytes; el archivo original sí tiene comprobación byte a byte independiente.

Baseline privado: .local/p04-120125-20261201/baseline.private.json. Candidata previa completa51-P03-02: manifiesto98622d91deb232255184b4b04c0f6c7561c119446bf283734c553628a08fd880,79 archivos verificados. Índice inicial de cierre restante2303/44≈52,34/100; no es un porcentaje global del producto. No se acredita avance por planificar.
