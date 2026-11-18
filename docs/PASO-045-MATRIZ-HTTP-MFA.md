# Paso 45 · matriz HTTP de MFA

16.11.2026 · F-12.02. **F-12.02 completado con revisión independiente favorable.**

Se reutiliza la candidata completa del paso44 y la cobertura existente, añadiendo sólo los huecos. Regresión final: **55/55 pruebas**, sin fallos ni omitidas, sobre PostgreSQL17.11 nuevo. Build de pruebas sin errores ni advertencias; servidor, SQL48, frontend y Quality original conservados.

Se comprueban desafío sin sesión, cookies, CSRF/Origin/límites, finalidad/rutas exactas, intentos/replay/concurrencia, caducidad tras esperas observadas y reset/política/restore. La restauración real a otra base invalida sesiones y desafíos anteriores; el usuario vuelve a entrar sólo tras completar MFA.

Es una matriz del pipeline HTTP con TestServer y proveedor sintético; el ensayo HTTPS/proveedor Windows final corresponde al siguiente paso. D y las instalaciones se conservan sin acceso. No hay cambio visible o paquete nuevo.

[Resultados y límites](../evidence/s1-20261116/f12-02-http/RESULTADOS.md) · [matriz por criterio](../evidence/s1-20261116/f12-02-http/MATRIZ.md) · [plan](PLAN-F1202-MATRIZ-HTTP-MFA.md).

Peso0: índice de cierre **32,13/100 sin cambio**, no un porcentaje global nuevo. Próximo46/F-12.03.

Revisión independiente: [dictamen](../evidence/s1-20261116/f12-02-http/review/DICTAMEN.md). Cuatro controles propios HTTP pasan en otro laboratorio, con identidad de pruebas distinta; sin hallazgos bloqueantes pendientes.
