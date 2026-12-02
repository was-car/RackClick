# Adenda de verificación del cierre aplicado

30.11.2026. Se mantiene el dictamen técnico favorable a 59–63. La revisión provisional es histórica y queda sustituida por DICTAMEN-FINAL.md y esta adenda.

Ejecuté nuevos controles de lectura después de que el coordinador aplicara la conciliación:

```powershell
C:/Python312/python.exe -B evidence/s1-20261130/i03-059-063-cierre/review/verify_ledger.py --applied
C:/Python312/python.exe -B evidence/s1-20261130/i03-059-063-cierre/review/verify_review.py
C:/Python312/python.exe -B evidence/s1-20261130/i03-059-063-cierre/review/verify_preservation.py
```

Los tres comandos terminaron 0. El primer control verificó las dos copias del ledger:53 resultados,280 subpasos, textos/pesos/fingerprint intactos, I-03.01 exacto y otras 52 tareas idénticas. Sólo 59–63 pasan a done; total exacto 3209/84=38,202381/100 del cierre restante,86 done/194 pending. No es un porcentaje global del producto. Se conservan implementación completa desconocida, integración de candidata instalada desconocida y aceptación objetivo pendiente. [Resultado aplicado](LEDGER-APLICADO.json).

El segundo control repitió las 30 comprobaciones de correspondencia e integridad, sin repetir Node, GUI, PG, CLR o build. La matriz final mantiene los 8 ejes y hashes de evidencia; se leyó su nuevo estado técnico favorable. [Resultado](CONTROLES-ESTRUCTURA.json).

El tercero es una reproducción propia del inventario de hashes inicial: 2741 archivos ROOT y 2171 R, 4912 en total. Todos los cambios existentes están en una lista cerrada de documentos de cierre/configuración/registros generados. Código de aplicación, SQL, herramientas previas y evidencia 19.11 conservan sus bytes; HEADs y binarios previos de ambas copias coinciden. También se verificaron de nuevo RC9 ZIP/HTML, candidata 48 y 77 archivos de candidata 49. [Preservación independiente](PRESERVACION-INDEPENDIENTE.json). El inventario inicial contiene hashes y rutas; no se publicaron secretos. No hubo acceso a D o VM.

Leí el informe final y el recibo de preservación del coordinador. La frase heredada «No real QA/PG…» ya está aclarada en el informe y resultados 62, conservando el recibo original: Python sí ejecutó PG17.11 de laboratorio; no se usó QA personal ni se reinició Windows. El informe también conserva la precisión histórica del primer intentoDC: su recibo no registró el status HTTP exacto; el 200 se confirma por código y los reintentos, sin reconstruir el primer intento. El siguiente paso se corrigió a 64/I-04.06, conforme a la planificación vigente.

No repetí los generadores ni el escaneo global de secretos del coordinador; son sus controles posteriores. Tampoco reconstruí independientemente las seis colas históricas de documentos: la preservación de esos sufijos pertenece al control específico del coordinador. Mis verificaciones sólo escribieron dentro de este directorio. La aceptación manual, integración Windows 49 y limitación DC de plantillas siguen visibles y no quedan resueltas por este cierre.

Este directorio queda congelado al generar SHA256SUMS. Sus pruebas, scripts, logs, dictamen, adenda y salidas estructuradas son evidencia de revisión, no modificaciones del producto ni nuevas unidades de crédito.
