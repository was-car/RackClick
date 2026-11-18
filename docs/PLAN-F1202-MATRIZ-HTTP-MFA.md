# Paso45 · matriz HTTP de MFA

16.11.2026 · F-12.02. Ejecutar el criterio existente sobre el conjunto48-authentication-01 fijado en44. D/VM/SCM/instalaciones sin acceso; sin commits, push o publicación.

**Criterio:** desafío202 sin sesión, finalidad y rutas exactas, CSRF/Origin/rate/cookies, intentos/replay/concurrencia/caducidad tras la última espera y reset/política/restore. HTTPS con proveedor real esF12.03, no se acredita aquí medianteTestServer oDI.

**Decisión de reutilización:** código actual deProgram/MfaStore y fixturesHTTP/PG; revisión y fuentes oficiales registradas enMFA-L1/ronda2 y F07–F11, locks y candidata44. No biblioteca/versión nueva ni cambios deproducto por analogía. La matriz enlaza cada condición a casos HTTP y, cuando aporta, pruebas transaccionales del almacén identificadas por su alcance.

- [x] Capturar Git, fuentes, ledger/guía y recibos sellados. Contrastar candidata3ef/db77, SQL48, proveedorDI y DLL768/Quality774. Mantener sus bytes y evidencias como referencias, no sobrescribir la salida Quality congelada.
- [x] Inventariar cobertura existente por caso y nivel; una ejecución focal original sobre PostgreSQL17.11 nuevo, sinDocker/browser/servicio innecesarios. No sumar regresiones históricas superpuestas ni clasificar store como HTTP/TLS.
- [x] Completar sólo los huecos: HTTP con rol restringido, rutas/cookies renombradas, límite compartido de rutas, caducidad deverify/enroll mientras esperan bloqueos reales observados y controles no caducados; invalidación por reset/política y restoreSQL48conpg_dump/pg_restore a otraDBde laboratorio. Probar no sesión ni escritura lateral tras rechazos. Reutilizar preparación dePG/identidad/hosting y separar identidad de migración.
- [x] Compilar únicamente pruebas en una copia privada con binlog por invocación, reutilizando servidor/Domain verificados sin construirlos. El testhost nuevo tiene identidad propia; no sustituir774ni afirmar que es la mismaDLL. Si surge un defecto, negativo previo y corrección mínima; cualquier cambio deproducto exige candidata nueva, conservando44.
- [x] Ejecutar foco nuevo y una regresión pertinente estable. GuardarTRX/inputs/contadores y cierre del clúster propio enfinally. Mantener sintéticosseparadosD2ygracia45/exenciónglobal. Recibos/dumps/diagnósticos privados; publicar sólo resultados/hashes sin secretos.
- [x] Revisión independiente del conjunto/matriz por otro autor y contraste de negativos faltantes. Actualizar paso45, evidencia, continuidad/changelog/ledger y registros sólo con el resultado real. QA/observaciones y peso/cierre global conservados.

F12es control transversal sin peso: sóloF12.02 puede pasarin_progress→done, peso0. Índice **2699/84=32,13/100** sin incremento; no cerrar .03–.05/hitos completos ni crear otro porcentaje global. Próximo46/F12.03 después del dictamen.

Revisión independiente favorable: [dictamen](../evidence/s1-20261116/f12-02-http/review/DICTAMEN.md).
