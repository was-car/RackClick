# Paso 43 · cierre conjunto de autenticación y reautenticación

16.11.2026 · F-11.05. Ejecución del criterio ya definido, sin nuevas funciones, rediseño, paquetes, publicación ni acceso a D o a instalaciones. Un fallo concreto encontrado por la revisión se corrige dentro de este criterio, con negativo previo.

**Criterio:** login y las familias de reautenticación completan el factor para el mismo actor, conservan borrador/intención y consultan la respuesta sin duplicar. Navegador y EN/DE/ES revisados antes de habilitar QA. La aceptación instalada conserva su estado real.

**Fuentes y decisión:** reutilizar los contratos, investigación y fuentes oficiales registradas en39–42; `api.ts`, callbacks por familia, diarios IndexedDB y el frontend privado42 de18archivos. No introducir otra biblioteca, proveedor, versión o un segundo piloto. Los negativos de cancelación/foco42 afectan al coordinador: reunir sus cinco escenarios de navegador sobre esos bytes finales, sin repetir las suites del almacén o sumar regresiones históricas superpuestas.

- [x] Capturar Git, fuentes, ledger, guía y evidencias39–42 antes de modificar documentación. Validar hashes finales, deltas históricos explícitos, recibos/TRX y cinco ZIP20 conservados.
- [x] Construir una matriz de cierre: login/enroll/verify/recuperación,13entradas, borradores y sesión/CSRF/actor, incertidumbre/recarga/segunda sesión, idiomas/teclado y guía planned. Precisar qué usa callbacks y qué usa navegador real.
- [x] Ejecutar los cuatro Facts `MfaBrowserGuiTests` y el de recuperación real con códigos, sobre servidor768, Quality774 y frontend953. Laboratorio PostgreSQL17.11 nuevo, SQL restringido y proveedor sintético DI, Kestrel/HTTPloopback; archivos privados separados por escenario, cierre del clúster propio en finally. No build ni cambios de producto si no aparece un fallo justificado.
- [x] Revisión conjunta independiente por otro autor, con fuentes/recibos y comprobación propia acotada. Conservar observaciones, fallos del arnés y límites. Resolver hallazgos dentro de este criterio antes de acreditar.
- [x] Conciliar sólo F11.05 y hitos respaldados. La integración en paquete y aceptación instalada permanecen pendientes: la edición20 conserva su frontend anterior. Preparar el relevo44/F12.01, donde corresponde fijar la candidata completa. No alterar pesos, criterios, baselinev4 ni otros resultados.
- [x] Registrar resultados, paso43, continuidad/changelog, métrica y registros generados; contrastar copia documental de raíz sin sustituir su composición de código, conservar catálogo/observacionesQA, escanear entregables y verificar generadores.

Contabilidad propuesta, sujeta al dictamen: sólo el1/2existente deF11.05 permite2657/84→2699/84, **31,63→32,13/100 del cierre restante**. No porcentaje global del producto ni crédito por número de pruebas o por hitos.

## Adenda de ejecución · F1105-R01

La primera pasada de cincoFacts sobre953 pasó, pero la revisión conjunta reprodujo una carrera fuera de esos escenarios: `OperationDialog.authenticate` capturaba una identidad ajena y esperaba logout; una nueva sesión completada mientras tanto quedaba borrada por su limpieza manual, aunque`RackClickApi.logout` rechazaba la respuesta obsoleta. No es un bypass del servidor. Antes de corregir, seis pruebas propias con callback literal y APIreal dieron2PASS/4FAIL; el revisor conservó su rojo independiente1/2.

Se reutiliza el patrón actor+CSRF ya contrastado en `NameDialog`/formularios administrativos41. Sólo se cambia una línea de `OperationDialog`: después de logout no se borra autoridad si ha sido reemplazada o renovada. Un fallo de logout sin reemplazo sigue borrando la identidad rechazada. Sin cambios de GUI/idiomas, backend, SQL o versiones.

Foco47/47, luego una sola regresiónNode final1395/1395/101archivos. Nuevo frontend privadof46d3b69…,18archivos/17recursos invariantes. Se repiten los cincoFacts sobre esos bytes finales; los resultados anteriores953se conservan como antes de la corrección y no se suman. No se recompila.NET. La nueva construcción frontend inicial falló por un error de preparación `cp` con destino ya creado; carpeta vacía01conservada y salida02nueva, sin efecto en producto o artefactos anteriores.
