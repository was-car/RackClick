# Dictamen independiente de publicación · 18.11.2026

**Favorable condicionado al control final del coordinador sobre el mismo índice y sobre el remoto.** No se han encontrado bloqueantes concretos de exposición, procedencia o documentación en el alcance examinado. No autoriza adopción, instalación, nueva Release ni cambios de visibilidad.

## Alcance y gravedad

Revisión del clon asignado repository, procedente de R y de main base `25c6226e0c82696e496e483e506035cd7cade4fa`. Sólo informe privado en review. No se repitió la revisión funcional del paso55 ni se examinó a profundidad cada una de las781 evidencias seleccionadas.

- **Crítica/alta/media: 0 hallazgos identificados en este alcance.** Las535 pruebas puras y1371 frontend no representan QA global ni pruebas nuevas PostgreSQL.
- **Informativa — escaneo bruto:** el recibo del coordinador contiene31 coincidencias generic-api-key, no cero. Se comprobaron las31 contra `git show :path`:27 son asignaciones JavaScript del miembro `api.csrf` a variables locales;4 son campos de metadatos SHA256. No hay credenciales confirmadas ni coincidencias sin clasificar. Un digest coincide con el archivo de pruebas en índice; tres pertenecen a un rojo histórico o evidencia privada y sus originales no se recomputaron. Detalle completo, sin valores Secret, en CLASIFICACION-31.json/.md. No se cambiaron reglas ni hashes históricos.
- **Informativa — versiones:** fuentes49/backend55, Online20/48 y GUI/manual56 pendiente están diferenciados en EN/DE/ES y en la nota de publicación. Los guardas históricos de demo rechazan49, como se documenta; no se declara instalador49 ni producción aceptada.
- **Baja, procedimiento de la revisión:** al identificar el índice se ejecutó una vez `git write-tree`, que creó/consultó un objeto árbol Git. No cambió archivos de producto, índice ni commits. Es una excepción de metadatos a la consigna de sólo lectura, comunicada al coordinador. No se realizó ninguna otra escritura del revisor en el clon.

## Comprobaciones propias ejecutadas

1. Lectura de AGENTS, briefing y equipo, selección/procedencia/manifiestos, README EN/DE/ES, nota actual de publicación y guion reproducible49. La skill using-superpowers se excluye expresamente para subagentes según su propia instrucción; se leyó verification-before-completion para limitar las afirmaciones a evidencia observada.
2. Python3.12/Hashlib y lecturas Git:1005/1005 archivos de la selección inicial coincidían con R y con clon;478/478 entradas BASELINE-SOURCES coinciden con R y el índice revisado. Se contrastaron6+2+1 transformaciones históricas exportadas, todas con digest vigente. Los122 ejemplos preservados coinciden con sus hashes y con la base Git.
3. Dependencias y licencias: locks, package.json, csproj principal, toolchain, SDK10.0.401, avisos de terceros y licencia CC0 conservan los bytes de la base. No hay adopción de dependencias ni cambio de licencia nuevo. ONLINE19-RELEASE.json sigue idéntico a base. El ZIP RC9 de referencia ya existía; no es un instalador nuevo.
4. Índice observado:651 rutas cambiadas,418 evidencias (incluidos2 recibos nuevos),11PNG. No se encontraron instaladores, DLL/EXE, binlogs, dumps, claves/certificados privados, directorios .local/bin/obj/node_modules o exportaciones personales QA en las rutas preparadas. Los bin/obj/node_modules generados por la verificación del coordinador están ignorados, no forman parte de lo preparado.
5. Inspección visual individual con view_image de las11PNG: admin-reauth-de-390; enroll-de-320; enroll-de/en/es; login-de/en/es; verify-de/en/es. No aparecen QR, URI otpauth, secreto TOTP ni códigos MFA/recuperación. Los campos de login/contraseña/seis dígitos están vacíos. Sólo se observan nombres sintéticos de laboratorio.
6. Barrido acotado de texto de evidencias:0 cabeceras de clave privada,0 secreto base32 literal,0 bearer literal. Dos coincidencias revisadas son un guard que comprueba ausencia de otpauth y una expresión f-string de contraseña aleatoria de laboratorio. Lectura adicional de recibos HTTPS y cierre55: conservan fallos de arnés/límites y no los convierten en ejecuciones nuevas. Todos los enlaces locales de los tres README existen.
7. Clasificación independiente de las31 coincidencias del escaneo staged mediante las líneas exactas del índice. El manifiesto adjunto fija los SHA256 de los archivos consultados; esta revisión no altera ni sanea esas evidencias.

## Ejecuciones atribuidas y no ejecutadas

**Del coordinador; recibos leídos, no ejecutados por este revisor:** NuGet restore locked-mode exit0; build .NET exit0;535/535 pruebas puras servidor,0 omitidas; build frontend exit0;1371/1371 en99 archivos,0 omitidas. Se leyeron los JSON privados y las copias sanitizadas a publicar. El escaneo oficial staged lo ejecutó el coordinador y reportó31; esta revisión sólo realizó su clasificación.

**Históricas reutilizadas por identidad de fuentes, sin nueva ejecución aquí:** regresión PostgreSQL17.11 de55 (966/966), contraste ROOT155/155, siete fronteras y dos roundtrips pg_dump/pg_restore. El guion público explica el solapamiento y los controles privados; no promete966 casos en cualquier clon.

**No ejecutado por este revisor:** builds, restore, suites del producto, PostgreSQL, navegador vivo, Windows/DPAPI/HTTPS, VM/D/QA, pruebas de instalador, rollback real, gitleaks completo/historial, GitHub/remoto, commit/push o configuración de visibilidad/releases. Las lecturas de evidencia no se presentan como tales ejecuciones. Un intento de impresión Python falló por codificación de consola y se repitió en UTF-8; los sondeos de estructura del recibo sanitizado se ajustaron al wrapper observado, sin cambiar los datos.

## Condiciones, rollback y continuidad

El coordinador debe conservar la clasificación31 junto al resultado bruto, contrastar su selección final con los hashes revisados y comprobar base/remoto antes del push. Si cambian fuentes, nuevas imágenes o contenido sensible después de esta revisión, sólo ese delta exige nuevo contraste. La visibilidad pública observada y la conservación de Release son información del coordinador; este revisor no operó GitHub.

La base25c6226 permanece disponible para recuperar/revertir esta actualización de fuentes. No se ejercitó un rollback, no se actualizó una instalación ni se declara compatibilidad de sustituir una DLL48 por49. No hay adopción ni nuevo binario autorizado por este dictamen.

Publicar no añade crédito. Continúa2929/84 =34,87/100 del cierre restante (78done/201pending/1in_progress), sin porcentaje global nuevo. GUI/manual56, revisión57 y aceptación de Wascar siguen pendientes.

## Archivos y símbolos

MANIFEST-REVISION.json enumera los archivos consultados/contrastados y sus SHA256, incluidas las11capturas y todos los archivos de las31coincidencias. Símbolos consultados de forma acotada: SchemaMigrations.LatestVersion; tabla cerrada de migraciones del cargador rc9-demo-load; main/safe_tree de verify_inventory_compensation_roundtrip; inicialización y salidas .local de verify_inventory_compensation_suite; privateStorageCheck; funciones login/authenticate y variables logoutCsrf/rejectedCsrf del frontend; campos sourceHashes, apiSha256 y privateEvidenceHashes de los recibos. No se realizó una nueva revisión funcional de esos componentes.

## Adenda de historial publicado

Se recibió después del dictamen el escaneo de ocho commits publicados, ejecutado por el coordinador: **2459 coincidencias brutas**, conservadas. Clasificación independiente agrupada:2422 claves de catálogo/grupo,1 rama de selección,28 pines SHA256 coincidentes,4 fixtures de modelos,1 catálogo inline y3 frases descriptivas;2459 clasificadas,0 sin clasificar y0 credenciales confirmadas. Se mantiene favorable condicionado. El recibo omite commits/candidatos individuales: el contraste semántico contra HEAD no se atribuye como validación exhaustiva de cada revisión. Véanse ADENDA-HISTORIAL.md, CLASIFICACION-HISTORIAL-2459.json y el auxiliar reproducible privado classify_history.py.

## Adenda editorial final

Se leyó en el índice final docs/PUBLICACION-GITHUB-18-11-2026.md: los cambios de espaciado y redacción conservan los mismos hechos, versiones, cifras y límites revisados. Se actualizó sólo su entrada SHA256/tamaño entre los62 archivos del manifiesto. Se reparó exclusivamente el texto UTF-8 de scope. Los61 hashes restantes se conservaron literalmente. El coordinador atribuye al índice final661 el mismo conjunto de31 coincidencias y los mismos31 hashes de archivos clasificados; no se ejecutaron nuevas pruebas ni un escaneo por el revisor. El dictamen favorable condicionado permanece vigente.
