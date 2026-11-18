# Investigación previa · I-01.06 · 17.11.2026

Antes de implementar:137 archivos de evidencia previa contrastados;644 fuentes raíz y656 worktree preservadas. Git raíz/worktree capturados en privado. La primera captura encontró que la guía RC9 no existía en el worktree; se registra ausencia, sin asumir que se conservó un archivo inexistente.

Se reutilizan `tools/windows/qa_guide.py`, `Qa-Local.py:artifact_directory`, `Qa-Update.py`, el catálogo QA112–117 y el arnés Edge `tools/tests/browser-qa-guide.mjs`. El campo histórico `bundleSha256` es el hash de frontend/app.js, no el ZIP. La guía actual sólo contrasta hashes declarados; para estos nuevos casos se medirá la selección real. Los guiones describen preparación sintética y ubicaciones exactas; disponibilidad no equivale a un Pass manual.

Fuentes oficiales consultadas:

- [Python3.12 pathlib](https://docs.python.org/3.12/library/pathlib.html): rutas, enlaces y junctions. Se comprobará la cadena original antes de resolver y los descendientes antes de recorrerlos.
- [Python3.12 hashlib](https://docs.python.org/3.12/library/hashlib.html): SHA256 de los bytes leídos; estándar existente, sin instalar paquetes.
- [MDN localStorage](https://developer.mozilla.org/en-US/docs/Web/API/Window/localStorage): almacenamiento ligado al origen/navegador; file:// depende del navegador. Se conserva la exportación/importación y se verifica Edge en perfil nuevo, no se promete persistencia universal.

Decisión: adaptar las herramientas existentes, sin incorporar otra biblioteca o código de terceros. No hay licencia o dependencia nueva. La medición es un snapshot de integridad local al generar, no una autenticación del servidor vivo, un instalador ni defensa continua contra un administrador que cambie archivos después.

Se reutiliza evidencia de producto49 (20API/54Node/Edge) y la de contexto/cancelación anterior por alcance/código, sin contarla como ejecución nueva. El manifiesto completo enlaza los76 payloads, incluidos48SQL, con la selección revisada. Las cuentas `ready` son un marcador local, no una consulta de permisos vivos. Antes de ejecutar un guion se debe abrir la URL de esa selección y verificar cuenta, ámbito y versión; si no coinciden, registrar Bloqueado y parar.
