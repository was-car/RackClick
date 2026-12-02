# Revisión del escaneo de selección · 02.12.2026

El coordinador ejecutó Gitleaks oficial 8.30.1 sobre la selección staged de 1.126 rutas cambiadas. Este revisor no ejecutó el escáner ni cambió sus reglas: leyó su informe sanitizado, comprobó los contextos locales y contrastó cada archivo implicado con sus bytes en el índice Git. No leyó ni publicó campos `Match` o `Secret`.

Informe staged sanitizado SHA256 `b37f6b813d252c162e2acad6843ffe1e8171ee9c3c152fc44b6d42b232adaaf3`: **91 hallazgos, 91 contextos revisados, ninguna credencial real confirmada en ellos**. Se conserva el conteo del escáner; no se convierte en cero ni se añaden supresiones.

| Cantidad | Clasificación contrastada |
|---|---|
|87|Campos JSON de integridad: nombre/ruta de una fuente `.cs`, `.py`, `.mjs`, `.ts`, `.jsx` o `.sql` y valor hexadecimal SHA256 de 64 caracteres. Son huellas de archivos, incluidas rutas históricas escapadas; no material de autenticación. No se afirma que toda huella histórica sea la versión actual.|
|2|`OperationDialog.jsx:71` y `ServerApp.jsx:83`: llamadas `api.login` con variables de entrada de la persona que reautentica. Los únicos literales de esas líneas son cadenas vacías y código de error constante.|
|1|`test_a01_c1_attribution.py:84`: contraseña de fixture construida durante el ensayo con `secrets.token_urlsafe(24)`; sin contraseña compartida literal.|
|1|`docs/PLAN-I0205-GUI-49.md:28`: enumeración de nombres de módulos y métodos de API, sin asignación de una clave o valor secreto.|

`ESCANEO-SELECCION.json` contiene, por hallazgo, la ruta, huella completa del archivo, número de línea, huella de esa línea sin terminador y razón de clasificación. El verificador privado comprueba que los 91 archivos/filas son los del índice actual. Sus primeros controles de literales JS asumían comillas dobles; se corrigió esa expectativa del verificador para admitir las comillas simples reales del código. No cambió ningún archivo inspeccionado.

## Historial anterior, separado

El coordinador ejecutó también el escaneo del historial preexistente. Su informe sanitizado SHA256 `10b99b17e06d77d590cc9c7ab8d652fccb5d68cc78b8afdc9ef24cc4f00c654e` conserva **2.490 hallazgos** `generic-api-key` en 1.768 ubicaciones distintas: 2.453 con pista indeterminada, 29 con pista de integridad de archivo, 3 de campo hexadecimal y 5 de fixture. Las pistas no equivalen a un dictamen.

Este revisor agrupó únicamente esos metadatos. No revisó los 2.490 valores/contextos de todas las revisiones históricas y **no declara limpio el historial ni clasifica todos sus resultados como falsos positivos**. La clasificación de los 91 contextos staged no resuelve retroactivamente ese antecedente. No se reescribe historial ni se revocan credenciales por conjetura; una evidencia concreta de credencial real requiere parar y tratarla antes de publicar nuevos cambios.

Esta nota está ligada al primer escaneo staged indicado. Falta el segundo escaneo final tras copiar informes y sellar la selección; cualquier contexto adicional debe contrastarse y registrarse antes del commit/push.
