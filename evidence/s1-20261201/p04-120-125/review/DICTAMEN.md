# Revisión independiente P04 · pasos 120–125

01.12.2026. Revisor: agente `p04_gap_map`, distinto de quienes implementaron el producto y los tres archivos de pruebas. **Dictamen favorable para el cierre técnico de los seis checkpoints**, con el contrato compuesto de inventario actual y procedencia exacta descrito abajo. No es aceptación final de Wascar ni autorización de instalación/adopción.

## Qué revisé y ejecuté

Inspeccioné el contrato S-31/S-32/S-35, los seis checkpoints congelados y su criterio de cierre; P01/P03 existentes; código de importación, exportación y edición de properties; diff, comparador, fixtures, resultados y procedimiento final. Participé en la revisión del diseño antes de implementar, sin escribir producto ni los tests revisados. Mi único código de ensayo es una consola privada que invoca el comparador entregado.

- Verifiqué personalmente los **79 hashes** de la candidata completa51-P04-01. Manifiesto `5a88ef6ecec8692d97177e0c271291bd2a98165aa8b50243a16bbb61bf1ff82f`; DLL servidor `9df91cb5b4bc7273046604cb53b199468565324cfe61cf62d530b19057c3d7cd`.
- Contrasté el delta reconstruyendo en memoria el original anterior: SHA256 `7726941090d2c0d67fc18b65abf79f70c558a14ca6b11d263712eb1ea5173254`, igual al baseline. El producto final sólo cambia `InventoryImportSource.cs`, SHA256 `04440340696748a563002a431e8eca606fb06f960a3058a75733573b9475060f`. No afirmo equivalencia ni compilación del árbol ROOT completo.
- Ejecuté personalmente **27/27 pruebas puras**, cero fallos/omitidas, con `dotnet vstest` sobre la DLLtest final `f5864ac00693531d201a8d6d821b4d3584afe3e939308041938714aad0ed1576`. Filtro: `InventoryRoundTripMetadataTests`, métodos `IndependentComparer`, `OriginalCompanionVerifier` y `TwoProvenances`. Son16 de metadata y11 de comparador/protocolo; constituyen una repetición independiente del subconjunto de las48, no27 pruebas nuevas adicionales.
- Compilé una consola privada net10.0 y ejecuté **13 controles propios del oráculo** contra esa misma DLLtest. Comprueban remapeo tipado válido; UUID desconocido literal; null frente a ausencia; orden de array; FK, nombre y campo adicional; fecha UTC variable del backup frente a fecha inválida; companion válido, plan incorrecto, mapa alterado y vínculo plan/etapa incoherente.13/13PASS, salida0. No son13 pruebas nuevas de producto.
- Medí hashes antes y después de mis ejecuciones: binarios y cuatro fuentes revisadas permanecieron iguales. No abrí DB, listener, VM, D ni el laboratorio manual.

Mis resultados, TRX, consola y binlogs quedan privados en `.local/p04-120125-20261201/review/`. SHA256 de stdout final27: `768564a49696ba7281f6f0045a0a58b8bcdb6b6fcbc30bfed5aecded8a62b86e`; stdout13: `08e0cf95dd668474dbcf3a7294666f29fa640cb6ea0eac454fe084e27ee9a0a5`. La consola propia tiene SHA256 de fuente `9b862c443d841b1a2d7bab93aff5a1059eaaa6622a0244279283ddded40e4bd0`.

**Ejecuciones del coordinador, contrastadas pero no ejecutadas por mí:** [48/48 nuevas](../QUALITY-FOCAL.json),21HTTP/PostgreSQL y27puras; [118/118 de regresión](../REGRESION.json), sin fallos/omitidas; [build de pruebas](../QUALITY-BUILD.json), cero errores/advertencias. Ambos resultados finales fijan la misma DLLtest, DLL producto y candidata, con inputs conservados y clúster propio detenido. La matriz HTTP usa bases distintas dentro de un clúster nuevo, WebApplicationFactory y cuentaSQL restringida; no son dos hosts.

## Producto y comparador

No quedan hallazgos bloqueantes en el delta revisado. Antes de reemplazar un `rc9OriginalId` aportado por el origen, se clona todo el objeto de desconocidos. Esto conserva también un `rc9PreservedSourceFields` anterior dentro de una copia finita, los null explícitos y las estructuras anidadas. El límite8KiB se comprueba después de añadir procedencia; no se trunca ni modifica el origen. `rackclickLocation` local se conserva como dato, mientras el mapeo explícito decide la jerarquía.

La edición existente mezcla properties recursivamente y conserva hermanos no mencionados. La topología tipada conserva su comando/validación propios. El cambio no altera SQL, dependencias, autorización, frontend o instaladores. [Diff](../DIFF-PRODUCTO.diff) y [cuatro fuentes con sus hashes ROOT/R](../FUENTES.json).

El comparador, SHA256 `b2e4d461e28e5bba3bb99c699e065e54f28e70fdd65a6d21c8dbad7a1252929c`, no usa el convertidor productivo. Remapea únicamente identidades y relaciones tipadas mediante el mapa persistido. Compara los demás campos completos; no transforma UUID arbitrarios, elimina desconocidos ni ordena arrays de extensiones. Sólo ordena las colecciones de filas y admite las diferencias documentadas de destino/revisión/fecha de generación. La fecha de cable sigue comparándose. Su helper de companions es un oráculo sobre recibos conocidos del ensayo; no es un parser de seguridad, firma o autenticación autónoma de archivos externos.

## Metadatos globales y alcance del cierre

Rechacé el diseño preliminar de copiar el root RC9 a cada rack: `rackclickClientMeta`, ubicaciones e historial pueden contener información de otros clientes. La solución final mantiene ese contexto exclusivamente archivado y protegido por el actor propietario y capacidades globales vigentes.

P-04.04 no exige un único archivo. Se acepta el protocolo **JSON actual + todos los originales pertinentes**, con hashes, etapas, planes y mapas explícitos. El ensayo transfiere ambos contenidos a otra base, importa el actual una vez y sólo hace staging del original; verifica su descarga byte a byte sin duplicar clientes. Los negativos detectan companion ausente, alterado, intercambiado y ausencia de uno entre dos orígenes. Cada ciclo RC9 real tiene un origen; el caso de varias procedencias es un control puro, no un traslado multiorigen HTTP adicional.

El JSON actual solo no conserva el root global; el original tampoco incorpora ediciones posteriores. No se promete asociación SQL automática, cápsula única, catálogo global de originales ni reconstrucción de JSON RC9 actual. El panel sólo descarga la referencia actualmente mostrada: conservar previamente los originales/referencias; para recuperar una etapa histórica se necesita su UUID y su actor autorizado, o la copia exacta guardada. Si falta un original pertinente, no se acredita contexto completo. Esto está explícito en el [procedimiento](../../../../docs/P04-ROUNDTRIP-JSON-120-125.md).

## Disposición de los seis checkpoints

| Paso | Disposición técnica y evidencia |
|---|---|
|120 · P-04.01|Conforme: matriz de formatos/versiones, scopes, límites y separación entre informes, inventario y originales.|
|121 · P-04.02|Conforme: homónimos, grupos distintos con gn repetido, IDs legacy, null/extensiones anidadas y metadata global están representados.|
|122 · P-04.03|Conforme: seis perfiles nativos y nueve combinaciones RC9/alcance viajan por HTTP a otra base; dos restores globales conservan UUID/nombres/revisiones. Comparación completa con diferencias permitidas explícitas.|
|123 · P-04.04|Conforme bajo el protocolo compuesto: procedencia global exacta archivada y transportada, sin fuga a inventario restringido. Alias e hint locales conservados; no se afirma un backup actual único de todo el contexto.|
|124 · P-04.05|Conforme: edición y nueva export/import conservan desconocidos; límite final y fallo de auditoría no dejan cambios parciales. Oráculo revisado y ejecutado independientemente.|
|125 · P-04.06|Conforme técnicamente: resultados finales, intentos fallidos, fuentes, candidata, procedimiento y esta revisión separan ejecución, reutilización y aceptación pendiente. La conciliación administrativa corresponde al coordinador.|

## Intentos y límites conservados

Mi primera ejecución sobre la DLLtest anterior dio25/26: detecté el fixture que suponía duplicado un texto situado enteramente dentro de la clave de backup sustituida. El producto lo conservaba una vez y era correcto admitirlo. Se corrigió el fixture y añadió un positivo; no se endureció el producto para rechazarlo. El [rojo corregido](../RED-METADATA-CORREGIDO.json) registra16casos/6PASS10FAIL sobre el producto anterior; no lo ejecuté personalmente. Los otros errores de fixture/build y el44/47 inicial permanecen atribuidos en [RESULTADOS](../RESULTADOS.md); no cuentan como defectos de producto corregidos.

No ejecuté PG/HTTP, browser, instalación, servicio, TLS/MFA nativo, DPAPI, Windowsreboot ni aceptación visual. No modifiqué producto/tests, ledger, QA de Wascar, D o VM. El paso90 aplazado, la integración/adopción de candidata instalada y el futuro traslado P06 conservan su propio estado. El dictamen no aumenta por sí solo la métrica ni publica/despliega nada.
