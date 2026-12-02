# Complemento independiente · integridad de bytes publicados · 02.12.2026

El dictamen público `85c7373a90df03454f5ecfc71beaa717013f12583294b5173db2feaa118c9db6` y su expediente sellado se conservan. Este complemento privado no los edita ni atribuye al revisor el commit/push del coordinador.

## Segundo escaneo y contraste adicional

El segundo escaneo staged tiene SHA256 `621b9864f361750aca9114f79164e53c41f287f32d88a9fae870b8c74118fe7f`: sus91avisos forman **exactamente el mismo multiconjunto** que los91ya revisados. Cambió sólo el orden. No hay un contexto nuevo ni una credencial literal confirmada en ellos. Se mantienen los2.490avisos históricos como antecedente no clasificado exhaustivamente; no se declara limpio el historial.

Durante el contraste complementario de PUBLIC-SELECTION, se detectó que12archivos del working tree diferían de sus bytes del índice por normalización de finales de línea. El manifiesto declara correctamente que sus bytes son los del índice; exigir igualdad con todo el working tree sería una expectativa errónea del verificador. Sin embargo, **cuatro de esos archivos sí tienen anchors independientes de bytes originales**, y por eso sus diferencias son un hallazgo real.

El coordinador comunica que el primer push, commit `5fbe389`, ya había terminado cuando recibió este hallazgo. Se propone un commit normal correctivo, sin reescribir historial ni tocar producto. No se afirma que la primera publicación hubiera pasado este contraste adicional.

## INDEX01 · P2 · pendiente de cierre correctivo

La política `-text` conservaba las543fuentes del producto, las guías nuevas, datos sintéticos y pruebas ancladas; omitía cuatro metadatos/HTML del nivel raíz. En un checkout Windows con autocrlf, Git normalizó sus CRLF a LF al incorporarlos al índice. El JSON/HTML sigue siendo legible, pero las huellas publicadas en transformaciones/revisión no corresponden a los bytes que descargaba un clon nuevo.

| Ruta | SHA256 original anclado | SHA256 del commit5fbe389 |
|---|---|---|
|GUIA-QA-I04.html|5a3b516b216c0bb8cba1e9951c9c8eff902efb380aff51c5682d32fc75d5ea8b|59e3733ebac66f2edc21e98399700dec0d317ceab9aa2aa59e6ca12b37b84843|
|GUIA-QA-I05.html|d683cb48256de9884625243b5ae7818e549b045f427ba92f084d598e49543ea4|d129e696469d2ecbdde77d8ba0a20eca501e8f140ae27c264d0d95b3f5237090|
|BASELINE-SOURCES.json|633505dd61f067fb21cdfa62d2527cbb36373cfa67877e999ed2a2c878d94e06|b8a4f6c90d4b7077c766214709d008386a69152c4521868f894ac16930364c62|
|PUBLICATION-TRANSFORMS.json|23b9bdd911d70724c0ee5b32c930d97f1a876f824afcc0bda380f119f03f8011|d521b0cd0a40fcafc757bd7169fbe12ec0d7dc8da494bb520c4f2445a0d78a5d|

No se ha demostrado una alteración funcional o pérdida de datos: el alcance es la integridad y reproducibilidad de las referencias publicadas. El producto543,18PNG actuales, cuentas/MFA, D/VM y el build no cambian por corregir esos cuatro archivos.

Los otros ocho archivos con normalización son `.githooks/pre-commit`, `.github/workflows/security.yml.example`, `.gitignore`, `.gitleaks.toml`, `.vscode/settings.json`, `AGENTS.md`, `CHANGELOG.md` y `NuGet.Config`. Su normalización LF puede conservarse donde sea intencional; no se reclama que todos deban ser binarios ni que esos ocho tengan el mismo defecto de anchor. El hook necesita finales adecuados de shell.

## Prueba propia y corrección propuesta

`probe_index_anchored_bytes.py`, SHA256 `7d2e0581d321118712cf084f0980c932b1b7396b37060e8d7b8188da61b60538`, lee los cuatro objetos de un commit o del índice, calcula SHA256 y exige el anchor independiente. Sobre `5fbe389`: **4/4FAIL**, código1, registro privado `INDEX-ANCHORS-RED.private.log` conservado. La prueba no cambia el working tree, índice, referencias Git ni producto.

La corrección del coordinador debe fijar `-text` explícito para esos cuatro archivos, incorporar sus bytes originales, regenerar PUBLIC-SELECTION/recibo correctivo y comprobar el índice y un checkout nuevo. No es necesario reconstruir la aplicación si no cambia ningún input de build. El expediente público original y los ZIP/commits históricos se conservan. El verde del mismo foco y el checkout real todavía se registrarán en una adenda de este complemento.

## Adenda · corrección incorporada al índice

El coordinador añade las cuatro reglas `-text` y vuelve a incorporar sus bytes con `git add --renormalize` limitado a `.gitattributes` y los cuatro archivos. El revisor ejecuta **el mismo foco propio sin cambiarlo**, esta vez sobre el índice corregido: **4/4PASS**, código0, registro `INDEX-ANCHORS-GREEN.private.log`. Queda cerrado el defecto de bytes en el índice; resta contrastar la extracción nueva y el manifiesto/commit correctivos antes del cierre de publicación.

El segundo escaneo anterior conserva exactamente los91contextos revisados (comparación por multiconjunto, sin diferencias, aunque cambie el orden), con el SHA256 ya indicado. Esta corrección no convierte ese resultado ni los2.490históricos en cero hallazgos.
