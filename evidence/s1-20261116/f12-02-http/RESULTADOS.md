# Paso 45 · matriz HTTP de MFA

16.11.2026 · **F-12.02 completado con revisión independiente favorable.**

La regresión conjunta pasa **55/55**, 0 fallos y 0 omitidas, contra PostgreSQL 17.11 nuevo. Son 28 casos existentes recompilados y 27 casos nuevos; no se suman las pasadas focales previas. La referencia Quality original se ejecutó antes: 28/28, preservada con su SHA. El build privado final termina sin errores ni advertencias; servidor y SQL48 son los bytes de la candidata44.

La cobertura incluye desafío202 sin autoridad API, cookies/CSRF/Origin/límite, finalidad y rutas exactas con credenciales válidas, cinco intentos, replay, concurrencia, caducidad después de bloqueos observados, reset/política y restore real48 a otra base. [Matriz por criterio](MATRIZ.md), [ejecuciones](EJECUCIONES.json), [integridad](INTEGRIDAD.json), [compilación](COMPILACION.json), [intentos conservados](INTENTOS.json).

No se cambió producto, GUI, SQL, dependencias, versiones o instaladores. Sólo se añaden los dos archivos de prueba y esta documentación. La Quality nueva tiene identidad propia, no sustituye la774. La referencia anterior aporta28 casos; el Fact de OpenAPI del mismo archivo fuente está en otra clase fuera del selector y no se cuenta en ninguna de estas pasadas.

Los primeros fallos pertenecían a los guiones: ruta propia de reset equivocada (405) y falta de `--dbname` al invocar pg_restore. La preparación de compilación requirió metadata de referencia, tokens de cancelación y apphost privado coherentes con xUnit v3. No se declaran defectos de producto ni fase roja de seguridad por esos errores. La revisión pidió separar los rechazos por cookie renombrada del rechazo de rutas; se añadió un control con cookie/CSRF/OTP válidos y ruta exacta200.

**Límites:** TestServer/DI sintético en memoria, no TLS/TCP/browser/SCM/DPAPI ni proveedor bajo token de servicio. Los nuevos hosts usan rol restringido; la clase histórica MfaHttpTests conserva su fixture con administrador. Restore usa sólo datos/material de laboratorio y recuperación local real de su propia base nueva. No se accedió a VM, D, servicios/cuentas instalados ni observaciones de Wascar. Clústeres propios detenidos. No hay commits/push/publicación ni instalador nuevo.

F-12.02 tiene peso0. Tras revisión favorable sólo ese checkpoint puede cerrarse: **2699/84 = 32,13/100 del cierre restante**, sin incremento ni nuevo porcentaje global. F12.03–.05, aceptación y Windows siguen pendientes. Siguiente:46/F-12.03, HTTPS y proveedor final según su criterio.

Revisión independiente: [dictamen](review/DICTAMEN.md). Cuatro controles propios HTTP pasan en otro laboratorio, con identidad de pruebas distinta; sin hallazgos bloqueantes pendientes.
