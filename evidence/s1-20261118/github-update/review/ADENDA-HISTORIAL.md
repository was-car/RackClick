# Adenda al dictamen · clasificación del historial publicado

18.11.2026. **Se mantiene el dictamen favorable condicionado.** No se han identificado credenciales nuevas o expuestas en los grupos examinados. No es una afirmación de exhaustividad histórica ni un escaneo bruto de cero.

El coordinador ejecutó el scanner oficial sobre8 commits ya publicados, antes de crear un commit nuevo. Su recibo sanitizado conserva **2459 coincidencias generic-api-key**. El revisor no repitió el scanner ni modificó reglas, historial, fuentes, índice o recibos históricos.

## Clasificación agrupada y comprobada

| Semántica | Coincidencias |
|---|---:|
| Identificadores de modelos/perfiles y grupos en JSON de inventario, planes, cobertura y catálogo |2422|
| Rama de selección de modelo en hardware-shells.ts |1|
| Pines SHA256 de archivos en manifiestos/locks |28|
| Fixtures de selección de modelos en cuatro pruebas frontend/Python |4|
| Definiciones de catálogo JSON embebidas en el generador |1|
| Prosa de cierre y diagnóstico de material cifrado/versiones |3|
| **Bruto conservado / clasificadas** |**2459 /2459**|
| **Sin clasificar / credenciales confirmadas** |**0 /0**|

Los2451 casos del dominio inventario/catálogo son las tres primeras filas. Las otras ocho líneas están en las cuatro pruebas de modelos, tools/build_hardware_catalog22.py, tools/tests/close_integration772.py y los dos informes históricos de cierre. Se leyó su contexto; los identificadores de fixtures/generador se enlazaron con el catálogo. La línea de enrolamiento describe estados/versiones del material y factor cifrado, sin material secreto; las otras dos son frases sobre laboratorios nuevos y conservación del inventario.

Los28 pines SHA256 coinciden al recalcular los archivos referenciados de HEAD. Los188 archivos leídos tienen bytes idénticos a HEAD, comprobados por identidad de blob Git. El registro generado contiene884 revisiones y permite reconocer todas las claves no triviales de modelo/grupo de los JSON señalados. Se contrastaron86 exportaciones con sólo las ocho secciones de inventario, dos replays con sólo comandos de inventario y securityIncluded=false, y dos planes con catálogo reconocido y seguridad desactivada. No se leyó credentials.local, no se expusieron valores Secret y no se ejecutaron pruebas del producto.

## Límite de evidencia

El recibo sanitizado omite el commit y el candidato de cada coincidencia. La clasificación se agrupa por archivo/campo/estructura contra HEAD y por contexto de las ocho líneas críticas; **no demuestra por sí misma cada versión de los ocho commits**. Los resultados brutos y esa limitación permanecen explícitos. No se reescribieron hashes históricos para fabricar coincidencia con el estado actual.

El detalle acotado por archivo/campo, los recuentos y las comprobaciones están en CLASIFICACION-HISTORIAL-2459.json. classify_history.py reproduce las lecturas de HEAD, la agrupación, el enlace con el catálogo y los28 pines; sólo escribe su JSON en review. La adenda no cambia las condiciones del dictamen: selección final contrastada por el coordinador, commit normal, conservación de visibilidad/releases y ausencia de adopción/instalación.
