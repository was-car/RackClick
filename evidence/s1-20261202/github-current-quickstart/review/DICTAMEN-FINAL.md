# Dictamen independiente · fuentes51, Demo50 y guía ilustrada · 02.12.2026

**Favorable técnico para la selección revisada y el recorrido local de demostración, condicionado al cierre del segundo escaneo staged y al sello final del coordinador.** No afirma que se haya hecho commit/push, instalación nativa, adopción productiva ni QA final de Wascar. El revisor es distinto de los autores; no editó producto, clon de publicación, D/VM, laboratorio55018 o fuentes del expediente P05 ya sellado.

## Archivos y símbolos contrastados

- `tools/start_demo50.py`: `_plain`, `_relative`, `pinned_build_inputs`, `source_inputs`, `environment`, `require_platform`, `validate_origin`, `preview_ports`, `validate_build`, `apply_demo50`, `_start_build`. Pruebas `test_source_demo50.py`; helpers existentes `pg_support.py`/`MatrixLab`, sólo por lectura.
- README EN/DE/ES, PRIMEROS/FIRST/ERSTE y wrappers INSTALACION-DESDE-GITHUB/GETTING-STARTED EN/DE; `tools/docs/capture_quickstart51.mjs` y las 18 PNG finales.
- `PUBLICATION-TRANSFORMS.json`, `BASELINE-SOURCES.json`, recibos BUILD/SMOKE/FRONTEND/SERVIDOR/IDENTIDAD-FUENTES/DEMO-PRESERVACION/CAPTURAS y cuatro excepciones estáticas I04/I05. Contextos de escaneo en OperationDialog/ServerApp, fixture A01 y plan I0205.

## Hallazgos y resolución

**SOURCE01 · P2 · cerrado.** El manifiesto inicial podía omitir un pin y aceptar una fuente editada o nueva al reutilizar un build. Dos negativos propios fallaron sobre la referencia `fb2771fe92b7861dbec578b6fd99179b68942b537a871d1e5ff54ea0a0615e9a`; ambos pasan sobre el lanzador final `5d0d4990dc422ad70a25ea59c32da340094c4f65e9649f34d9100c3e1b7b1879`. El autor exige el conjunto completo compartido entre build/reutilización e incluye los ExpectedHash XML cerrados. El coordinador reprodujo además la dependencia de empaquetado omitida; no se atribuye ese build al revisor.

**PORT01 · P2 de guardia de laboratorio · cerrado.** La comprobación de origen era posterior al punto que iniciaba el hijo HTTP. Un foco propio simulado demuestra que55018 alcanzaba ese punto antes y no lo alcanza con `preview_ports` corregido. No se inició un listener real. El primer intento del foco ya había visto código corregido; su log se sobrescribió por un error de nombres sólo diferenciados en mayúsculas. No se reconstruye ni cuenta como rojo. Se conservan el rojo válido y el verde definitivo, con hashes en FOCOS-PUROS.

Sin nuevos bloqueantes técnicos en el alcance revisado. Los 91 avisos staged tienen clasificación documentada en ESCANEO-SELECCION; los 2.490 históricos siguen siendo antecedente separado, no un supuesto historial limpio.

## Verificación realizada

**Ejecutado por el revisor:** tres negativos puros Python3.12 con objetos simulados/Temp, contraste de hashes y lectura de índices Git; validación de sólo lectura del build final existente mediante `validate_build`, sin lanzar build ni servidor. Verificados79archivos de aplicación y1.428entradas de fuente; manifiesto `658e15edd1010e97d64ddf402dfb1b2b10d232020f6f7bf9fbfcec1647d9f5bc`. Sus79salidas coinciden con el build del smoke independiente. Las543fuentes del producto coinciden exactamente entre P, R, BASELINE e IDENTIDAD-FUENTES; no se afirma reproducción binaria de una candidata anterior.

Las seis transformaciones CSPRNG anteriores conservan su comportamiento. Cinco archivos son byteidénticos al commit previo; RecoveryChallengeTests cambia sólo terminadores de línea, con texto idéntico. Las63entradas de inventario de ejemplo contrastadas (62Demo50 y original) permanecen byteidénticas a R. No se exportan cuentas, sesiones, factores, claves ni una base autenticada como ejemplo.

**Ejecutado por el coordinador, con recibos contrastados:** build Windows SDK10.0.401/Node24.21.0, herramientas previamente verificadas reutilizadas, sin repetir su descarga;25pruebas propias del lanzador,1.632Node y544CLR sin fallos ni omisiones; smoke sobre PostgreSQL17.11 nuevo, owner/runtime separados y `prepare-runtime51`, carga nativa atómica de50clientes con conteos esperados. Las313pruebas PG anteriores se reutilizan por identidad de fuentes, **no se declaran ejecutadas de nuevo aquí**.

El coordinador/capturador realizó seis recorridos reales en cada idioma, descargó y verificó el inventario, abrió y cerró una vista previa global sin aplicar reemplazo y contrastó inventario conservado. Este revisor leyó el recibo del navegador y **vio individualmente las18PNG finales**: interfaz legible, tres números/flechas por imagen, sin contraseñas/QR/material MFA. Las18huellas/tamaños coinciden con CAPTURAS y las nueve guías enlazan exactamente esas18imágenes. Las tres anclas de cable son SVG decorativo sin hit-test; se verificaron visualmente, no como botón pulsable. El verificador de metadatos inicialmente exigió hit-test a todo; se corrigió sólo esa expectativa de fixture.

Las63PNG históricas adicionales tienen revisión visual separada del autor documental, recibo IMAGENES-HISTORICAS SHA256 `d59d85f73d1a3d5c1a611a8bbfab7b22bd51e48e09c781e22d14fad7bb63c987`; este revisor no atribuye esa revisión de63 a su propia ejecución.

## Límites conservados

La demostración usa HTTP loopback, credenciales nuevas privadas y MFA explícitamente desactivado; cada inicio crea otra base. No descubre ni modifica instalaciones previas, no usa D ni55018, no es servicio Windows/HTTPS/MFA nativo. El POST de carga no se reintenta automáticamente ante resultado incierto. El inventario debe exportarse antes de cerrar para reutilizar cambios.

Las guías separan fuentes51 del Windows Online20 histórico/esquema48; no anuncian un instalador nativo actualizado. Los catálogos estáticos I04/I05 no contienen sus laboratorios ni resultados de Wascar. El revisor no ejecutó .NET/Node/PG, navegador, VM, SID efectivo del servicio ni ensayo de instalación; contrastó los recibos de quienes sí ejecutaron cada bloque.

No se cambia visibilidad del repositorio ni se acredita avance de producto por publicar fuentes/manuales. El segundo escaneo y el manifiesto final siguen siendo compuertas del coordinador antes de su commit/push.
