# F-11.05 · cierre conjunto de autenticación y reautenticación

16.11.2026 · **Cerrado técnicamente con revisión independiente favorable.**

Se contrasta el criterio de los pasos39–42 como un resultado: sesión sólo tras factor completado y actor correcto; borrador/intención conservados, consulta de respuesta original y reintento explícito sin duplicar; aspecto/ENDEES y guía antes de habilitarQA. La [matriz](MATRIZ-CIERRE.md) distingue13callbacks de los recorridos montados y explicita el comportamiento de borradores efímeros frente al journal.

## Qué se comprobó ahora

Después de corregirR01 se fijaron servidor768df75e…, Quality77440399… y nuevo frontendf46d3b69… de18archivos. Servidor/Quality sin recompilar; sólo construcciónfrontend con opciones y recursos existentes. Manifiesto de fuentes/scripts/binarios/guía/frontend antes de ejecutar, comprobado idéntico después. Cinco invocaciones VSTest separadas, los cuatroFacts de`MfaBrowserGuiTests` y la recuperación con códigos de`MfaRecoveryHttpTests`, sobre un clúster PostgreSQL17.11 nuevo. Todos pasan sin omisiones; resultados y hashes completos en [EJECUCIONES.json](EJECUCIONES.json).

Es Edge real con Kestrel/TCP/HTTPloopback, proveedor sintético DI y rol SQL de ejecución sinDDL. CadaFact crea/retira sus propias DB/roles; clúster propio detenido enfinally. No servicioWindows, DPAPI, TLS, VM, instalación ni aceptación deWascar. No se accedió aD.

Los recorridos reúnen login/enrolamiento/verificación y negativos, reauth local de alta/preferencias, pérdida postcommit/recarga/segunda sesión/actorajeno/regreso al dueño, idiomas/teclado/modal/guía y generación/canje de recuperación con nuevofactor. Sus bloques no son nuevos puntos de cierre ni pruebas unitarias independientes. Las nuevas capturas permanecen privadas; las11sintéticas42 y su inspecciónUX se reutilizan sin presentarlas como capturas de esta tanda.

## Hallazgo conjunto y corrección

El revisor distinto reprodujoF1105-R01: tras login con identidad ajena, OperationDialog esperaba logout y borraba autoridad incondicionalmente después del catch. Otra sesión completada durante la espera se perdía localmente aunque la API rechazara el logout obsoleto. Rojo propio2PASS/4FAIL, revisor1PASS/1FAIL. Se captura actor+CSRF de la identidad rechazada y sólo se limpia si no hubo reemplazo; la renovación del mismo actor también se conserva. El rechazo sin reemplazo sigue cerrado. Una línea de producto y seis pruebas propias nuevas. Foco47/47 y probe independiente8/8, sin montarReact para esa carrera. No es un bypass del servidor.

Los cincoFacts iniciales sobre953pasan, pero no cubrían esa carrera: se guardan en`antes-correccion/`, sin acreditar el cierre. El frontend finalf46dse construye de nuevo y se repiten los cincoFacts. La copia fallida inicial de recursos (EEXIST por crear destino antes de cp exclusivo) es un fallo del arnés: vacío01conservado, salida02nueva y17recursos idénticos42.

## Evidencia reutilizada

La comprobación privada de integridad contrasta78fuentes/herramientas de42 y eltest nuevo43,97archivos sellados de evidencia39–42, siete dictámenes/adendas previos,18archivos del frontend y cincoZIP20. Sólo cambia OperationDialog dentro de las664fuentes/tests de raíz y678del árbol aislado iniciales; se añade el test propio. Las diferencias históricas entre árboles se conservan. Catálogo y guía sin cambios.

La regresión42 **1389/1389Node** se reutilizó al iniciar; al aparecerR01 se ejecutó una sola regresión final corregida **1395/1395en101archivos,0omitidos**. No se suman1064+1129+1364+1389+1395; la repetición responde al cambio de producto, no a documentos. Los negativos/fallos del arnés y correcciones39–42 siguen en su evidencia original. [Integridad](INTEGRIDAD.json), [reutilización](REUTILIZACION.json), [reproducción](REPRODUCIR.json).

## Integración y aceptación

La lectura deZIP confirma que bundle y core20 siguen llevando frontend03537b7f…, distinto delf46dfinal. **No se ha actualizado el instalador ni GitHub.** Los cincoZIP históricos se conservan por hash, sin reemplazarlos ni atribuirles estas correcciones. La integración completa corresponde al siguiente44/F12.01; el hito y la aceptación instalada siguen pendientes. QA181–186 siguenplanned/no disponible. La prueba administrativa histórica deWascar se conserva con su alcance; no cubre automáticamente los nuevos negativos.

Se acredita exclusivamenteF11.05 tras dictamen favorable:1/2existente,2657/84→2699/84 (**31,63→32,13/100 del cierre restante**). Sin cambiar baselinev4, pesos, criterios, otras tareas ni porcentaje global. La copia documental de raíz no sustituye su código concurrente. Sin commits, push o publicación.
