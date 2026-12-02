# GitHub actual y primeros pasos ilustrados · 02.12.2026

Petición de Wascar: poner al día fuentes, datos de ejemplo y manual con imágenes señalizadas. Selección en clon separado desde main `dbcade1d6a6a83b8907483078063654667a3c701`. El repositorio ya era público; no se cambia visibilidad, licencia, tags ni Releases. No se instala ni se accede a D/VM/laboratorio manual55018.

## Qué se entrega

- Fuentes actuales esquema51 con las543 entradas de producto idénticas a la candidata global04 revisada; no se promete reproducción binaria de esa DLL.
- Catálogo integrado actual:884 revisiones/877 modelos distintos, conservando la selección inicial506. Originales Demo50 e inventario histórico preservados byte a byte; no se exporta una DB con usuarios o factores.
- Nuevo `tools/start_demo50.py`, separado del cargador histórico15/45/48. Winx64 no elevado, toolchain fijado, build privado, validación completa de1428 entradas, selección de puertos antes de lanzar, base nuevaPG17.11, identidad owner separada de runtime y protocolo oficial prepare-runtime51. Runtime sin propiedad/DDL/TEMP;21 tablas compensación sólo SELECT/INSERT. Carga nativaDemo50 una sola vez con sesión/CSRF/revisión/UUID propios, sin reintento incierto.
- README y primeros pasos EN/DE/ES;18 imágenes de la UI real con flechas1–3. Sólo overlay DOM temporal, sin inventar controles. Revisión de idioma,78enlaces locales y15bloquesPowerShell analizados. Ver CAPTURAS.json y docs/images/guide51/manifest.json.
- WindowsOnline20/schema48 conserva su descarga histórica. No hay un instalador51 nuevo; no se han probado aquí servicioWindows, reinicio,HTTPS ni MFA nativo. La demo usa HTTP loopback con MFA desactivado y no sirve para producción.

## Verificación realmente ejecutada

| Comprobación | Resultado |
|---|---|
| Nuevo lanzador, pruebas propias puras |25/25PASS,0omitidas|
| Negativos independientes SOURCE01/PORT01 |3/3PASS tras rojo en referencias, registrados por revisor distinto|
| Restore/build servidor fijado y pruebas puras en este clon |544/544PASS,0omitidas|
| Suite frontend en este clon tras preparar dependencias fijadas |1632/1632PASS,0omitidas|
| Publicación completa nueva |79archivos;61servidor/18frontend; migraciones001–051|
| SmokePG17.11 real |50clientes/66sitios/88edificios/226salas/180racks/1563equipos/2869grupos/20665puertos/2207conexiones|
| NavegadorEdge real de este build |18capturas,EN/DE/ES; backup descargado/GUID/SHA, vista previa global cerrada sin commit, inventario exacto antes/después,0excepcionesJS|
| Derivados |progress/master/plan numerado/QAcheckPASS; ledger/puntos inalterados|
|313pruebasPG anteriores del producto global04 |Reutilizadas por identidad exacta de fuentes; NO ejecutadas nuevamente|

Dos builds completos tienen manifiestos de fuentes distintos por la actualización de los README internos, pero sus79 salidas de aplicación son idénticas. El smoke autónomo usa el primero y la captura completa el último; BUILD.json/SMOKE.json lo distinguen. Ambos son laboratorios nuevos, no continuidad del mismo clúster. Procesos propios detenidos y archivos privados conservados.

Fallos conservados: primer build omitió entradas fijadas de targets y fue corregido sin relajar el control; primer intento Node carecía de dependencias/referencia preparadas (no rojo del producto); dos intentos de cámara fallaron por encuadre/scroll y se conservan privadamente. Nuevas guardias de manifiesto completo/puerto excluido tienen negativos independientes previos. Los56avisos de whitespace tras admitirCRLF pertenecen sólo a diffs/logs/textos de evidencia histórica, preservados sin reescribir sellos; ninguna fuente o guía nueva tiene ese problema. La comprobación de whitespace predeterminada interpreta ademásCRLF de archivos fijados como whitespace y no se presenta limpia.

## Selección, seguridad y límites

El scanner oficial fijado se ejecuta sin suprimir reglas ni valores. El historial preexistente dio2490hallazgos de metadatos sanitizados, todosgeneric-api-key, con2453indeterminados: no se declara historial limpio ni se reescribe. El escaneo de la selección se registra por separado tras revisar los archivos; un hallazgo no se convierte automáticamente en secreto real o falso positivo.

Se excluyen.local, credenciales/acceso, DBs/dumps, factores/claves/QR, binlogs/TRX y resultados personales deQA. Cuatro logsNode sintéticos concretos y los catálogos históricos estáticosI04/I05 son excepciones explícitas revisadas. Algunas evidencias históricas sólo se publican parcialmente: no se afirma que sus sellos antiguos describan un archivo público completo. La selección actual tiene su propio PUBLIC-SELECTION.json y esta evidencia su SHA256SUMS.

No se añaden dependencias, no se cambian locks/SDK/versiones. Se conservan las transformaciones públicasCSPRNG previas en seis fixtures y dos adaptaciones históricas de rutas públicas; las fuentes de producto permanecen exactas. Investigación proporcional: MatrixLab/prepare-runtime51, API nativaDemo50, validación del perfil/pinesMSBuild, evidenciaP05global04 y procedimiento de publicación vigente. Referencias oficiales ya recogidas en docs/FUENTES-OFICIALES-DESARROLLO.md y docs/INVESTIGAR-ANTES-DE-IMPLEMENTAR.md; no se incorpora código externo nuevo.

Índice de cierre restante55,07/100, sin incremento por esta publicación. Falta la aceptación personal aplazada del paso90 y el resto del plan; no se presenta como QA final de Wascar.
