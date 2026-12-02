# Revisión independiente · demo51 y primeros pasos · 02.12.2026

Revisor distinto de autores del nuevo lanzador, documentación y capturas. No edita producto, clon de publicación, D/VM, laboratorio55018, commits ni push. La autorización/selección de publicación corresponde al coordinador. No se toca el expediente anterior P05 sellado.

**Estado: correcciones del lanzador verificadas por focos propios puros; pendiente de build/smoke/GUI y entrega final ilustrada. Todavía no es un dictamen de publicación.**

## Alcance leído

- `tools/start_demo50.py`: selección/validación de build y fuentes, whitelist de rutas, entorno del hijo, origen loopback, bootstrap y runtime de laboratorio, carga nativa Demo50 de un solo POST, recibo privado, salida y parada.
- `tools/tests/test_source_demo50.py`; helpers existentes `pg_support.py` y `MatrixLab` de `test_i03_group_role_matrix.py`, por lectura. No se ejecutan esos helpers contra DB por el revisor.
- README EN/DE/ES, las tres guías PRIMEROS/FIRST/ERSTE y wrappers INSTALACION-DESDE-GITHUB/GETTING-STARTED EN/DE. Separan expresamente fuentes51, preview HTTP/MFA desactivado y Online20/esquema48 histórico. Credenciales nuevas privadas; no contraseña compartida ni acceso a una instalación existente. Guardar inventario antes de cerrar, pues el siguiente arranque crea otra base.
- `capture_quickstart51.mjs` por lectura inicial: guardias loopback/disposable/output privado anteriores al driver,50clientes, proveedor MFA desactivado, anclas DOM reales y flechas SVG temporales. Las18imágenes finales todavía deben revisarse cuando existan.

No se han encontrado errores materiales en las nueve entradas documentales leídas. Sus enlaces a imágenes están pendientes del lote de capturas; no se dan por disponibles sólo porque el Markdown los nombre.

## Hallazgos concretos

### SOURCE01 · P2 · corregido en fuente

El lector inicial de `BUILD.json` comprobaba únicamente los `sourceFiles` declarados, sin exigir el inventario completo actual. Quitar el pin de una fuente y cambiarla, o añadir una fuente compilable después del build, permitía reutilizar una salida obsoleta. La propia fixture mínima del autor no probaba completitud.

El revisor ejecutó dos negativos puros, con controles de validez de fixture previos: **2/2fallan** con «RuntimeError not raised» sobre referencia `fb2771fe92b7861dbec578b6fd99179b68942b537a871d1e5ff54ea0a0615e9a`. Las mismas pruebas pasan **2/2** con el lanzador corregido `5d0d4990dc422ad70a25ea59c32da340094c4f65e9649f34d9100c3e1b7b1879`.

La corrección del autor comparte `source_inputs` entre build y reutilización, exige igualdad del mapa completo y resuelve/verifica las entradas XML ExpectedHash de los `.targets`. Esto incluye los archivos externos cerrados que hacen falta al snapshot. El coordinador había reproducido por separado `batch50_catalog_stale` por su omisión; ese descubrimiento/build no se atribuye al revisor.

Foco propio `probe_source_inventory.py`, SHA256 `73e8d26e74901f1a9bf9defec51c28f14a1590ec85409a4030ab69a0866f81c7`.

### PORT01 · P2 de guardia de laboratorio · corregido en fuente

El origen HTTP se validaba después de que `pg_support.Server` eligiese puerto y lanzase el hijo. La exclusión55018 podía llegar después del intento de listener. No se afirma que se usara ese puerto: el revisor empleó un lanzador simulado, sin proceso/socket.

Mismo foco propio sobre la referencia inicial: **1FAIL**, porque55018 alcanzaba el punto que representa Popen. Con `preview_ports` de5d0…: **1PASS**, sin lanzamiento simulado en55018 y restaurando el selector original al salir. El código protege selección PG antes del constructor y selección HTTP antes del hijo; no cambia el helper histórico.

Foco `probe_prelaunch_port.py`, SHA256 `dd358d94f71a31fc977d12393dc34055e9a557586ccd05ed097140d05cd5641e`.

El primer intento de ese foco ya vio la corrección y fue verde; no se cuenta como rojo. Su log inicial se sobrescribió por un error de nombres que sólo diferían en mayúsculas en Windows. No se reconstruye. Se conservan el rojo válido sobrefb277… y el verde sobre5d0…, con sus hashes. No se oculta ese límite de conservación.

## Comprobaciones y límites vigentes

Se revisan la limpieza de variables de conexión/MFA/hooks/profiler del hijo, no elevación, rutas/reparse, loopback y exclusión55018, cadena de fuentes/79salidas, carga nativa con clave/revisión/CSRF del cliente y un solo POST, y credenciales nuevas privadas. El lanzamiento por fuentes no modifica la instalación de Windows ni equivale al instalador nativo.

El revisor ejecutó únicamente Python3.12 con Temp y objetos simulados para esos tres negativos. No ejecutó .NET, Node, PostgreSQL, navegador, VM, D o55018; no concede éxito a una compilación o smoke que todavía no haya contrastado. Falta identidad final de fuentes, build de publicación, permisos reales de runtime,50clientes, manual/capturas18 y escaneo del coordinador. No se recalcula la métrica del producto por esta publicación.
